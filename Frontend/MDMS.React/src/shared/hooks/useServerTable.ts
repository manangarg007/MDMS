import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FilterParams, FilterValue, SortOrder } from '../types';
import { fetchBackendTablePage, type JsonServerQueryValue } from '../../services/tableQuery';
import type { PagedResultDto } from '../../services/api/contracts';
import { backendHttp } from '../../services/http';
import { fetchJsonServerPage } from '../../services/tableQuery';

export interface ServerTableOptions {
  pageSize?: number;
  sortField?: string;
  sortOrder?: SortOrder;
  search?: string;
  filters?: FilterParams;
  /** Fixed session parameters, applied after URL filters in the API query. */
  scope?: Record<string, JsonServerQueryValue>;
  searchFields?: string[];
  debounceMs?: number;
  /** Use the ASP.NET Core Backend API (backendHttp) instead of json-server. */
  apiMode?: boolean;
}

export interface ServerTableState {
  page: number;
  pageSize: number;
  sortField?: string;
  sortOrder: SortOrder;
  search: string;
  filters: FilterParams;
}

export interface UseServerTableResult<T> extends ServerTableState {
  data: T[];
  total: number;
  loading: boolean;
  error: string | null;
  setPage: (page: number) => void;
  setQuery: (query: Partial<ServerTableState>) => void;
  setPageSize: (pageSize: number) => void;
  setSort: (field?: string, order?: SortOrder) => void;
  setSortField: (field?: string) => void;
  setSortOrder: (order: SortOrder) => void;
  setSearch: (search: string) => void;
  setFilters: (filters: FilterParams) => void;
  setFilter: (field: string, value: FilterValue) => void;
}

async function fetchApiPage<T>(
  url: string,
  query: ServerTableState,
  signal: AbortSignal,
): Promise<{ data: T[]; total: number }> {
  const params: Record<string, string | number | boolean | undefined> = {
    page: query.page,
    pageSize: query.pageSize,
    search: query.search || undefined,
    sortBy: query.sortField || undefined,
    sortDirection: query.sortOrder,
    ...query.filters,
  };

  const response = await backendHttp.get<PagedResultDto<T>>(url, {
    params,
    signal,
  });

  return {
    data: response.data.items,
    total: response.data.totalCount,
  };
}

function parsePositiveInteger(value: string | null, fallback: number): number {
  const parsed = Number(value);
  return Number.isSafeInteger(parsed) && parsed > 0 ? parsed : fallback;
}

function readState(options: ServerTableOptions): ServerTableState {
  const params = new URLSearchParams(window.location.search);
  const filters: FilterParams = { ...(options.filters ?? {}) };
  for (const [key, value] of params) {
    if (key.startsWith('filter.')) filters[key.slice(7)] = value;
  }
  return {
    page: parsePositiveInteger(params.get('page'), 1),
    pageSize: parsePositiveInteger(params.get('pageSize'), options.pageSize ?? 10),
    sortField: params.get('sort') || options.sortField,
    sortOrder: params.get('order') === 'desc' ? 'desc' : params.get('order') === 'asc' ? 'asc' : options.sortOrder ?? 'asc',
    search: params.get('search') ?? options.search ?? '',
    filters,
  };
}

function writeState(state: ServerTableState): void {
  const params = new URLSearchParams(window.location.search);
  for (const key of ['page', 'pageSize', 'sort', 'order', 'search']) params.delete(key);
  for (const key of [...params.keys()]) if (key.startsWith('filter.')) params.delete(key);
  params.set('page', String(state.page));
  params.set('pageSize', String(state.pageSize));
  if (state.sortField) params.set('sort', state.sortField);
  params.set('order', state.sortOrder);
  if (state.search) params.set('search', state.search);
  for (const [key, value] of Object.entries(state.filters)) {
    if (value !== undefined && String(value).trim() !== '') params.set(`filter.${key}`, String(value));
  }
  const query = params.toString();
  window.history.replaceState(window.history.state, '', `${window.location.pathname}${query ? `?${query}` : ''}${window.location.hash}`);
}

