import http from '../../../services/http';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { AuditLog } from '../../../shared/types';
import type {
  CreateEnterpriseAuditLogInput,
  EnterpriseAuditLogsQuery,
} from '../types';

const AUDIT_SEARCH_FIELDS = ['id', 'userId', 'userName', 'action', 'resource'];
const MAX_AUDIT_RANGE_ROWS = 2000;

function toDayStartIso(date?: string): string | undefined {
  const trimmed = date?.trim();
  if (!trimmed) return undefined;
  return trimmed.includes('T') ? trimmed : `${trimmed}T00:00:00.000Z`;
}

function toDayEndIso(date?: string): string | undefined {
  const trimmed = date?.trim();
  if (!trimmed) return undefined;
  return trimmed.includes('T') ? trimmed : `${trimmed}T23:59:59.999Z`;
}

export async function getEnterpriseAuditLogsPage(
  query: EnterpriseAuditLogsQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<AuditLog>> {
  const fromIso = toDayStartIso(query.from);
  const toIso = toDayEndIso(query.to);

  if (fromIso || toIso) {
    const allMatching = await fetchJsonServerPage<AuditLog>(
      '/auditLogs',
      {
        page: 1,
        limit: MAX_AUDIT_RANGE_ROWS,
        sortBy: query.sortBy ?? 'timestamp',
        sortOrder: query.sortOrder ?? 'desc',
        search: query.search,
        filters: {
          userId: query.userId,
          status: query.status,
        },
      },
      signal,
      {
        searchFields: AUDIT_SEARCH_FIELDS,
      },
    );

    const filtered = allMatching.data.filter((entry) => {
      if (fromIso && entry.timestamp < fromIso) return false;
      if (toIso && entry.timestamp > toIso) return false;
      return true;
    });

    const page = Math.max(1, Math.trunc(query.page ?? 1));
    const limit = Math.max(1, Math.trunc(query.limit ?? 10));
    const start = (page - 1) * limit;

    return {
      data: filtered.slice(start, start + limit),
      total: filtered.length,
    };
  }

  return fetchJsonServerPage<AuditLog>(
    '/auditLogs',
    {
      page: query.page ?? 1,
      limit: query.limit ?? 10,
      sortBy: query.sortBy ?? 'timestamp',
      sortOrder: query.sortOrder ?? 'desc',
      search: query.search,
      filters: {
        userId: query.userId,
        status: query.status,
      },
    },
    signal,
    {
      searchFields: AUDIT_SEARCH_FIELDS,
    },
  );
}

export async function getEnterpriseAuditLogById(
  logId: string,
  signal?: AbortSignal,
): Promise<AuditLog> {
  const response = await http.get<AuditLog>(`/auditLogs/${encodeURIComponent(logId)}`, {
    signal,
  });
  return response.data;
}

export async function createEnterpriseAuditLog(
  payload: CreateEnterpriseAuditLogInput,
): Promise<AuditLog> {
  const body: Omit<AuditLog, 'id'> = {
    timestamp: payload.timestamp ?? new Date().toISOString(),
    userId: payload.userId,
    userName: payload.userName,
    action: payload.action,
    resource: payload.resource,
    status: payload.status ?? 'success',
  };

  const response = await http.post<AuditLog>('/auditLogs', body);
  return response.data;
}
