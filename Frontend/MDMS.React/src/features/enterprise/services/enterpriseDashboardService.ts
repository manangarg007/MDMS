import { getEnterpriseDashboard } from '../../../services/api/dashboardApi';
import { getConsumptionReport } from '../../../services/api/reportsApi';
import { getAllAlerts, getAllMeters, getAllUsers, getAllZones } from '../../../services/listQuery';
import { getConsumptionPeriod } from '../../../shared/utils/reporting';
import type { Alert, TimeRange } from '../../../shared/types';
import type { ZoneComparisonItem } from '../types';

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function isTamperAlert(alert: Alert): boolean {
  const haystack = `${alert.title} ${alert.message}`.toLowerCase();
  return haystack.includes("tamper");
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
