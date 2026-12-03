import { backendHttp } from '../../../services/http';
import { getAlerts as fetchBackendAlerts, mapBackendAlertToAlert } from '../../../services/api/alertsApi';
import type { PagedResultDto } from '../../../services/api/contracts';
import { getMeters as fetchBackendMeters, mapBackendMeterToMeter } from '../../../services/api/metersApi';
import { getZones as fetchBackendZones } from '../../../services/api/zonesApi';
import { buildReadingChartPoints, getMeterReadings } from '../../../services/readingAnalytics';
import { REFERENCE_DATE } from '../../../shared/config/demo';
import { sumReadingsByZone } from '../../../shared/utils/chartGrouping';
import type {
  Alert,
  Bill,
  ChartSeriesPoint,
  Meter,
  TimeRange,
  User,
  UserRole,
  UserStatus,
  Zone,
  ZoneStatus,
} from '../../../shared/types';
import type {
  ZoneConsumptionPeriod,
  ZoneConsumptionTotal,
} from '../../../shared/utils/chartGrouping';
import type {
  EnterpriseDashboardOverview,
  EnterpriseKpiSummary,
  ZoneComparisonItem,
} from '../types';

interface BackendUserDto {
  readonly id: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly role: string;
  readonly status: string;
  readonly zoneId: string | null;
  readonly zoneName: string | null;
  readonly meterCount: number;
  readonly createdAtUtc: string;
  readonly deactivatedAtUtc: string | null;
}

interface BackendBillDto {
  readonly id: string;
  readonly userId: string;
  readonly meterId: string;
  readonly billingMonth: string;
  readonly units: number;
  readonly amount: number;
  readonly generatedDate: string;
  readonly dueDate: string;
  readonly paidDate?: string | null;
  readonly status: string;
}

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function isTamperAlert(alert: Alert): boolean {
  const haystack = `${alert.title} ${alert.message}`.toLowerCase();
  return haystack.includes('tamper');
}

function mapRole(role: string): UserRole {
  switch (role.toLowerCase()) {
    case 'zoneadmin': return 'zone';
    case 'enterpriseadmin': return 'enterprise';
    default: return 'end-user';
  }
}

async function fetchAllBackendZones(signal?: AbortSignal): Promise<Zone[]> {
  const page = await fetchBackendZones({ page: 1, pageSize: 100 }, signal);
  return page.items.map((dto) => ({
    id: dto.id,
    name: dto.name,
    location: dto.location,
    pincode: dto.pincode,
    description: dto.description,
    latitude: dto.latitude ?? 0,
    longitude: dto.longitude ?? 0,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status.toLowerCase() as ZoneStatus,
  }));
}

async function fetchAllBackendMeters(signal?: AbortSignal): Promise<Meter[]> {
  const page = await fetchBackendMeters({ page: 1, pageSize: 100 }, signal);
  return page.items.map(mapBackendMeterToMeter);
}

async function fetchAllBackendUsers(signal?: AbortSignal): Promise<User[]> {
  const res = await backendHttp.get<PagedResultDto<BackendUserDto>>('/api/users', {
    params: { page: 1, pageSize: 100 },
    signal,
  });
  return res.data.items.map((dto) => ({
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: mapRole(dto.role),
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    meterCount: dto.meterCount,
    status: dto.status.toLowerCase() as UserStatus,
    createdAt: dto.createdAtUtc,
    deactivatedAt: dto.deactivatedAtUtc,
  }));
}

async function fetchAllBackendAlerts(signal?: AbortSignal): Promise<Alert[]> {
  const page = await fetchBackendAlerts({ page: 1, pageSize: 100 }, signal);
  return page.items.map(mapBackendAlertToAlert);
}

