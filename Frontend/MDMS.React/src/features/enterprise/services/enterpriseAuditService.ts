import http, { backendHttp } from '../../../services/http';
import type { PagedResultDto } from '../../../services/api/contracts';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { AuditLog, AuditLogStatus } from '../../../shared/types';
import type {
  CreateEnterpriseAuditLogInput,
  EnterpriseAuditLogsQuery,
} from '../types';

interface BackendAuditLogDto {
  readonly id: string;
  readonly code: string;
  readonly timestampUtc: string;
  readonly userId: string | null;
  readonly userName: string;
  readonly action: string;
  readonly resource: string;
  readonly resourceId: string | null;
  readonly status: string;
  readonly details: string | null;
}

function mapAuditLog(dto: BackendAuditLogDto): AuditLog {
  return {
    id: dto.id,
    code: dto.code,
    timestamp: dto.timestampUtc,
    userId: dto.userId ?? '',
    userName: dto.userName,
    action: dto.action,
    resource: dto.resource,
    status: dto.status.toLowerCase() as AuditLogStatus,
  };
}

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
  const fromUtc = toDayStartIso(query.from);
  const toUtc = toDayEndIso(query.to);

  const response = await backendHttp.get<PagedResultDto<BackendAuditLogDto>>('/api/audit-logs', {
    params: {
      userId: query.userId || undefined,
      status: query.status ? (query.status.toLowerCase() === 'failed' ? 'Failed' : 'Success') : undefined,
      fromUtc,
      toUtc,
      search: query.search || undefined,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy ?? 'timestampUtc',
      sortDirection: query.sortOrder ?? 'desc',
    },
    signal,
  });

  return {
    data: response.data.items.map(mapAuditLog),
    total: response.data.totalCount,
  };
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
