import { getConsumptionReport } from '../../../services/api/reportsApi';
import { getZones, getZoneById } from '../../../services/api/zonesApi';
import { getAllUsers, mapZoneDto } from '../../../services/listQuery';
import { getConsumptionPeriod } from '../../../shared/utils/reporting';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { TimeRange, Zone } from '../../../shared/types';
import type { EnterpriseZoneDetails, EnterpriseZonesQuery } from '../types';

export async function getEnterpriseZonesPage(
  query: EnterpriseZonesQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Zone>> {
  const result = await getZones({
    page: query.page,
    pageSize: query.limit,
    sortBy: query.sortBy === 'id' ? 'code' : query.sortBy,
    sortDirection: query.sortOrder,
    search: query.search?.trim() || undefined,
    status: query.status === 'deactivated' ? 'Deactivated' : query.status === 'active' ? 'Active' : undefined,
    adminId: query.adminId,
  }, signal);
  return { data: result.items.map(mapZoneDto), total: result.totalCount };
}

export async function getEnterpriseZoneDetails(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<EnterpriseZoneDetails> {
  const [zone, users, consumptionTrend] = await Promise.all([
    getZoneById(zoneId, signal),
    getAllUsers({ zoneId }, signal),
    getConsumptionReport({ ...getConsumptionPeriod(range), range, zoneId }, signal),
  ]);
  if (!zone) throw new Error('Zone was not found.');

  return {
    zone: mapZoneDto(zone),
    metersCount: zone.totalMeters,
    activeMetersCount: zone.activeMeters,
    usersCount: users.length,
    openAlertsCount: zone.openAlerts,
    admin: users.find((user) => user.id === zone.adminId),
    consumptionTrend,
  };
}
