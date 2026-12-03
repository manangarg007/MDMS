import http, { getJson } from './http';
import type { PagedResultDto } from './api/contracts';
import type { FilterParams, FilterValue, SortOrder } from '../shared/types';

/** Query state used by JSON Server 1.x table requests. */
export interface JsonServerTableQuery<TFilters extends FilterParams = FilterParams> {
  page: number;
  limit: number;
  sortBy?: string;
  sortOrder?: SortOrder;
  search?: string;
  filters?: TFilters;
}

export type JsonServerQueryValue = string | number | boolean;
export type JsonServerQueryParams = Record<string, JsonServerQueryValue | undefined>;

export interface JsonServerPage<T> {
  data: T[];
  total: number;
}

export interface JsonServerFetchOptions {
  /** Applied last so URL-controlled filters cannot replace a session scope. */
  scope?: Record<string, JsonServerQueryValue>;
  /** Retained for existing callers; JSON Server 1.x `q` searches the resource fields. */
  searchFields?: string[];
  /** Additional JSON Server v1 clauses used by existing feature services. */
  where?: Record<string, unknown>;
}

interface JsonServerPaginatedResponse<T> {
  data: T[];
  items?: number;
  pages?: number;
}

const RESERVED_QUERY_FIELDS = new Set(['_page', '_limit', '_per_page', '_sort', '_order', '_where', 'q']);

function positiveInteger(value: number): number | undefined {
  return Number.isFinite(value) ? Math.max(1, Math.trunc(value)) : undefined;
}

function normalizeFilterValue(value: FilterValue): JsonServerQueryValue | undefined {
  if (value === undefined) return undefined;
  if (typeof value === 'string') return value.trim() || undefined;
  return value;
}

function parseCount(value: unknown): number | undefined {
  const count = typeof value === 'string' ? Number(value) : value;
  return typeof count === 'number' && Number.isSafeInteger(count) && count >= 0 ? count : undefined;
}

/** Build parameters in JSON Server 1.x format. Scope always wins filter collisions. */
export function buildJsonServerQueryParams<TFilters extends FilterParams>(
  query: JsonServerTableQuery<TFilters>,
  scope: Record<string, JsonServerQueryValue> = {},
): JsonServerQueryParams {
  const params: JsonServerQueryParams = {};
  const page = positiveInteger(query.page);
  const perPage = positiveInteger(query.limit);
  if (page !== undefined) params._page = page;
  if (perPage !== undefined) params._per_page = perPage;

  const sortBy = query.sortBy?.trim();
  if (sortBy) params._sort = query.sortOrder === 'desc' ? `-${sortBy}` : sortBy;

  const search = query.search?.trim();
  if (search) params.q = search;

  for (const [field, value] of Object.entries(query.filters ?? {})) {
    if (RESERVED_QUERY_FIELDS.has(field)) continue;
    const normalized = normalizeFilterValue(value);
    if (normalized !== undefined) params[field] = normalized;
  }

  // Fixed scope is written last and cannot be overridden by filters from the URL.
  for (const [field, value] of Object.entries(scope)) params[field] = value;
  return params;
}

/** Fetch a JSON Server 1.x page and normalize its metadata envelope. */
export async function fetchJsonServerPage<T>(
  resource: string,
  query: JsonServerTableQuery,
  signal?: AbortSignal,
  options: JsonServerFetchOptions = {},
): Promise<JsonServerPage<T>> {
  const params = buildJsonServerQueryParams(query, options.scope);
  const searchFields = options.searchFields?.filter((field) => field.trim().length > 0) ?? [];
  if (options.where || (query.search?.trim() && searchFields.length > 0)) {
    const where: Record<string, unknown> = { ...options.where };
    if (query.search?.trim() && searchFields.length > 0) {
      delete params.q;
      where.or = searchFields.map((field) => ({ [field]: { contains: query.search!.trim() } }));
    }
    params._where = JSON.stringify(where);
  }
  const response = await http.get<T[] | JsonServerPaginatedResponse<T>>(resource, {
    params,
    signal,
  });
  const payload = response.data;
  const data = Array.isArray(payload) ? payload : payload.data;
  const total = parseCount(response.headers['x-total-count'])
    ?? (Array.isArray(payload) ? undefined : parseCount(payload.items))
    ?? data.length;
  return { data, total };
}

const RESERVED_BACKEND_QUERY_FIELDS = new Set(['page', 'pageSize', 'sortBy', 'sortDirection', 'search']);

function resolveBackendResourcePath(resource: string): string {
  const trimmed = resource.trim().replace(/^\/+/, '');
  if (trimmed.startsWith('api/')) {
    return `/${trimmed}`;
  }
  return `/api/${trimmed}`;
}

/** Build parameters in the ASP.NET Core API contract format. Scope always wins filter collisions. */
export function buildBackendTableParams<TFilters extends FilterParams>(
  query: JsonServerTableQuery<TFilters>,
  scope: Record<string, JsonServerQueryValue> = {},
): JsonServerQueryParams {
  const params: JsonServerQueryParams = {};
  const page = positiveInteger(query.page);
  const pageSize = positiveInteger(query.limit);
  if (page !== undefined) params.page = page;
  if (pageSize !== undefined) params.pageSize = pageSize;

  const sortBy = query.sortBy?.trim();
  if (sortBy) {
    params.sortBy = sortBy;
    params.sortDirection = query.sortOrder === 'desc' ? 'desc' : 'asc';
  }

  const search = query.search?.trim();
  if (search) params.search = search;

  for (const [field, value] of Object.entries(query.filters ?? {})) {
    if (RESERVED_BACKEND_QUERY_FIELDS.has(field)) continue;
    const normalized = normalizeFilterValue(value);
    if (normalized !== undefined) params[field] = normalized;
  }

  // Fixed scope is written last and cannot be overridden by filters from the URL.
  for (const [field, value] of Object.entries(scope)) {
    params[field] = value;
  }
  return params;
}

/** Fetch a paged list from the ASP.NET Core API and normalize it for useServerTable. */
export async function fetchBackendTablePage<T>(
  resource: string,
  query: JsonServerTableQuery,
  signal?: AbortSignal,
  options: JsonServerFetchOptions = {},
): Promise<JsonServerPage<T>> {
  const params = buildBackendTableParams(query, options.scope);
  const result = await getJson<PagedResultDto<T>>(
    resolveBackendResourcePath(resource),
    { params, signal },
  );
  return {
    data: [...result.items],
    total: result.totalCount,
  };
}
