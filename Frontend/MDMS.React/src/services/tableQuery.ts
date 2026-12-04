import { getJson } from './http';
import type { PagedResultDto } from './api/contracts';
import type { FilterParams, FilterValue, SortOrder } from '../shared/types';

/** Query state used by paged tables. */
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

interface BackendTableOptions {
  scope?: Record<string, JsonServerQueryValue>;
}

function positiveInteger(value: number): number | undefined {
  return Number.isFinite(value) ? Math.max(1, Math.trunc(value)) : undefined;
}

function normalizeFilterValue(value: FilterValue): JsonServerQueryValue | undefined {
  if (value === undefined) return undefined;
  if (typeof value === 'string') return value.trim() || undefined;
  return value;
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
  options: BackendTableOptions = {},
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
