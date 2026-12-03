import http from '../../../services/http';
import {
  getMeterById as fetchBackendMeterById,
  getMeters as fetchBackendMeters,
  mapBackendMeterToMeter,
  toBackendMeterStatus,
  toBackendTariffCategory,
} from '../../../services/api/metersApi';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { Meter } from '../../../shared/types';
import type {
  EnterpriseMetersQuery,
  UpdateEnterpriseMeterInput,
} from '../types';
import { getEnterpriseAlertsPage } from './enterpriseAlertService';

const TAMPER_ALERT_SEARCH = 'tamper';
const MAX_ENTERPRISE_TAMPER_ROWS = 100;

async function getTamperedMetersPage(
  query: EnterpriseMetersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  const [metersPage, alertsPage] = await Promise.all([
    getEnterpriseMetersPage({ ...query, page: 1, limit: MAX_ENTERPRISE_TAMPER_ROWS, status: undefined }, signal),
    getEnterpriseAlertsPage({
      zoneId: query.zoneId,
      page: 1,
      limit: MAX_ENTERPRISE_TAMPER_ROWS,
      search: TAMPER_ALERT_SEARCH,
    }, signal),
  ]);
  const tamperedMeterIds = new Set(
    alertsPage.data.flatMap((alert) => alert.meterId ? [alert.meterId] : []),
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
  query: EnterpriseMetersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  if (query.status === 'tampered') {
    return getTamperedMetersPage(query, signal);
  }

  const result = await fetchBackendMeters(
    {
      zoneId: query.zoneId,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy,
      sortDirection: query.sortOrder,
      search: query.search,
      status: toBackendMeterStatus(query.status),
      tariffCategory: toBackendTariffCategory(query.tariffCategory),
    },
    signal,
  );

  return {
    data: result.items.map(mapBackendMeterToMeter),
    total: result.totalCount,
  };
}

export async function getEnterpriseMeterById(
  meterId: string,
  signal?: AbortSignal,
): Promise<Meter> {
  const dto = await fetchBackendMeterById(meterId, signal);
  if (!dto) {
    throw new Error(`Meter '${meterId}' was not found.`);
  }
  return mapBackendMeterToMeter(dto);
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
