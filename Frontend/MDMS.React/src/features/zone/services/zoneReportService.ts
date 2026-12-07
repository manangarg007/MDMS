import { getAllBills, getAllMeters } from '../../../services/listQuery';
import { getMeterReadings } from '../../../services/readingAnalytics';
import { getConsumptionReport } from '../../../services/api/reportsApi';
import { getConsumptionPeriod, sumConsumptionSeries } from '../../../shared/utils/reporting';
import { getDisplayLocale } from '../../../shared/utils/localeFormatting';
import type { ChartSeriesPoint, Meter, MeterReading } from '../../../shared/types';
import type {
  ZoneBillingPoint,
  ZoneBillingSummary,
  ZoneReportData,
  ZoneReportQuery,
  ZoneReportSummaryRow,
} from '../types';

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function summarizeMeterReadings(meter: Meter, readings: MeterReading[]): ZoneReportSummaryRow {
  const dailyReadings = readings.filter(
    (r) => r.notes !== 'Peak hour interval' && !r.timestamp.endsWith(':00:00.000Z'),
  );
  const source = dailyReadings.length > 0 ? dailyReadings : readings;

  let totalConsumptionKwh = 0;
  for (const item of source) {
    totalConsumptionKwh += item.consumption;
  }

  const totalReadings = source.length;
  const averageConsumptionKwh =
    totalReadings > 0 ? round2(totalConsumptionKwh / totalReadings) : 0;

  return {
    id: meter.id,
    meterId: meter.id,
    meterNumber: meter.meterNumber,
    ownerName: meter.ownerName ?? meter.ownerId,
    tariffCategory: meter.tariffCategory,
    status: meter.status,
    totalReadings,
    totalConsumptionKwh: round2(totalConsumptionKwh),
    averageConsumptionKwh,
    lastReading: meter.lastReading,
    lastReadingAt: meter.lastReadingAt,
  };
}

function getSelectedMeterIds(query: ZoneReportQuery): Set<string> | undefined {
  if (query.meterIds !== undefined) {
    return new Set(query.meterIds);
  }
  if (query.meterId && query.meterId !== 'all') {
    return new Set([query.meterId]);
  }
  return undefined;
}

export function getZoneMeterOptions(zoneId: string, signal?: AbortSignal): Promise<Meter[]> {
  return getAllMeters({ zoneId, sortBy: 'meterNumber' }, signal);
}

export async function getZoneUsageTrend(
  query: ZoneReportQuery,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const selectedMeterIds = getSelectedMeterIds(query);
  const range = query.range ?? 'month';
  const period = query.from && query.to
    ? { fromDate: query.from, toDate: query.to }
    : getConsumptionPeriod(range);
  const baseQuery = { ...period, range, zoneId: query.zoneId };

  if (selectedMeterIds?.size === 0) return [];
  if (selectedMeterIds) {
    const reports = await Promise.all([...selectedMeterIds].map((meterId) =>
      getConsumptionReport({ ...baseQuery, meterId }, signal),
    ));
    return sumConsumptionSeries(reports);
  }
  return getConsumptionReport(baseQuery, signal);
}

export async function getZoneReportSummary(
  query: ZoneReportQuery,
  signal?: AbortSignal,
): Promise<ZoneReportData> {
  const meters = await getZoneMeterOptions(query.zoneId, signal);
  const selectedMeterIds = getSelectedMeterIds(query);
  const targetMeters = selectedMeterIds
    ? meters.filter((meter) => selectedMeterIds.has(meter.id))
    : meters;
  const period = query.from && query.to
    ? { fromDate: query.from, toDate: query.to }
    : getConsumptionPeriod(query.range ?? 'month');
  const [filteredReadings, trend] = await Promise.all([
    getMeterReadings(targetMeters.map((meter) => meter.id), signal, {
      fromUtc: `${period.fromDate}T00:00:00.000Z`,
      toUtc: `${period.toDate}T23:59:59.999Z`,
    }),
    getZoneUsageTrend(query, signal),
  ]);
  const readingsByMeter = new Map<string, MeterReading[]>();
  for (const reading of filteredReadings) {
    const meterReadings = readingsByMeter.get(reading.meterId) ?? [];
    meterReadings.push(reading);
    readingsByMeter.set(reading.meterId, meterReadings);
  }

  const summaryRows = targetMeters.map((meter) => {
    return summarizeMeterReadings(meter, readingsByMeter.get(meter.id) ?? []);
  });

  const totalConsumptionKwh = trend.reduce((sum, point) => sum + point.value, 0);

  const meterCount = summaryRows.length;
  const averageConsumptionKwh =
    meterCount > 0 ? round2(totalConsumptionKwh / meterCount) : 0;

  return {
    trend,
    summaryRows,
    totalConsumptionKwh: round2(totalConsumptionKwh),
    averageConsumptionKwh,
    meterCount,
  };
}

export async function getZoneBillingSummary(
  query: ZoneReportQuery,
  signal?: AbortSignal,
): Promise<ZoneBillingSummary> {
  const selectedMeterIds = getSelectedMeterIds(query);
  const bills = await getAllBills({ zoneId: query.zoneId }, signal);
  const fromMonth = query.from?.slice(0, 7);
  const toMonth = query.to?.slice(0, 7);
  const monthly = new Map<string, ZoneBillingPoint>();
  let billCount = 0;
  let billedAmount = 0;
  let paidAmount = 0;
  let outstandingAmount = 0;

  for (const bill of bills) {
    if (selectedMeterIds && !selectedMeterIds.has(bill.meterId)) continue;
    if (fromMonth && bill.month < fromMonth) continue;
    if (toMonth && bill.month > toMonth) continue;

    const point = monthly.get(bill.month) ?? {
      label: new Date(`${bill.month}-01T00:00:00.000Z`).toLocaleDateString(getDisplayLocale(), {
        month: 'short',
        year: '2-digit',
        timeZone: 'UTC',
      }),
      billedAmount: 0,
      paidAmount: 0,
      outstandingAmount: 0,
    };
    point.billedAmount += bill.amount;
    if (bill.status === 'paid') point.paidAmount += bill.amount;
    else point.outstandingAmount += bill.amount;
    monthly.set(bill.month, point);

    billCount += 1;
    billedAmount += bill.amount;
    if (bill.status === 'paid') paidAmount += bill.amount;
    else outstandingAmount += bill.amount;
  }

  const points = Array.from(monthly.entries())
    .sort(([left], [right]) => left.localeCompare(right))
    .map(([, point]) => ({
      ...point,
      billedAmount: round2(point.billedAmount),
      paidAmount: round2(point.paidAmount),
      outstandingAmount: round2(point.outstandingAmount),
    }));

  return {
    points,
    billCount,
    billedAmount: round2(billedAmount),
    paidAmount: round2(paidAmount),
    outstandingAmount: round2(outstandingAmount),
  };
}