/** Server-backed table state persisted in the current page's query string. */
export function useServerTable<T>(resource: string, options: ServerTableOptions = {}): UseServerTableResult<T> {
  const [state, setState] = useState<ServerTableState>(() => readState(options));
  const [debouncedSearch, setDebouncedSearch] = useState(state.search);
  const [data, setData] = useState<T[]>([]);
  const [total, setTotal] = state(0);
  const scopeKey = JSON.stringify(options.scope ?? {});
  const scope = useMemo(() => JSON.parse(scopeKey) as Record<string, JsonServerQueryValue>, [scopeKey]);

  const commit = useCallback((next: ServerTableState) => {
    setState(next);
    writeState(next);
  }, []);

  useEffect(() => {
    const handlePopState = () => setState(readState(options));
    window.addEventListener('popstate', handlePopState);
    return () => window.removeEventListener('popstate', handlePopState);
  }, [options]);

  useEffect(() => {
    const timer = window.setTimeout(() => setDebouncedSearch(state.search), options.debounceMs);
    return () => window.clearTimeout(timer);
  }, [state.search, options.debounceMs]);

  const query = useMemo(() => ({
    page: state.page,
    limit: state.pageSize,
    sortBy: state.sortField,
    sortOrder: state.sortOrder,
    search: debouncedSearch,
    filters: state.filters,
  }), [debouncedSearch, state]);
  const requestKey = JSON.stringify([resource, query, scope]);
  const [settledRequestKey, setSettledRequestKey] = useState<string | null>(null);
  const [loadError, setLoadError] = useState<{ requestKey: string; message: string } | null>(null);
  const loading = settledRequestKey !== requestKey;
  const error = loadError?.requestKey === requestKey ? loadError.message : null;
  useEffect(() => {
    const controller = new AbortController();
    void fetchBackendTablePage<T>(resource, query, controller.signal, { scope });
    let promise: Promise<{ data: T[]; total: number }>;

    if (options.apiMode) {
      promise = fetchApiPage<T>(resource, query, controller.signal);
    } else {
      promise = fetchJsonServerPage<T>(resource, query, controller.signal, {
        scope,
      });
    }

    void promise
      .then((result) => {
        setData(result.data);
        setTotal(result.total);
        setLoadError(null);
      })
      .catch((cause: unknown) => {
        if (controller.signal.aborted) return;
        setData([]);
        setTotal(0);
        setLoadError({
          requestKey,
          message: cause instanceof Error ? cause.message : 'Unable to load table data.',
        });
      })
      .finally(() => {
        if (!controller.signal.aborted) setSettledRequestKey(requestKey);
      });
    return () => controller.abort();
  }, [query, requestKey, resource, scope, options.apiMode]);

  const setQuery = useCallback((next: Partial<ServerTableState>) => commit({ ...state, ...next }), [commit, state]);
  const setPage = useCallback((page: number) => commit({ ...state, page: parsePositiveInteger(String(page), 1) }), [commit, state]);
  const setPageSize = useCallback((pageSize: number) => commit({ ...state, page: 1, pageSize: parsePositiveInteger(String(pageSize), 10) }), [commit, state]);
  const setSort = useCallback((sortField?: string, sortOrder: SortOrder = 'asc') => commit({ ...state, page: 1, sortField, sortOrder }), [commit, state]);
  const setSortField = useCallback((field?: string) => commit({ ...state, page: 1, sortField: field }), [commit, state]);
  const setSortOrder = useCallback((order: SortOrder) => commit({ ...state, page: 1, sortOrder: order }), [commit, state]);
  const setSearch = useCallback((search: string) => commit({ ...state, page: 1, search }), [commit, state]);
  const setFilters = useCallback((filters: FilterParams) => commit({ ...state, page: 1, filters }), [commit, state]);
  const setFilter = useCallback((field: string, value: FilterValue) => {
    const filters = { ...state.filters };
    if (value === undefined || value === '') delete filters[field];
    else filters[field] = value;
    commit({ ...state, page: 1, filters });
  }, [commit, state]);

  return { ...state, data, total, loading, error, setPage, setQuery, setPageSize, setSort, setSortField, setSortOrder, setSearch, setFilters, setFilter };
}