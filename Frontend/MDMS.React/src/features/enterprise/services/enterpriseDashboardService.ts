import { getEnterpriseDashboard } from '../../../services/api/dashboardApi';
import { getConsumptionReport } from '../../../services/api/reportsApi';
import { mapAlertDto } from '../../../services/api/alertsApi';
import { getAllAlerts, getAllBills, getAllMeters, getAllUsers, getAllZones } from '../../../services/listQuery';
import { getConsumptionPeriod } from '../../../shared/utils/reporting';
import type {
  Alert,
  Bill,
  ChartSeriesPoint,
  TimeRange,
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
  return getConsumptionReport({ ...getConsumptionPeriod(range), range }, signal);
}

export async function getEnterpriseKpiSummary(
  signal?: AbortSignal,
): Promise<EnterpriseKpiSummary> {
  const [zonesRes, metersRes, usersRes, alertsRes, billsRes, monthTrend] =
    await Promise.all([
      getAllZones(undefined, signal),
      getAllMeters(undefined, signal),
      getAllUsers(undefined, signal),
      getAllAlerts(undefined, signal),
      getAllBills(undefined, signal),
      getEnterpriseConsumptionTrend("month", signal),
    ]);

  const zones = zonesRes;
  const meters = metersRes;
  const users = usersRes;
  const alerts = alertsRes;
  const bills = billsRes;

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
  const [zones, meters, users, alerts, dashboard] = await Promise.all([
    getAllZones(undefined, signal),
    getAllMeters(undefined, signal),
    getAllUsers(undefined, signal),
    getAllAlerts(undefined, signal),
    getEnterpriseDashboard(range, signal),
  ]);
  const consumptionByZone = new Map(dashboard.zoneConsumption.map((zone) => [zone.zoneId, zone]));

  const period = getConsumptionPeriod(range);
  return Promise.all(zones.map(async (zone) => {
    const zoneMeters = meters.filter(
      (meter) => meter.zoneId === zone.id,
    );
    const activeMeters = zoneMeters.filter(
      (meter) => meter.status === "active",
    ).length;
    const zoneUsers = users.filter((user) => user.zoneId === zone.id);
    const zoneAlerts = alerts.filter(
      (alert) => alert.zoneId === zone.id && alert.status !== "resolved",
    );
    const tamperedMeterIds = new Set(
      zoneAlerts
        .filter((alert) => alert.meterId && isTamperAlert(alert))
        .map((alert) => alert.meterId as string),
    );
    const zoneConsumption = consumptionByZone.get(zone.id);
    const monthlyConsumptionKwh = zoneConsumption?.totalConsumptionKwh ?? 0;
    const consumptionPoints = await getConsumptionReport({ ...period, range, zoneId: zone.id }, signal);
    const consumptionKwh = consumptionPoints.reduce((sum, point) => sum + point.value, 0);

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
      consumptionKwh: round2(consumptionKwh),
      monthlyConsumptionKwh: round2(monthlyConsumptionKwh),
      openAlerts: zoneAlerts.length,
      criticalAlerts: zoneAlerts.filter((alert) => alert.severity === 'critical').length,
    };
  }));
}

export async function getEnterpriseZoneConsumptionHeatmap(
  signal?: AbortSignal,
): Promise<Record<ZoneConsumptionPeriod, ZoneConsumptionTotal[]>> {
  const zones = await getAllZones(undefined, signal);
  const monthPeriod = getConsumptionPeriod('month');
  const yearPeriod = getConsumptionPeriod('year');
  const zoneConsumption = await Promise.all(zones.map(async (zone) => {
    const [monthPoints, yearPoints] = await Promise.all([
      getConsumptionReport({ ...monthPeriod, range: 'month', zoneId: zone.id }, signal),
      getConsumptionReport({ ...yearPeriod, range: 'year', zoneId: zone.id }, signal),
    ]);
    return {
      zoneId: zone.id,
      zoneName: zone.name,
      totalConsumptionKwh: monthPoints.reduce((sum, point) => sum + point.value, 0),
      yearConsumptionKwh: yearPoints.reduce((sum, point) => sum + point.value, 0),
    };
  }));
  return {
    month: zoneConsumption.map(({ zoneId, zoneName, totalConsumptionKwh }) => ({
      zoneId, zoneName, consumptionKwh: totalConsumptionKwh,
    })),
    year: zoneConsumption.map(({ zoneId, zoneName, yearConsumptionKwh }) => ({
      zoneId, zoneName, consumptionKwh: yearConsumptionKwh,
    })),
  };
}

export async function getEnterpriseDashboardOverview(
  range: TimeRange = "month",
  signal?: AbortSignal,
): Promise<EnterpriseDashboardOverview> {
  const [kpis, dashboard, zoneComparison, consumptionTrend] = await Promise.all([
    getEnterpriseKpiSummary(signal),
    getEnterpriseDashboard(range, signal),
    getEnterpriseZoneComparison(range, signal),
    getEnterpriseConsumptionTrend(range, signal),
  ]);

  return {
    kpis,
    consumptionTrend,
    zoneComparison,
    recentCriticalAlerts: dashboard.recentCriticalAlerts.slice(0, 5).map(mapAlertDto),
  };
}
