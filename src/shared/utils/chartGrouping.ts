import type { ChartSeriesPoint, MeterReading } from "../types";

const DAILY_CLOSING_TIME = "23:59";

function isDailyClosingReading(reading: MeterReading): boolean {
  return reading.timestamp.slice(11, 16) === DAILY_CLOSING_TIME;
}

function getDailyConsumption(
  readings: readonly MeterReading[],
): Map<string, number> {
  const hourlyTotals = new Map<string, number>();
  const dailyTotals = new Map<string, number>();

  for (const reading of readings) {
    const date = reading.timestamp.slice(0, 10);
    const totals = isDailyClosingReading(reading) ? dailyTotals : hourlyTotals;
    totals.set(date, (totals.get(date) ?? 0) + reading.consumption);
  }

  for (const [date, dailyTotal] of dailyTotals) {
    if (!hourlyTotals.has(date)) hourlyTotals.set(date, dailyTotal);
  }

  return hourlyTotals;
}

function addUtcDays(date: string, days: number): string {
  const result = new Date(`${date}T00:00:00.000Z`);
  result.setUTCDate(result.getUTCDate() + days);
  return result.toISOString().slice(0, 10);
}

function getDayLabel(date: string): string {
  return new Date(`${date}T00:00:00.000Z`).toLocaleDateString("en-US", {
    day: "numeric",
    month: "short",
    timeZone: "UTC",
  });
}

/** Returns 24 hourly consumption buckets for one UTC calendar day. */
export function sumReadingsByHour(
  readings: readonly MeterReading[],
  date: string,
): ChartSeriesPoint[] {
  const hourlyTotals = new Map<number, number>();

  for (const reading of readings) {
    if (
      !reading.timestamp.startsWith(`${date}T`) ||
      isDailyClosingReading(reading)
    )
      continue;

    const hour = Number(reading.timestamp.slice(11, 13));
    if (Number.isInteger(hour) && hour >= 0 && hour < 24) {
      hourlyTotals.set(
        hour,
        (hourlyTotals.get(hour) ?? 0) + reading.consumption,
      );
    }
  }

  return Array.from({ length: 24 }, (_, hour) => ({
    label: `${String(hour).padStart(2, "0")}:00`,
    value: hourlyTotals.get(hour) ?? 0,
  }));
}

/** Returns daily totals for seven consecutive UTC dates starting at weekStart. */
export function sumReadingsByDay(
  readings: readonly MeterReading[],
  weekStart: string,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);

  return Array.from({ length: 7 }, (_, offset) => {
    const date = addUtcDays(weekStart, offset);
    return { label: getDayLabel(date), value: dailyTotals.get(date) ?? 0 };
  });
}

/** Returns five buckets for the weeks of a UTC month (days 1–7 through 29–31). */
export function sumReadingsByWeek(
  readings: readonly MeterReading[],
  yearMonth: string,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);
  const [year, month] = yearMonth.split("-").map(Number);
  const monthStart = new Date(Date.UTC(year, month - 1, 1));
  const daysInMonth = new Date(Date.UTC(year, month, 0)).getUTCDate();
  const weekTotals = Array.from({ length: 5 }, () => 0);

  for (let day = 1; day <= daysInMonth; day++) {
    const date = `${yearMonth}-${String(day).padStart(2, "0")}`;
    const weekIndex = Math.ceil(day / 7) - 1;
    weekTotals[weekIndex] += dailyTotals.get(date) ?? 0;
  }

  const monthLabel = monthStart.toLocaleDateString("en-US", {
    month: "short",
    timeZone: "UTC",
  });
  return weekTotals.map((value, index) => ({
    label: `${monthLabel} W${index + 1}`,
    value,
  }));
}

/** Returns January–December consumption totals for one UTC calendar year. */
export function sumReadingsByMonth(
  readings: readonly MeterReading[],
  year: number,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);
  const monthTotals = Array.from({ length: 12 }, () => 0);

  for (const [date, consumption] of dailyTotals) {
    if (!date.startsWith(`${year}-`)) continue;
    const month = Number(date.slice(5, 7));
    if (Number.isInteger(month) && month >= 1 && month <= 12) {
      monthTotals[month - 1] += consumption;
    }
  }

  return monthTotals.map((value, index) => ({
    label: new Date(Date.UTC(year, index, 1)).toLocaleDateString("en-US", {
      month: "short",
      timeZone: "UTC",
    }),
    value,
  }));
}

import type { ChartSeriesPoint, Meter, MeterReading, Zone } from "../types";

const DAILY_CLOSING_TIME = "23:59";

export type ZoneConsumptionPeriod = "month" | "year";

export interface ZoneConsumptionTotal {
  zoneId: string;
  zoneName: string;
  consumptionKwh: number;
}

function isDailyClosingReading(reading: MeterReading): boolean {
  return reading.timestamp.slice(11, 16) === DAILY_CLOSING_TIME;
}

function getDailyConsumption(
  readings: readonly MeterReading[],
): Map<string, number> {
  const hourlyTotals = new Map<string, number>();
  const dailyTotals = new Map<string, number>();

  for (const reading of readings) {
    const date = reading.timestamp.slice(0, 10);
    const totals = isDailyClosingReading(reading) ? dailyTotals : hourlyTotals;
    totals.set(date, (totals.get(date) ?? 0) + reading.consumption);
  }

  for (const [date, dailyTotal] of dailyTotals) {
    if (!hourlyTotals.has(date)) hourlyTotals.set(date, dailyTotal);
  }

  return hourlyTotals;
}

