import http from '../../../services/http';
import { buildReadingChartPoints, getMeterReadings } from '../../../services/readingAnalytics';
import { buildReadingChartPoints, getMeterReadings } from '../../../services/readingAnalytics';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import { REFERENCE_DATE } from '../../../shared/config/demo';
import { sumReadingsByZone } from '../../../shared/utils/chartGrouping';
import type {
  Alert,
  Bill,
  ChartSeriesPoint,
  Meter,
  TimeRange,
  User,
  Zone,
} from "../../../shared/types";
import type {
  ZoneConsumptionPeriod,
  ZoneConsumptionTotal,
} from '../../../shared/utils/chartGrouping';
import type {
  EnterpriseDashboardOverview,
  EnterpriseKpiSummary,
  ZoneComparisonItem,
} from "../types";

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function isTamperAlert(alert: Alert): boolean {
  const haystack = `${alert.title} ${alert.message}`.toLowerCase();
  return haystack.includes("tamper");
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
    if (bill.status === "paid") {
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
  range: TimeRange = "month",
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const metersResponse = await http.get<Meter[]>('/meters', { signal });
  const readings = await getMeterReadings(
    metersResponse.data.map((meter) => meter.id),
  const metersResponse = await http.get<Meter[]>('/meters', { signal });
  const readings = await getMeterReadings(
    metersResponse.data.map((meter) => meter.id),
    signal,
  );
  return buildReadingChartPoints(readings, range);
  );
  return buildReadingChartPoints(readings, range);
}

export async function getEnterpriseKpiSummary(
  signal?: AbortSignal,
): Promise<EnterpriseKpiSummary> {
  const [zonesRes, metersRes, usersRes, alertsRes, billsRes, monthTrend] =
    await Promise.all([
      http.get<Zone[]>("/zones", { signal }),
      http.get<Meter[]>("/meters", { signal }),
      http.get<User[]>("/users", { signal }),
      http.get<Alert[]>("/alerts", { signal }),
      http.get<Bill[]>("/bills", { signal }),
      getEnterpriseConsumptionTrend("month", signal),
    ]);

  const zones = zonesRes.data;
  const meters = metersRes.data;
  const users = usersRes.data;
  const alerts = alertsRes.data;
  const bills = billsRes.data;

  let activeZones = 0;
  for (const zone of zones) {
    if (zone.status === "active") activeZones += 1;
  }

  let activeMeters = 0;
  let inactiveMeters = 0;
  let maintenanceMeters = 0;
  for (const meter of meters) {
    if (meter.status === "active") activeMeters += 1;
    else if (meter.status === "deactivated") inactiveMeters += 1;
    else if (meter.status === "maintenance") maintenanceMeters += 1;
  }

  let activeUsers = 0;
  for (const user of users) {
    if (user.status === "active") activeUsers += 1;
  }

  const tamperedMeterIds = new Set<string>();
  let openAlerts = 0;
  let criticalAlerts = 0;
  let pendingAlerts = 0;

  for (const alert of alerts) {
    if (alert.status !== "resolved") {
      openAlerts += 1;
      if (alert.severity === "critical") {
        criticalAlerts += 1;
      }
      if (alert.meterId && isTamperAlert(alert)) {
        tamperedMeterIds.add(alert.meterId);
      }
    }
    if (alert.status === "pending") {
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
  range: TimeRange = "month",
  signal?: AbortSignal,
): Promise<ZoneComparisonItem[]> {
  const [zonesRes, metersRes, usersRes, alertsRes] = await Promise.all([
  const [zonesRes, metersRes, usersRes, alertsRes] = await Promise.all([
    http.get<Zone[]>('/zones', { signal }),
    http.get<Meter[]>('/meters', { signal }),
    http.get<User[]>('/users', { signal }),
    http.get<Alert[]>('/alerts', { signal }),
  ]);
  const readings = await getMeterReadings(metersRes.data.map((meter) => meter.id), signal);
  const meterZone = new Map(metersRes.data.map((meter) => [meter.id, meter.zoneId]));
  const readingsByZone = new Map<string, typeof readings>();
  for (const reading of readings) {
    const zoneId = meterZone.get(reading.meterId);
    if (!zoneId) continue;
    const zoneReadings = readingsByZone.get(zoneId) ?? [];
    zoneReadings.push(reading);
    readingsByZone.set(zoneId, zoneReadings);
  ]);
  const readings = await getMeterReadings(metersRes.data.map((meter) => meter.id), signal);
  const meterZone = new Map(metersRes.data.map((meter) => [meter.id, meter.zoneId]));
  const readingsByZone = new Map<string, typeof readings>();
  for (const reading of readings) {
    const zoneId = meterZone.get(reading.meterId);
    if (!zoneId) continue;
    const zoneReadings = readingsByZone.get(zoneId) ?? [];
    zoneReadings.push(reading);
    readingsByZone.set(zoneId, zoneReadings);
  }

  return zonesRes.data.map((zone) => {
    const zoneMeters = metersRes.data.filter(
      (meter) => meter.zoneId === zone.id,
    );
    const activeMeters = zoneMeters.filter(
      (meter) => meter.status === "active",
    ).length;
    const zoneUsers = usersRes.data.filter((user) => user.zoneId === zone.id);
    const zoneAlerts = alertsRes.data.filter(
      (alert) => alert.zoneId === zone.id && alert.status !== "resolved",
    );
    const tamperedMeterIds = new Set(
      zoneAlerts
        .filter((alert) => alert.meterId && isTamperAlert(alert))
        .map((alert) => alert.meterId as string),
    );
    const consumptionPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], range);
    const monthlyPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], 'month');
    const consumptionPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], range);
    const monthlyPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], 'month');

    return {
      zoneId: zone.id,
      zoneName: zone.name,
      latitude: zone.latitude,
      longitude: zone.longitude,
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
      consumptionKwh: round2(consumptionPoints.reduce((sum, point) => sum + point.value, 0)),
      monthlyConsumptionKwh: round2(monthlyPoints.reduce((sum, point) => sum + point.value, 0)),
      openAlerts: zoneAlerts.length,
      criticalAlerts: zoneAlerts.filter((alert) => alert.severity === 'critical').length,
      criticalAlerts: zoneAlerts.filter((alert) => alert.severity === 'critical').length,
    };
  });
}

