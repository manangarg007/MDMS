import { getJson } from '../http';
import type { ChartSeriesPoint, TimeRange } from '../../shared/types';
import type { AlertDto } from './alertsApi';

type ChartPointDto = Omit<ChartSeriesPoint, 'previousValue'> & { previousValue: number | null };

interface ZoneDashboardDto {
  activeMeters: number;
  maintenanceMeters: number;
  inactiveMeters: number;
  pendingStatusAlerts: number;
  tamperedMeters: number;
  totalMeters: number;
  customerCount: number;
  averageUsageKwh: number;
  currentMonthConsumptionKwh: number;
  previousMonthConsumptionKwh: number;
  pendingAlerts: number;
  criticalAlerts: number;
  consumptionTrend: ChartPointDto[];
}

interface EnterpriseDashboardDto {
  totalZones: number;
  activeZones: number;
  totalMeters: number;
  criticalAlerts: number;
  totalUsers: number;
  recentCriticalAlerts: AlertDto[];
  zoneConsumption: {
    zoneId: string;
    zoneName: string;
    totalConsumptionKwh: number;
    yearConsumptionKwh: number;
    rangeConsumptionKwh: number;
    activeMeters: number;
    tamperedMeters: number;
  }[];
  userBreakdown: { year: number; activeUsers: number; deactivatedUsers: number };
  consumptionTrend: ChartPointDto[] | null;
}

export function mapDashboardChart(points: readonly ChartPointDto[] | null): ChartSeriesPoint[] {
  return points?.map(({ label, value, previousValue }) => ({
    label, value, previousValue: previousValue ?? undefined,
  })) ?? [];
}

export function getEndUserDashboard(userId: string, range: TimeRange, signal?: AbortSignal) {
  return getJson<{ consumptionTrend: ChartPointDto[]; lastSyncedAtUtc: string | null }>('/api/dashboard/end-user', {
    params: { userId, range }, signal,
  });
}

export function getZoneDashboard(zoneId: string, range: TimeRange, signal?: AbortSignal) {
  return getJson<ZoneDashboardDto>(`/api/dashboard/zone/${encodeURIComponent(zoneId)}`, {
    params: { range }, signal,
  });
}

export function getEnterpriseDashboard(range: TimeRange, signal?: AbortSignal, year?: number) {
  return getJson<EnterpriseDashboardDto>('/api/dashboard/enterprise', {
    params: { range, year }, signal,
  });
}
