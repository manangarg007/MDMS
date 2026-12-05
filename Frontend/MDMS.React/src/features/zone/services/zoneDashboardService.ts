import { getZoneDashboard } from '../../../services/api/dashboardApi';
import { getConsumptionReport } from '../../../services/api/reportsApi';
import { getZoneById as fetchZoneById } from '../../../services/api/zonesApi';
import { getAllAlerts, getAllMeters, mapZoneDto } from '../../../services/listQuery';
import { getConsumptionPeriod } from '../../../shared/utils/reporting';
import type { Alert, ChartSeriesPoint, TimeRange, Zone } from '../../../shared/types';
import type {
  ZoneDashboardOverview,
  ZoneKpiSummary,
} from '../types';

function isTamperAlert(alert: Alert): boolean {
  const haystack = `${alert.title} ${alert.message}`.toLowerCase();
  return haystack.includes('tamper');
}

export async function getZoneById(zoneId: string, signal?: AbortSignal): Promise<Zone> {
  const zone = await fetchZoneById(zoneId, signal);
  if (!zone) throw new Error('Zone was not found.');
  return mapZoneDto(zone);
}

export async function getZoneConsumptionTrend(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  return getConsumptionReport({
    ...getConsumptionPeriod(range),
    range,
    zoneId,
  }, signal);
}

export async function getZoneKpiSummary(
  zoneId: string,
  signal?: AbortSignal,
): Promise<ZoneKpiSummary> {
  const [meters, alerts, dashboard] = await Promise.all([
    getAllMeters({ zoneId }, signal),
    getAllAlerts({ zoneId }, signal),
    getZoneDashboard(zoneId, 'month', signal),
  ]);

  let activeMeters = 0;
  let inactiveMeters = 0;
  let maintenanceMeters = 0;

  for (const meter of meters) {
    if (meter.status === 'active') activeMeters += 1;
    else if (meter.status === 'deactivated') inactiveMeters += 1;
    else if (meter.status === 'maintenance') maintenanceMeters += 1;
  }

  const tamperedMeterIds = new Set<string>();
  let openAlerts = 0;
  let pendingAlerts = 0;

  for (const alert of alerts) {
    if (alert.status !== 'resolved') {
      openAlerts += 1;
      if (alert.meterId && isTamperAlert(alert)) {
        tamperedMeterIds.add(alert.meterId);
      }
    }
    if (alert.status === 'pending') {
      pendingAlerts += 1;
    }
  }

  return {
    totalMeters: dashboard.totalMeters,
    activeMeters,
    inactiveMeters,
    maintenanceMeters,
    tamperedMeters: tamperedMeterIds.size,
    totalUsers: dashboard.customerCount,
    monthlyConsumptionKwh: dashboard.currentMonthConsumptionKwh,
    averageUsageKwh: dashboard.averageUsageKwh,
    previousMonthlyConsumptionKwh: dashboard.previousMonthConsumptionKwh,
    openAlerts,
    pendingAlerts,
  };
}

export async function getZoneDashboardOverview(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<ZoneDashboardOverview> {
  const [zone, kpis, consumptionTrend] = await Promise.all([
    getZoneById(zoneId, signal),
    getZoneKpiSummary(zoneId, signal),
    getZoneConsumptionTrend(zoneId, range, signal),
  ]);

  return {
    zone,
    kpis,
    consumptionTrend,
  };
}