async function fetchAllBackendBills(signal?: AbortSignal): Promise<Bill[]> {
  const res = await backendHttp.get<PagedResultDto<BackendBillDto>>('/api/bills', {
    params: { page: 1, pageSize: 100 },
    signal,
  });
  return res.data.items.map((dto) => ({
    id: dto.id,
    userId: dto.userId,
    meterId: dto.meterId,
    month: dto.billingMonth,
    units: dto.units,
    amount: dto.amount,
    generatedDate: dto.generatedDate,
    dueDate: dto.dueDate,
    paidDate: dto.paidDate ?? undefined,
    status: dto.status.toLowerCase() as Bill['status'],
  }));
}

function computeMonthlyRevenue(bills: Bill[]): {
  monthlyRevenue: number;
  paidRevenue: number;
  outstandingRevenue: number;
} {
  if (bills.length === 0) {
    return { monthlyRevenue: 0, paidRevenue: 0, outstandingRevenue: 0 };
  }

  let latestMonth = bills[0].month;
  for (const bill of bills) {
    if (bill.month > latestMonth) {
      latestMonth = bill.month;
    }
  }

  let monthlyRevenue = 0;
  let paidRevenue = 0;
  let outstandingRevenue = 0;

  for (const bill of bills) {
    if (bill.month !== latestMonth) continue;
    monthlyRevenue += bill.amount;
    if (bill.status === 'paid') {
      paidRevenue += bill.amount;
    } else {
      outstandingRevenue += bill.amount;
    }
  }

  return {
    monthlyRevenue: round2(monthlyRevenue),
    paidRevenue: round2(paidRevenue),
    outstandingRevenue: round2(outstandingRevenue),
  };
}

export async function getEnterpriseConsumptionTrend(
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const meters = await fetchAllBackendMeters(signal);
  const readings = await getMeterReadings(
    meters.map((meter) => meter.id),
    signal,
  );
  return buildReadingChartPoints(readings, range);
}

export async function getEnterpriseKpiSummary(
  signal?: AbortSignal,
): Promise<EnterpriseKpiSummary> {
  const [zones, meters, users, alerts, bills, monthTrend] =
    await Promise.all([
      fetchAllBackendZones(signal),
      fetchAllBackendMeters(signal),
      fetchAllBackendUsers(signal),
      fetchAllBackendAlerts(signal),
      fetchAllBackendBills(signal),
      getEnterpriseConsumptionTrend('month', signal),
    ]);

  let activeZones = 0;
  for (const zone of zones) {
    if (zone.status === 'active') activeZones += 1;
  }

  let activeMeters = 0;
  let inactiveMeters = 0;
  let maintenanceMeters = 0;
  for (const meter of meters) {
    if (meter.status === 'active') activeMeters += 1;
    else if (meter.status === 'deactivated') inactiveMeters += 1;
    else if (meter.status === 'maintenance') maintenanceMeters += 1;
  }

  let activeUsers = 0;
  for (const user of users) {
    if (user.status === 'active') activeUsers += 1;
  }

  const tamperedMeterIds = new Set<string>();
  let openAlerts = 0;
  let criticalAlerts = 0;
  let pendingAlerts = 0;

  for (const alert of alerts) {
    if (alert.status !== 'resolved') {
      openAlerts += 1;
      if (alert.severity === 'critical') {
        criticalAlerts += 1;
      }
      if (alert.meterId && isTamperAlert(alert)) {
        tamperedMeterIds.add(alert.meterId);
      }
    }
    if (alert.status === 'pending') {
      pendingAlerts += 1;
    }
  }

  let monthlyConsumptionKwh = 0;
  let previousMonthlyConsumptionKwh = 0;
  for (const point of monthTrend) {
    monthlyConsumptionKwh += point.value;
    previousMonthlyConsumptionKwh += point.previousValue ?? 0;
  }

  const { monthlyRevenue, paidRevenue, outstandingRevenue } =
    computeMonthlyRevenue(bills);

  return {
    totalZones: zones.length,
    activeZones,
    totalMeters: meters.length,
    activeMeters,
    inactiveMeters,
    maintenanceMeters,
    tamperedMeters: tamperedMeterIds.size,
    totalUsers: users.length,
    activeUsers,
    monthlyConsumptionKwh: round2(monthlyConsumptionKwh),
    previousMonthlyConsumptionKwh: round2(previousMonthlyConsumptionKwh),
    monthlyRevenue,
    paidRevenue,
    outstandingRevenue,
    openAlerts,
    criticalAlerts,
    pendingAlerts,
  };
}

