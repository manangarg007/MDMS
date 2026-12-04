import { getJson, patchJson } from '../http';
import type { JsonServerTableQuery } from '../tableQuery';
import type { Alert, AlertSeverity, AlertStatus } from '../../shared/types';
import type { AlertListQuery, AlertListSort, PagedResultDto } from './contracts';

export interface AlertDto {
  id: string;
  code: string;
  zoneId: string;
  zoneName: string;
  meterId: string | null;
  meterNumber: string | null;
  title: string;
  message: string;
  severity: 'Info' | 'Warning' | 'Critical';
  status: 'Pending' | 'Acknowledged' | 'Resolved';
  createdAtUtc: string;
  acknowledgedAtUtc: string | null;
  resolvedAtUtc: string | null;
}

export type AlertTableRow = Alert & { code: string; isRead: boolean };

const SORT_FIELDS: readonly AlertListSort[] = ['code', 'title', 'severity', 'status', 'createdAtUtc', 'zoneName'];

async function loadAlertsPage(
  role: 'user' | 'zone' | 'enterprise',
  query: JsonServerTableQuery,
  signal?: AbortSignal,
) {
  const { zoneId, severity, status, isRead } = query.filters ?? {};
  const params: AlertListQuery = {
    page: query.page,
    pageSize: query.limit,
    search: query.search?.trim() || undefined,
    sortBy: SORT_FIELDS.find((field) => field === query.sortBy) ?? 'createdAtUtc',
    sortDirection: query.sortOrder,
    zoneId: role === 'enterprise' && typeof zoneId === 'string' ? zoneId || undefined : undefined,
    severity: role !== 'user' && (severity === 'info' || severity === 'warning' || severity === 'critical')
      ? severity : undefined,
    status: role !== 'user' && (status === 'pending' || status === 'acknowledged' || status === 'resolved')
      ? status : undefined,
    isRead: role === 'user' && (isRead === 'true' || isRead === 'false') ? isRead === 'true' : undefined,
  };

  const result = await getAlerts(params, signal);
  return { data: result.items.map(mapAlertDto), total: result.totalCount };
}

export function getAlerts(params?: Partial<AlertListQuery> & { meterId?: string }, signal?: AbortSignal) {
  return getJson<PagedResultDto<AlertDto>>('/api/alerts', { params, signal });
}

export function mapAlertDto(alert: AlertDto): AlertTableRow {
  return {
    id: alert.id,
    code: alert.code,
    zoneId: alert.zoneId,
    zoneName: alert.zoneName,
    meterId: alert.meterId ?? undefined,
    meterNumber: alert.meterNumber ?? undefined,
    title: alert.title,
    message: alert.message,
    severity: alert.severity.toLowerCase() as AlertSeverity,
    status: alert.status.toLowerCase() as AlertStatus,
    createdAt: alert.createdAtUtc,
    acknowledgedAt: alert.acknowledgedAtUtc ?? undefined,
    resolvedAt: alert.resolvedAtUtc ?? undefined,
    isRead: Boolean(alert.acknowledgedAtUtc) || alert.status !== 'Pending',
  };
}

export function loadEndUserAlertsPage(query: JsonServerTableQuery, signal?: AbortSignal) {
  return loadAlertsPage('user', query, signal);
}

export function loadZoneAlertsPage(query: JsonServerTableQuery, signal?: AbortSignal) {
  return loadAlertsPage('zone', query, signal);
}

export function loadEnterpriseAlertsPage(query: JsonServerTableQuery, signal?: AbortSignal) {
  return loadAlertsPage('enterprise', query, signal);
}

export async function setAlertStatus(id: string, status: 'acknowledged' | 'resolved') {
  await patchJson<AlertDto>(`/api/alerts/${encodeURIComponent(id)}/status`, {
    status: status === 'acknowledged' ? 'Acknowledged' : 'Resolved',
  });
}
