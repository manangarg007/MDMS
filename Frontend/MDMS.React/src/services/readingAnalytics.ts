import {
  getMeterReadings as fetchBackendMeterReadings,
  mapBackendMeterReadingToMeterReading,
} from './api/metersApi';
import type { ChartSeriesPoint, MeterReading, TimeRange } from '../shared/types';
import {
  sumReadingsByDay,
  sumReadingsByHour,
  sumReadingsByMonth,
  sumReadingsByWeek,
} from '../shared/utils/chartGrouping';

function shiftDate(date: string, days: number): string {
  const shifted = new Date(`${date}T00:00:00.000Z`);
  shifted.setUTCDate(shifted.getUTCDate() + days);
  return shifted.toISOString().slice(0, 10);
}

function shiftMonth(date: string, months: number): string {
  const [year, month] = date.slice(0, 7).split('-').map(Number);
  return new Date(Date.UTC(year, month - 1 + months, 1)).toISOString().slice(0, 7);
}

function latestReadingDate(readings: readonly MeterReading[]): string | undefined {
  return readings.reduce<string | undefined>((latest, reading) => {
    const date = reading.timestamp.slice(0, 10);
    return !latest || date > latest ? date : latest;
  }, undefined);
}

function groupForPeriod(
  readings: readonly MeterReading[],
  range: TimeRange,
  referenceDate: string,
): ChartSeriesPoint[] {
  switch (range) {
    case 'day':
      return sumReadingsByHour(readings, referenceDate);
    case 'week':
      return sumReadingsByDay(readings, shiftDate(referenceDate, -6));
    case 'month':
      return sumReadingsByWeek(readings, referenceDate.slice(0, 7));
    case 'year':
      return sumReadingsByMonth(readings, Number(referenceDate.slice(0, 4)));
  }
}

function previousPeriodDate(referenceDate: string, range: TimeRange): string {
  switch (range) {
    case 'day': return shiftDate(referenceDate, -1);
    case 'week': return shiftDate(referenceDate, -7);
    case 'month': return `${shiftMonth(referenceDate, -1)}-${referenceDate.slice(8, 10)}`;
    case 'year': return `${Number(referenceDate.slice(0, 4)) - 1}-${referenceDate.slice(5, 10)}`;
  }
}

/** Builds aligned current and previous period points from meter reading records. */
export function buildReadingChartPoints(
  readings: readonly MeterReading[],
  range: TimeRange,
  referenceDate: string = latestReadingDate(readings) ?? new Date().toISOString().slice(0, 10),
): ChartSeriesPoint[] {
  if (readings.length === 0) return [];

  const current = groupForPeriod(readings, range, referenceDate);
  const previous = groupForPeriod(readings, range, previousPeriodDate(referenceDate, range));
  return current.map((point, index) => ({
    ...point,
    previousValue: previous[index]?.value ?? 0,
  }));
}

/** Fetches chart readings for one or more meters using the .NET Backend API. */
export async function getMeterReadings(
  meterIds: readonly string[],
  signal?: AbortSignal,
): Promise<MeterReading[]> {
  const uniqueMeterIds = [...new Set(meterIds.filter(Boolean))];
  if (uniqueMeterIds.length === 0) return [];

  const pages = await Promise.all(
    uniqueMeterIds.map((meterId) =>
      fetchBackendMeterReadings(meterId, { pageSize: 100 }, signal),
    ),
  );

  return pages.flatMap((page) =>
    page.items.map(mapBackendMeterReadingToMeterReading),
  );
}

export async function getMeterConsumptionChart(
  meterIds: readonly string[],
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const readings = await getMeterReadings(meterIds, signal);
  return buildReadingChartPoints(readings, range);
}
