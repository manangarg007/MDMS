import { backendHttp } from '../../../services/http';
import { getAlerts as fetchBackendAlerts, mapBackendAlertToAlert } from '../../../services/api/alertsApi';
import type { PagedResultDto } from '../../../services/api/contracts';
import { getMeters as fetchBackendMeters, mapBackendMeterToMeter } from '../../../services/api/metersApi';
import { getZones as fetchBackendZones } from '../../../services/api/zonesApi';
import { buildReadingChartPoints, getMeterReadings } from '../../../services/readingAnalytics';
import type { Alert, Bill, ChartSeriesPoint, Meter, Zone, ZoneStatus } from '../../../shared/types';
import type {
  EnterpriseBillingMonthPoint,
  EnterpriseReportOverview,
  EnterpriseReportQuery,
  EnterpriseZoneReportRow,
} from '../types';
import { getEnterpriseConsumptionTrend } from './enterpriseDashboardService';

interface BackendReportBillDto {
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

async function fetchBackendReportZones(signal?: AbortSignal): Promise<Zone[]> {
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

async function fetchBackendReportMeters(zoneId?: string, signal?: AbortSignal): Promise<Meter[]> {
  const page = await fetchBackendMeters({ zoneId, page: 1, pageSize: 100 }, signal);
  return page.items.map(mapBackendMeterToMeter);
}

async function fetchBackendReportBills(signal?: AbortSignal): Promise<Bill[]> {
  const res = await backendHttp.get<PagedResultDto<BackendReportBillDto>>('/api/bills', {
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

async function fetchBackendReportAlerts(zoneId?: string, signal?: AbortSignal): Promise<Alert[]> {
  const page = await fetchBackendAlerts({ zoneId, page: 1, pageSize: 100 }, signal);
  return page.items.map(mapBackendAlertToAlert);
}

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

export async function getEnterpriseConsumptionReportTrend(
  query: EnterpriseReportQuery = {},
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const range = query.range ?? 'month';
  const selectedZoneId = query.zoneId && query.zoneId !== 'all' ? query.zoneId : undefined;

  if (selectedZoneId) {
    const meters = await fetchBackendReportMeters(selectedZoneId, signal);
    const readings = await getMeterReadings(
      meters.map((meter) => meter.id),
      signal,
    );
    return buildReadingChartPoints(readings, range);
  }

  return getEnterpriseConsumptionTrend(range, signal);
}

function buildBillingMonthPoints(
  bills: Bill[],
  targetMeterIds?: Set<string>,
  monthFilter?: string,
): EnterpriseBillingMonthPoint[] {
  const byMonth = new Map<string, EnterpriseBillingMonthPoint>();

  for (const bill of bills) {
    if (targetMeterIds && !targetMeterIds.has(bill.meterId)) continue;
    if (monthFilter && bill.month !== monthFilter) continue;

    const existing = byMonth.get(bill.month) ?? {
      month: bill.month,
      billedAmount: 0,
      paidAmount: 0,
      overdueAmount: 0,
      pendingAmount: 0,
      billCount: 0,
    };

    existing.billedAmount += bill.amount;
    existing.billCount += 1;

    if (bill.status === 'paid') {
      existing.paidAmount += bill.amount;
    } else if (bill.status === 'overdue') {
      existing.overdueAmount += bill.amount;
    } else {
      existing.pendingAmount += bill.amount;
    }

    byMonth.set(bill.month, existing);
  }

  return Array.from(byMonth.values())
    .sort((left, right) => left.month.localeCompare(right.month))
    .map((point) => ({
      ...point,
      billedAmount: round2(point.billedAmount),
      paidAmount: round2(point.paidAmount),
      overdueAmount: round2(point.overdueAmount),
      pendingAmount: round2(point.pendingAmount),
    }));
}

export async function getEnterpriseZoneComparisonReport(
  query: EnterpriseReportQuery = {},
  signal?: AbortSignal,
): Promise<EnterpriseZoneReportRow[]> {
  const range = query.range ?? 'month';
  const selectedZoneId = query.zoneId && query.zoneId !== 'all' ? query.zoneId : undefined;

  const [zonesList, metersList, billsList, alertsList] = await Promise.all([
    fetchBackendReportZones(signal),
    fetchBackendReportMeters(selectedZoneId, signal),
    fetchBackendReportBills(signal),
    fetchBackendReportAlerts(selectedZoneId, signal),
  ]);
  const readings = await getMeterReadings(metersList.map((meter) => meter.id), signal);
  const meterZone = new Map(metersList.map((meter) => [meter.id, meter.zoneId]));
  const readingsByZone = new Map<string, typeof readings>();
  for (const reading of readings) {
    const zoneId = meterZone.get(reading.meterId);
    if (!zoneId) continue;
    const zoneReadings = readingsByZone.get(zoneId) ?? [];
    zoneReadings.push(reading);
    readingsByZone.set(zoneId, zoneReadings);
  }

  const meterToZone = new Map<string, string>();
  for (const meter of metersList) {
    meterToZone.set(meter.id, meter.zoneId);
  }

  const billingByZone = new Map<
    string,
    { billed: number; paid: number; outstanding: number }
  >();
  for (const bill of billsList) {
    if (query.month && bill.month !== query.month) continue;
    const zoneId = meterToZone.get(bill.meterId);
    if (!zoneId) continue;

    const current = billingByZone.get(zoneId) ?? { billed: 0, paid: 0, outstanding: 0 };
    current.billed += bill.amount;
    if (bill.status === 'paid') {
      current.paid += bill.amount;
    } else {
      current.outstanding += bill.amount;
    }
    billingByZone.set(zoneId, current);
  }

  const zones = selectedZoneId
    ? zonesList.filter((zone) => zone.id === selectedZoneId)
    : zonesList;

  return zones.map((zone) => {
    const zoneMeters = metersList.filter((meter) => meter.zoneId === zone.id);
    const activeMeters = zoneMeters.filter((meter) => meter.status === 'active').length;
    const openAlerts = alertsList.filter(
      (alert) => alert.zoneId === zone.id && alert.status !== 'resolved',
    ).length;
    const billing = billingByZone.get(zone.id) ?? { billed: 0, paid: 0, outstanding: 0 };
    const consumptionPoints = buildReadingChartPoints(readingsByZone.get(zone.id) ?? [], range);

    return {
      zoneId: zone.id,
      zoneName: zone.name,
      status: zone.status,
      totalMeters: zoneMeters.length,
      activeMeters,
      totalConsumptionKwh: round2(consumptionPoints.reduce((sum, point) => sum + point.value, 0)),
      billedAmount: round2(billing.billed),
      paidAmount: round2(billing.paid),
      outstandingAmount: round2(billing.outstanding),
      openAlerts,
    };
  });
}

export async function getEnterpriseBillingReport(
  query: EnterpriseReportQuery = {},
  signal?: AbortSignal,
): Promise<EnterpriseBillingMonthPoint[]> {
  const selectedZoneId = query.zoneId && query.zoneId !== 'all' ? query.zoneId : undefined;

  const [billsList, metersList] = await Promise.all([
    fetchBackendReportBills(signal),
    selectedZoneId
      ? fetchBackendReportMeters(selectedZoneId, signal)
      : Promise.resolve(null),
  ]);

  const targetMeterIds = metersList
    ? new Set(metersList.map((meter) => meter.id))
    : undefined;

  return buildBillingMonthPoints(billsList, targetMeterIds, query.month);
}

export async function getEnterpriseReportOverview(
  query: EnterpriseReportQuery = {},
  signal?: AbortSignal,
): Promise<EnterpriseReportOverview> {
  const [trend, zoneRows, billingByMonth] = await Promise.all([
    getEnterpriseConsumptionReportTrend(query, signal),
    getEnterpriseZoneComparisonReport(query, signal),
    getEnterpriseBillingReport(query, signal),
  ]);

  let totalConsumptionKwh = 0;
  let totalBilledAmount = 0;
  let totalPaidAmount = 0;
  let totalOutstandingAmount = 0;

  for (const row of zoneRows) {
    totalConsumptionKwh += row.totalConsumptionKwh;
    totalBilledAmount += row.billedAmount;
    totalPaidAmount += row.paidAmount;
    totalOutstandingAmount += row.outstandingAmount;
  }

  return {
    trend,
    zoneRows,
    billingByMonth,
    totalConsumptionKwh: round2(totalConsumptionKwh),
    totalBilledAmount: round2(totalBilledAmount),
    totalPaidAmount: round2(totalPaidAmount),
    totalOutstandingAmount: round2(totalOutstandingAmount),
  };
}
