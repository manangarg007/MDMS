import http from "../../../services/http";
import {
  buildReadingChartPoints,
  getMeterReadings,
} from "../../../services/readingAnalytics";
import {
  buildReadingChartPoints,
  getMeterReadings,
} from "../../../services/readingAnalytics";
import type {
  Bill,
  ChartSeriesPoint,
  Meter,
  MeterReading,
} from "../../../shared/types";
import type {
  ZoneBillingPoint,
  ZoneBillingSummary,
  ZoneReportData,
  ZoneReportQuery,
  ZoneReportSummaryRow,
} from "../types";

function round2(value: number): number {
  return Math.round(value * 100) / 100;
}

function toDayStartIso(date?: string): string | undefined {
  const trimmed = date?.trim();
  if (!trimmed) return undefined;
  return trimmed.includes("T") ? trimmed : `${trimmed}T00:00:00.000Z`;
}

function toDayEndIso(date?: string): string | undefined {
  const trimmed = date?.trim();
  if (!trimmed) return undefined;
  return trimmed.includes("T") ? trimmed : `${trimmed}T23:59:59.999Z`;
}

function filterReadingsByDateRange(
  readings: MeterReading[],
  from?: string,
  to?: string,
): MeterReading[] {
  const fromIso = toDayStartIso(from);
  const toIso = toDayEndIso(to);

  return readings.filter((reading) => {
    // Exclude hourly breakdown rows when a daily closing row exists on the same day,
    // or keep all readings if only daily rows exist for the meter.
    if (fromIso && reading.timestamp < fromIso) return false;
    if (toIso && reading.timestamp > toIso) return false;
    return true;
  });
}

function summarizeMeterReadings(
  meter: Meter,
  readings: MeterReading[],
): ZoneReportSummaryRow {
  const dailyReadings = readings.filter(
    (r) =>
      r.notes !== "Peak hour interval" && !r.timestamp.endsWith(":00:00.000Z"),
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
  if (query.meterIds && query.meterIds.length > 0) {
    return new Set(query.meterIds);
  }
  if (query.meterId && query.meterId !== "all") {
    return new Set([query.meterId]);
  }
  return undefined;
}

export async function getZoneMeterOptions(
  zoneId: string,
  signal?: AbortSignal,
): Promise<Meter[]> {
  const response = await http.get<Meter[]>("/meters", {
    params: { zoneId, _sort: "meterNumber" },
    signal,
  });
  return response.data;
}

export async function getZoneUsageTrend(
  query: ZoneReportQuery,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const selectedMeterIds = getSelectedMeterIds(query);
  const availableMeters = await getZoneMeterOptions(query.zoneId, signal);
  const meters = selectedMeterIds
    ? availableMeters.filter((meter) => selectedMeterIds.has(meter.id))
    : availableMeters;
  const readings = await getMeterReadings(
    meters.map((meter) => meter.id),
    signal,
  );
  const filtered = filterReadingsByDateRange(readings, query.from, query.to);
  return buildReadingChartPoints(filtered, query.range ?? "month");
  const selectedMeterId =
    query.meterId && query.meterId !== "all" ? query.meterId : undefined;
  const meters = selectedMeterId
    ? [{ id: selectedMeterId }]
    : await getZoneMeterOptions(query.zoneId, signal);
  const readings = await getMeterReadings(
    meters.map((meter) => meter.id),
    signal,
  );
  const filtered = filterReadingsByDateRange(readings, query.from, query.to);
  return buildReadingChartPoints(filtered, query.range ?? "month");
}

export async function getZoneReportSummary(
  query: ZoneReportQuery,
  signal?: AbortSignal,
): Promise<ZoneReportData> {
  const selectedMeterIds = getSelectedMeterIds(query);

  const [meters, trend] = await Promise.all([
    getZoneMeterOptions(query.zoneId, signal),
    getZoneUsageTrend(query, signal),
  ]);

  const targetMeters = selectedMeterIds
    ? meters.filter((meter) => selectedMeterIds.has(meter.id))
    : meters;

  const readingsResponses = await Promise.all(
    targetMeters.map((meter) =>
      http.get<MeterReading[]>("/readings", {
        params: { meterId: meter.id, _sort: "timestamp" },
        signal,
      }),
    ),
  );

  const summaryRows = targetMeters.map((meter, index) => {
    const filtered = filterReadingsByDateRange(
      readingsResponses[index]?.data ?? [],
      query.from,
      query.to,
    );
    return summarizeMeterReadings(meter, filtered);
  });

  let totalConsumptionKwh = 0;
  for (const row of summaryRows) {
    totalConsumptionKwh += row.totalConsumptionKwh;
  }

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
  const meters = await getZoneMeterOptions(query.zoneId, signal);
  const selectedMeterIds = getSelectedMeterIds(query);
  const targetMeters = selectedMeterIds
    ? meters.filter((meter) => selectedMeterIds.has(meter.id))
    : meters;
  const billsByMeter = await Promise.all(
    targetMeters.map((meter) =>
      http.get<Bill[]>("/bills", {
        params: { meterId: meter.id },
        signal,
      }),
    ),
  );
  const fromMonth = query.from?.slice(0, 7);
  const toMonth = query.to?.slice(0, 7);
  const monthly = new Map<string, ZoneBillingPoint>();
  let billCount = 0;
  let billedAmount = 0;
  let paidAmount = 0;
  let outstandingAmount = 0;

  for (const response of billsByMeter) {
    for (const bill of response.data) {
      if (fromMonth && bill.month < fromMonth) continue;
      if (toMonth && bill.month > toMonth) continue;

      const point = monthly.get(bill.month) ?? {
        label: new Date(`${bill.month}-01T00:00:00.000Z`).toLocaleDateString(
          "en-IN",
          {
            month: "short",
            year: "2-digit",
            timeZone: "UTC",
          },
        ),
        billedAmount: 0,
        paidAmount: 0,
        outstandingAmount: 0,
      };
      point.billedAmount += bill.amount;
      if (bill.status === "paid") point.paidAmount += bill.amount;
      else point.outstandingAmount += bill.amount;
      monthly.set(bill.month, point);

      billCount += 1;
      billedAmount += bill.amount;
      if (bill.status === "paid") paidAmount += bill.amount;
      else outstandingAmount += bill.amount;
    }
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
