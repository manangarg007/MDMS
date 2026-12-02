import http from '../../../services/http';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { Alert, AlertStatus } from '../../../shared/types';
import type { EnterpriseAlertsQuery } from '../types';

const ALERT_SEARCH_FIELDS = ['id', 'title', 'message', 'zoneName', 'meterId', 'meterNumber'];
const MAX_OPEN_ALERT_ROWS = 2000;

export async function getEnterpriseOpenAlertCount(signal?: AbortSignal): Promise<number> {
  const result = await getEnterpriseAlertsPage({ status: 'open', page: 1, limit: 1 }, signal);
  return result.total;
}

function getAlertSortValue(alert: Alert, sortBy: string): string {
  switch (sortBy) {
    case 'title':
      return alert.title;
    case 'severity':
      return alert.severity;
    case 'status':
      return alert.status;
    case 'zoneName':
      return alert.zoneName ?? alert.zoneId;
    case 'meterNumber':
      return alert.meterNumber ?? alert.meterId ?? '';
    case 'createdAt':
    default:
      return alert.createdAt;
  }
}

export async function getEnterpriseAlertsPage(
  query: EnterpriseAlertsQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Alert>> {
  if (query.status === 'open') {
    const openStatuses: AlertStatus[] = ['pending', 'acknowledged'];
    const pages = await Promise.all(
      openStatuses.map((status) =>
        fetchJsonServerPage<Alert>(
          '/alerts',
          {
            page: 1,
            limit: MAX_OPEN_ALERT_ROWS,
            sortBy: query.sortBy ?? 'createdAt',
            sortOrder: query.sortOrder ?? 'desc',
            search: query.search,
            filters: {
              zoneId: query.zoneId,
              meterId: query.meterId,
              severity: query.severity,
              status,
            },
          },
          signal,
          { searchFields: ALERT_SEARCH_FIELDS },
        ),
      ),
    );

    const sortBy = query.sortBy ?? 'createdAt';
    const sortOrder = query.sortOrder ?? 'desc';
    const data = pages
      .flatMap((result) => result.data)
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
      total: pages.reduce((total, result) => total + result.total, 0),
    };
  }

  return fetchJsonServerPage<Alert>(
    '/alerts',
    {
      page: query.page ?? 1,
      limit: query.limit ?? 10,
      sortBy: query.sortBy ?? 'createdAt',
      sortOrder: query.sortOrder ?? 'desc',
      search: query.search,
      filters: {
        zoneId: query.zoneId,
        meterId: query.meterId,
        severity: query.severity,
        status: query.status,
      },
    },
    signal,
    {
      searchFields: ALERT_SEARCH_FIELDS,
    },
  );
}

export async function getEnterpriseAlertById(
  alertId: string,
  signal?: AbortSignal,
): Promise<Alert> {
  const response = await http.get<Alert>(`/alerts/${encodeURIComponent(alertId)}`, {
    signal,
  });
  return response.data;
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
