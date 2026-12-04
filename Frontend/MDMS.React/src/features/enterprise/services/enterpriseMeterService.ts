import { getMeters } from '../../../services/api/metersApi';
import type { MeterQueryParams } from '../../../services/api/contracts';
import { getAllAlerts, getAllMeters, mapMeterDto } from '../../../services/listQuery';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { Meter } from '../../../shared/types';
import type { EnterpriseMetersQuery } from '../types';

export async function getEnterpriseMetersPage(
  query: EnterpriseMetersQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  const page = query.page ?? 1;
  const pageSize = Math.min(query.limit ?? 10, 100);
  const params: MeterQueryParams = {
    page, pageSize,
    sortBy: query.sortBy === 'id' || query.sortBy === 'meterCode' ? 'code' : query.sortBy,
    sortDirection: query.sortOrder,
    search: query.search?.trim() || undefined,
    zoneId: query.zoneId,
    status: query.status === 'inactive' || query.status === 'deactivated' ? 'Deactivated'
      : query.status === 'maintenance' ? 'Maintenance' : query.status === 'active' ? 'Active' : undefined,
    tariffCategory: query.tariffCategory === 'commercial' ? 'Commercial'
      : query.tariffCategory === 'industrial' ? 'Industrial' : query.tariffCategory === 'residential' ? 'Residential' : undefined,
  };

  if (query.status === 'tampered') {
    const [meters, alerts] = await Promise.all([
      getAllMeters(params, signal),
      getAllAlerts({ zoneId: params.zoneId, search: 'tamper' }, signal),
    ]);
    const tamperedIds = new Set(alerts.filter((alert) =>
      `${alert.title} ${alert.message}`.toLowerCase().includes('tamper'),
    ).map((alert) => alert.meterId));
    const matches = meters.filter((meter) => tamperedIds.has(meter.id));
    const offset = (page - 1) * pageSize;
    return { data: matches.slice(offset, offset + pageSize), total: matches.length };
  }

  const result = await getMeters(params, signal);
  return { data: result.items.map(mapMeterDto), total: result.totalCount };
}
