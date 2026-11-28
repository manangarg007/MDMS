import http from '../../../services/http';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { Alert, Meter, MeterStatus } from '../../../shared/types';
import type { EnterpriseMetersQuery, UpdateEnterpriseMeterInput } from '../types';

const METER_SEARCH_FIELDS = ['id', 'meterNumber', 'ownerName', 'zoneName', 'address'];
const TAMPER_ALERT_SEARCH = 'tamper';
const MAX_TAMPER_ROWS = 1000;

async function getTamperedEnterpriseMetersPage(
  query: EnterpriseMetersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  const [metersPage, alertsPage] = await Promise.all([
    getEnterpriseMetersPage({ ...query, page: 1, limit: MAX_TAMPER_ROWS, status: undefined }, signal),
    fetchJsonServerPage<Alert>(
      '/alerts',
      {
        page: 1,
        limit: MAX_TAMPER_ROWS,
        search: TAMPER_ALERT_SEARCH,
        filters: { zoneId: query.zoneId },
      },
      signal,
      { searchFields: ['title', 'message'] },
    ),
  ]);

  const tamperedMeterIds = new Set(
    alertsPage.data.flatMap((alert) => (alert.meterId ? [alert.meterId] : [])),
  );
  const matches = metersPage.data.filter((meter) => tamperedMeterIds.has(meter.id));
  const page = Math.max(1, Math.trunc(query.page ?? 1));
  const limit = Math.max(1, Math.trunc(query.limit ?? 10));
  const start = (page - 1) * limit;

  return {
    data: matches.slice(start, start + limit),
    total: matches.length,
  };
}

export async function getEnterpriseMetersPage(
  query: EnterpriseMetersQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  if (query.status === 'tampered') {
    return getTamperedEnterpriseMetersPage(query, signal);
  }

  const status = query.status === 'inactive' ? 'deactivated' : query.status;

  return fetchJsonServerPage<Meter>(
    '/meters',
    {
      page: query.page ?? 1,
      limit: query.limit ?? 10,
      sortBy: query.sortBy,
      sortOrder: query.sortOrder,
      search: query.search,
      filters: {
        zoneId: query.zoneId,
        status,
        tariffCategory: query.tariffCategory,
      },
    },
    signal,
    {
      searchFields: METER_SEARCH_FIELDS,
    },
  );
}

export async function getEnterpriseMeterById(
  meterId: string,
  signal?: AbortSignal,
): Promise<Meter> {
  const response = await http.get<Meter>(`/meters/${encodeURIComponent(meterId)}`, {
    signal,
  });
  return response.data;
}

export async function updateEnterpriseMeter(
  meterId: string,
  payload: UpdateEnterpriseMeterInput,
): Promise<Meter> {
  const response = await http.patch<Meter>(
    `/meters/${encodeURIComponent(meterId)}`,
    payload,
  );
  return response.data;
}

export async function updateEnterpriseMeterStatus(
  meterId: string,
  status: MeterStatus,
): Promise<Meter> {
  return updateEnterpriseMeter(meterId, { status });
}

export async function assignMeterToZone(
  meterId: string,
  zoneId: string,
  zoneName?: string,
): Promise<Meter> {
  return updateEnterpriseMeter(meterId, {
    zoneId,
    ...(zoneName !== undefined ? { zoneName } : {}),
  });
}