export async function getEnterpriseZoneConsumptionHeatmap(
  signal?: AbortSignal,
): Promise<Record<ZoneConsumptionPeriod, ZoneConsumptionTotal[]>> {
  const [zonesResponse, metersResponse] = await Promise.all([
    http.get<Zone[]>('/zones', { signal }),
    http.get<Meter[]>('/meters', { signal }),
  ]);
  const readings = await getMeterReadings(
    metersResponse.data.map((meter) => meter.id),
    signal,
  );

  return {
    month: sumReadingsByZone(
      zonesResponse.data,
      metersResponse.data,
      readings,
      'month',
      REFERENCE_DATE,
    ),
    year: sumReadingsByZone(
      zonesResponse.data,
      metersResponse.data,
      readings,
      'year',
      REFERENCE_DATE,
    ),
  };
}

export async function getEnterpriseDashboardOverview(
  range: TimeRange = "month",
  signal?: AbortSignal,
): Promise<EnterpriseDashboardOverview> {
  const [kpis, consumptionTrend, zoneComparison, criticalAlertsPage] =
    await Promise.all([
      getEnterpriseKpiSummary(signal),
      getEnterpriseConsumptionTrend(range, signal),
      getEnterpriseZoneComparison(range, signal),
      fetchJsonServerPage<Alert>(
        "/alerts",
        {
          page: 1,
          limit: 5,
          sortBy: "createdAt",
          sortOrder: "desc",
          filters: { severity: "critical" },
        },
        signal,
      ),
    ]);

  return {
    kpis,
    consumptionTrend,
    zoneComparison,
    recentCriticalAlerts: criticalAlertsPage.data,
  };
}