/** Aggregates a zone's meter readings for the reference month or year.
 * Hourly readings are summed when present; the daily closing summary is used
 * only for dates without hourly entries, preventing duplicate consumption.
 */
export function sumReadingsByZone(
  zones: readonly Zone[],
  meters: readonly Meter[],
  readings: readonly MeterReading[],
  period: ZoneConsumptionPeriod,
  referenceDate: string,
): ZoneConsumptionTotal[] {
  const zoneIds = new Set(zones.map((zone) => zone.id));
  const meterById = new Map(meters.map((meter) => [meter.id, meter]));
  const readingsByMeter = new Map<string, MeterReading[]>();

  for (const reading of readings) {
    const meter = meterById.get(reading.meterId);
    if (!meter || !zoneIds.has(meter.zoneId)) continue;

    const date = reading.timestamp.slice(0, 10);
    if (!date || date > referenceDate) continue;
    const isInPeriod =
      period === "month"
        ? date.startsWith(referenceDate.slice(0, 7))
        : date.startsWith(referenceDate.slice(0, 4));
    if (!isInPeriod) continue;

    const meterReadings = readingsByMeter.get(meter.id) ?? [];
    meterReadings.push(reading);
    readingsByMeter.set(meter.id, meterReadings);
  }

  if (readingsByMeter.size === 0) return [];

  const consumptionByZone = new Map<string, number>(
    zones.map((zone) => [zone.id, 0]),
  );
  for (const [meterId, meterReadings] of readingsByMeter) {
    const meter = meterById.get(meterId);
    if (!meter) continue;

    let meterConsumption = 0;
    for (const consumption of getDailyConsumption(meterReadings).values()) {
      meterConsumption += consumption;
    }
    consumptionByZone.set(
      meter.zoneId,
      (consumptionByZone.get(meter.zoneId) ?? 0) + meterConsumption,
    );
  }

  return zones.map((zone) => ({
    zoneId: zone.id,
    zoneName: zone.name,
    consumptionKwh:
      Math.round((consumptionByZone.get(zone.id) ?? 0) * 100) / 100,
  }));
}

function addUtcDays(date: string, days: number): string {
  const result = new Date(`${date}T00:00:00.000Z`);
  result.setUTCDate(result.getUTCDate() + days);
  return result.toISOString().slice(0, 10);
}

function getDayLabel(date: string): string {
  return new Date(`${date}T00:00:00.000Z`).toLocaleDateString("en-US", {
    day: "numeric",
    month: "short",
    timeZone: "UTC",
  });
}

/** Returns 24 hourly consumption buckets for one UTC calendar day. */
export function sumReadingsByHour(
  readings: readonly MeterReading[],
  date: string,
): ChartSeriesPoint[] {
  const hourlyTotals = new Map<number, number>();

  for (const reading of readings) {
    if (
      !reading.timestamp.startsWith(`${date}T`) ||
      isDailyClosingReading(reading)
    )
      continue;

    const hour = Number(reading.timestamp.slice(11, 13));
    if (Number.isInteger(hour) && hour >= 0 && hour < 24) {
      hourlyTotals.set(
        hour,
        (hourlyTotals.get(hour) ?? 0) + reading.consumption,
      );
    }
  }

  return Array.from({ length: 24 }, (_, hour) => ({
    label: `${String(hour).padStart(2, "0")}:00`,
    value: hourlyTotals.get(hour) ?? 0,
  }));
}

/** Returns daily totals for seven consecutive UTC dates starting at weekStart. */
export function sumReadingsByDay(
  readings: readonly MeterReading[],
  weekStart: string,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);

  return Array.from({ length: 7 }, (_, offset) => {
    const date = addUtcDays(weekStart, offset);
    return { label: getDayLabel(date), value: dailyTotals.get(date) ?? 0 };
  });
}

/** Returns five buckets for the weeks of a UTC month (days 1–7 through 29–31). */
export function sumReadingsByWeek(
  readings: readonly MeterReading[],
  yearMonth: string,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);
  const [year, month] = yearMonth.split("-").map(Number);
  const monthStart = new Date(Date.UTC(year, month - 1, 1));
  const daysInMonth = new Date(Date.UTC(year, month, 0)).getUTCDate();
  const weekTotals = Array.from({ length: 5 }, () => 0);

  for (let day = 1; day <= daysInMonth; day++) {
    const date = `${yearMonth}-${String(day).padStart(2, "0")}`;
    const weekIndex = Math.ceil(day / 7) - 1;
    weekTotals[weekIndex] += dailyTotals.get(date) ?? 0;
  }

  const monthLabel = monthStart.toLocaleDateString("en-US", {
    month: "short",
    timeZone: "UTC",
  });
  return weekTotals.map((value, index) => ({
    label: `${monthLabel} W${index + 1}`,
    value,
  }));
}

/** Returns January–December consumption totals for one UTC calendar year. */
export function sumReadingsByMonth(
  readings: readonly MeterReading[],
  year: number,
): ChartSeriesPoint[] {
  const dailyTotals = getDailyConsumption(readings);
  const monthTotals = Array.from({ length: 12 }, () => 0);

  for (const [date, consumption] of dailyTotals) {
    if (!date.startsWith(`${year}-`)) continue;
    const month = Number(date.slice(5, 7));
    if (Number.isInteger(month) && month >= 1 && month <= 12) {
      monthTotals[month - 1] += consumption;
    }
  }

  return monthTotals.map((value, index) => ({
    label: new Date(Date.UTC(year, index, 1)).toLocaleDateString("en-US", {
      month: "short",
      timeZone: "UTC",
    }),
    value,
  }));
}