export async function getEnterpriseZoneComparison(
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<ZoneComparisonItem[]> {
  const [zones, meters, users, alerts] = await Promise.all([
    fetchAllBackendZones(signal),
    fetchAllBackendMeters(signal),
    fetchAllBackendUsers(signal),
    fetchAllBackendAlerts(signal),
  ]);
  const readings = await getMeterReadings(meters.map((meter) => meter.id), signal);
  const meterZone = new Map(meters.map((meter) => [meter.id, meter.zoneId]));
  const readingsByZone = new Map<string, typeof readings>();
  for (const reading of readings) {
    const zoneId = meterZone.get(reading.meterId);
    if (!zoneId) continue;
    const zoneReadings = readingsByZone.get(zoneId) ?? [];
    zoneReadings.push(reading);
    readingsByZone.set(zoneId, zoneReadings);
  }

  return zones.map((zone) => {
    const zoneMeters = meters.filter(
      (meter) => meter.zoneId === zone.id,
    );
    const activeMeters = zoneMeters.filter(
      (meter) => meter.status === 'active',
    ).length;
    const zoneUsers = users.filter((user) => user.zoneId === zone.id);
    const zoneAlerts = alerts.filter(
      (alert) => alert.zoneId === zone.id && alert.status !== 'resolved',
    );
    const tamperedMeterIds = new Set(
      zoneAlerts
        .filter((alert) => alert.meterId && isTamperAlert(alert))
        .map((alert) => alert.meterId as string),
    );
    const consumptionPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], range);
    const monthlyPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], 'month');

    return {
      zoneId: zone.id,
      zoneName: zone.name,
      latitude: zone.latitude,
      longitude: zone.longitude,
      status: zone.status,
      adminName: zone.adminName,
      totalMeters: zoneMeters.length,
      activeMeters,
      tamperedMeters: tamperedMeterIds.size,
      totalUsers: zoneUsers.length,
      consumptionKwh: round2(consumptionPoints.reduce((sum, point) => sum + point.value, 0)),
      monthlyConsumptionKwh: round2(monthlyPoints.reduce((sum, point) => sum + point.value, 0)),
      openAlerts: zoneAlerts.length,
      criticalAlerts: zoneAlerts.filter((alert) => alert.severity === 'critical').length,
    };
  });
}

export async function getEnterpriseZoneConsumptionHeatmap(
  signal?: AbortSignal,
): Promise<Record<ZoneConsumptionPeriod, ZoneConsumptionTotal[]>> {
  const [zones, meters] = await Promise.all([
    fetchAllBackendZones(signal),
    fetchAllBackendMeters(signal),
  ]);
  const readings = await getMeterReadings(
    meters.map((meter) => meter.id),
    signal,
  );

  return {
    month: sumReadingsByZone(
      zones,
      meters,
      readings,
      'month',
      REFERENCE_DATE,
    ),
    year: sumReadingsByZone(
      zones,
      meters,
      readings,
      'year',
      REFERENCE_DATE,
    ),
  };
}

export async function getEnterpriseDashboardOverview(
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<EnterpriseDashboardOverview> {
  const [kpis, consumptionTrend, zoneComparison, criticalAlertsPage] =
    await Promise.all([
      getEnterpriseKpiSummary(signal),
      getEnterpriseConsumptionTrend(range, signal),
      getEnterpriseZoneComparison(range, signal),
      fetchBackendAlerts(
        {
          page: 1,
          pageSize: 5,
          sortBy: 'createdAtUtc',
          sortDirection: 'desc',
          severity: 'Critical',
        },
        signal,
      ),
    ]);

  return {
    kpis,
    consumptionTrend,
    zoneComparison,
    recentCriticalAlerts: criticalAlertsPage.items.map(mapBackendAlertToAlert),
  };
}
