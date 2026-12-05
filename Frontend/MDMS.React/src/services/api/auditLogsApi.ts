import { getJson } from '../http';
import { downloadApiFile } from './fileDownloadsApi';
import type { JsonServerTableQuery } from '../tableQuery';
import type { AuditLog, AuditLogStatus } from '../../shared/types';
import type { AuditLogListQuery, AuditLogListSort, PagedResultDto } from './contracts';

type AuditLogDto = Omit<AuditLog, 'timestamp' | 'userId' | 'status'> & {
  code: string;
  timestampUtc: string;
  userId: string | null;
  status: 'Success' | 'Failed';
};

export type AuditLogTableRow = AuditLog & { code: string };

const SORT_FIELDS: readonly AuditLogListSort[] = ['code', 'timestampUtc', 'userName', 'action', 'resource', 'status'];
export interface AuditLogExportFilters {
  userId?: string;
  resource?: string;
  status?: AuditLogStatus;
  fromUtc?: string;
  toUtc?: string;
  search?: string;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

export function downloadAuditLogExport(
  format: 'csv' | 'pdf',
  filters: AuditLogExportFilters,
): Promise<void> {
  return downloadApiFile('/api/reports/audit-logs', `audit-logs.${format}`, {
    format,
    ...filters,
  });
}

export async function loadAuditLogsPage(query: JsonServerTableQuery, signal?: AbortSignal) {
  const { userId, resource, status, fromDate, toDate } = query.filters ?? {};
  const params: AuditLogListQuery = {
    page: query.page,
    pageSize: query.limit,
    search: query.search?.trim() || undefined,
    sortBy: SORT_FIELDS.find((field) => field === query.sortBy) ?? 'timestampUtc',
    sortDirection: query.sortOrder,
    userId: typeof userId === 'string' ? userId || undefined : undefined,
    resource: typeof resource === 'string' ? resource.trim() || undefined : undefined,
    status: status === 'success' || status === 'failed' ? status : undefined,
    fromUtc: typeof fromDate === 'string' && fromDate ? `${fromDate}T00:00:00Z` : undefined,
    toUtc: typeof toDate === 'string' && toDate ? `${toDate}T23:59:59.9999999Z` : undefined,
  };
  const result = await getJson<PagedResultDto<AuditLogDto>>('/api/audit-logs', { params, signal });
  const data: AuditLogTableRow[] = result.items.map(({ timestampUtc, userId, status, ...log }) => ({
    ...log,
    timestamp: timestampUtc,
    userId: userId ?? '',
    status: status.toLowerCase() as AuditLogStatus,
  }));
  return { data, total: result.totalCount };
}

export async function getAuditLogUsers(signal?: AbortSignal) {
  const users: { id: string; name: string }[] = [];
  let page = 1;
  while (true) {
    const result = await getJson<PagedResultDto<{ id: string; name: string }>>('/api/users', {
      params: { page, pageSize: 100, sortBy: 'name', sortDirection: 'asc' },
      signal,
    });
    users.push(...result.items);
    if (page >= result.totalPages || result.items.length === 0) return users;
    page += 1;
  }
}
