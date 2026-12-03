import http from '../../../services/http';
import {
  getAlertById as fetchBackendAlertById,
  getAlerts as fetchBackendAlerts,
  mapBackendAlertToAlert,
  toBackendAlertSeverity,
  toBackendAlertStatus,
} from '../../../services/api/alertsApi';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { Alert, AlertStatus } from '../../../shared/types';
import type { EnterpriseAlertsQuery } from '../types';

const MAX_OPEN_ALERT_ROWS = 100;

export async function getEnterpriseOpenAlertCount(signal?: AbortSignal): Promise<number> {
  const result = await getEnterpriseAlertsPage({ status: 'open', page: 1, limit: 1 }, signal);
  return result.total;
}

function getAlertSortValue(alert: Alert, sortBy: string): string {
  switch (sortBy) {
    case 'zoneName': return alert.zoneName ?? '';
    case 'title': return alert.title;
    case 'severity': return alert.severity;
    case 'status': return alert.status;
    case 'meterNumber': return alert.meterNumber ?? '';
    case 'createdAt':
    default: return alert.createdAt;
  }
}

export async function getEnterpriseAlertsPage(
  query: EnterpriseAlertsQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Alert>> {
  if (query.status === 'open') {
    const openStatuses = ['Pending', 'Acknowledged'] as const;
    const pages = await Promise.all(openStatuses.map((status) =>
      fetchBackendAlerts(
        {
          zoneId: query.zoneId,
          meterId: query.meterId,
          severity: toBackendAlertSeverity(query.severity),
          status,
          search: query.search,
          page: 1,
          pageSize: MAX_OPEN_ALERT_ROWS,
          sortBy: query.sortBy ?? 'createdAtUtc',
          sortDirection: query.sortOrder ?? 'desc',
        },
        signal,
      ),
    ));

    const sortBy = query.sortBy ?? 'createdAt';
    const sortOrder = query.sortOrder ?? 'desc';
    const data = pages
      .flatMap((page) => page.items.map(mapBackendAlertToAlert))
      .sort((left, right) => {
        const comparison = getAlertSortValue(left, sortBy).localeCompare(
          getAlertSortValue(right, sortBy),
          undefined,
          { numeric: true, sensitivity: 'base' },
        );
        return sortOrder === 'asc' ? comparison : -comparison;
      });
    const page = Math.max(1, Math.trunc(query.page ?? 1));
    const limit = Math.max(1, Math.trunc(query.limit ?? 10));

    return {
      data: data.slice((page - 1) * limit, page * limit),
      total: pages.reduce((total, result) => total + result.totalCount, 0),
    };
  }

  const result = await fetchBackendAlerts(
    {
      zoneId: query.zoneId,
      meterId: query.meterId,
      severity: toBackendAlertSeverity(query.severity),
      status: toBackendAlertStatus(query.status),
      search: query.search,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy ?? 'createdAtUtc',
      sortDirection: query.sortOrder ?? 'desc',
    },
    signal,
  );

  return {
    data: result.items.map(mapBackendAlertToAlert),
    total: result.totalCount,
  };
}

export async function getEnterpriseAlertById(
  alertId: string,
  signal?: AbortSignal,
): Promise<Alert> {
  const dto = await fetchBackendAlertById(alertId, signal);
  if (!dto) {
    throw new Error(`Alert '${alertId}' was not found.`);
  }
  return mapBackendAlertToAlert(dto);
}

export async function updateEnterpriseAlertStatus(
  alertId: string,
  status: AlertStatus,
): Promise<Alert> {
  const now = new Date().toISOString();
  const payload: Partial<Alert> = { status };

  if (status === 'acknowledged') {
    payload.acknowledgedAt = now;
  } else if (status === 'resolved') {
    payload.resolvedAt = now;
  }

  const response = await http.patch<Alert>(
    `/alerts/${encodeURIComponent(alertId)}`,
    payload,
  );
  return response.data;
}

export async function acknowledgeEnterpriseAlert(alertId: string): Promise<Alert> {
  return updateEnterpriseAlertStatus(alertId, 'acknowledged');
}

export async function resolveEnterpriseAlert(alertId: string): Promise<Alert> {
  return updateEnterpriseAlertStatus(alertId, 'resolved');
}
