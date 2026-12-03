import { backendHttp } from '../../../services/http';
import { getAlerts, mapBackendAlertToAlert } from '../../../services/api/alertsApi';
import { getMeters } from '../../../services/api/metersApi';
import { getZoneById as fetchBackendZoneById } from '../../../services/api/zonesApi';
import { buildReadingChartPoints, getMeterReadings } from '../../../services/readingAnalytics';
import type { Alert, ChartSeriesPoint, TimeRange, Zone } from '../../../shared/types';
import type {
  ZoneDashboardOverview,
  ZoneKpiSummary,
} from '../types';

interface BackendZoneDashboardDto {
  readonly zoneId: string;
  readonly zoneCode: string;
  readonly zoneName: string;
  readonly location: string;
  readonly activeMeters: number;
  readonly totalMeters: number;
  readonly customerCount: number;
  readonly averageUsageKwh: number;
  readonly currentMonthConsumptionKwh: number;
  readonly previousMonthConsumptionKwh: number;
  readonly pendingAlerts: number;
  readonly consumptionTrend: readonly ChartSeriesPoint[];
}

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function isTamperAlert(alert: Alert): boolean {
  const haystack = `${alert.title} ${alert.message}`.toLowerCase();
  return haystack.includes('tamper');
}

function toBackendRange(range: TimeRange): string {
  switch (range) {
    case 'day': return 'Day';
    case 'week': return 'Week';
    case 'month': return 'Month';
    case 'year': return 'Year';
  }
}

export async function getZoneById(zoneId: string, signal?: AbortSignal): Promise<Zone> {
  const dto = await fetchBackendZoneById(zoneId, signal);
  if (!dto) {
    throw new Error(`Zone '${zoneId}' was not found.`);
  }
  return {
    id: dto.id,
    code: dto.code,
    name: dto.name,
    location: dto.location,
    pincode: dto.pincode,
    description: dto.description,
    latitude: dto.latitude ?? 0,
    longitude: dto.longitude ?? 0,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status.toLowerCase() as Zone['status'],
  };
}

export async function getZoneConsumptionTrend(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  try {
    const response = await backendHttp.get<BackendZoneDashboardDto>(
      `/api/dashboard/zone/${encodeURIComponent(zoneId)}`,
      { params: { range: toBackendRange(range) }, signal },
    );
    if (response.data.consumptionTrend.length > 0) {
      return [...response.data.consumptionTrend];
    }
  } catch {
    // Fall back to meter readings aggregation if dashboard endpoint returns empty/errors
  }

  const meterPage = await getMeters({ zoneId, pageSize: 100 }, signal);
  const readings = await getMeterReadings(
    meterPage.items.map((meter) => meter.id),
    signal,
  );
  return buildReadingChartPoints(readings, range);
}

export async function getZoneKpiSummary(
  zoneId: string,
  signal?: AbortSignal,
): Promise<ZoneKpiSummary> {
  const [dashboardRes, metersPage, alertsPage] = await Promise.all([
    backendHttp.get<BackendZoneDashboardDto>(
      `/api/dashboard/zone/${encodeURIComponent(zoneId)}`,
      { params: { range: 'Month' }, signal },
    ),
    getMeters({ zoneId, pageSize: 100 }, signal),
    getAlerts({ zoneId, pageSize: 100 }, signal),
  ]);

  const dashboard = dashboardRes.data;
  const meters = metersPage.items;
  const alerts = alertsPage.items.map(mapBackendAlertToAlert);

  let activeMeters = 0;
  let inactiveMeters = 0;
  let maintenanceMeters = 0;

  for (const meter of meters) {
    const status = meter.status.toLowerCase();
    if (status === 'active') activeMeters += 1;
    else if (status === 'deactivated') inactiveMeters += 1;
    else if (status === 'maintenance') maintenanceMeters += 1;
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
    activeMeters: activeMeters || dashboard.activeMeters,
    inactiveMeters,
    maintenanceMeters,
    tamperedMeters: tamperedMeterIds.size,
    totalUsers: dashboard.customerCount,
    monthlyConsumptionKwh: round2(dashboard.currentMonthConsumptionKwh),
    averageUsageKwh: round2(dashboard.averageUsageKwh),
    previousMonthlyConsumptionKwh: round2(dashboard.previousMonthConsumptionKwh),
    openAlerts,
    pendingAlerts: pendingAlerts || dashboard.pendingAlerts,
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
