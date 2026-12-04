import { getMeterReadings as getReadingsPage } from './api/metersApi';
import type { MeterReadingQueryParams } from './api/contracts';
import { collectPages, mapMeterReadingDto } from './listQuery';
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

/** Gets the API readings for each meter, including every page in the requested period. */
export async function getMeterReadings(
  meterIds: readonly string[],
  signal?: AbortSignal,
  range?: Pick<MeterReadingQueryParams, 'fromUtc' | 'toUtc'>,
): Promise<MeterReading[]> {
  const ids = [...new Set(meterIds)];
  const readings: MeterReading[] = [];
  const parallelMeters = 6;
  for (let index = 0; index < ids.length; index += parallelMeters) {
    const batch = await Promise.all(ids.slice(index, index + parallelMeters).map((id) =>
      collectPages((page, pageSize) => getReadingsPage(id, { ...range, page, pageSize }, signal)),
    ));
    readings.push(...batch.flatMap((items) => items.map(mapMeterReadingDto)));
  }
  return readings;
}

export async function getMeterConsumptionChart(
  meterIds: readonly string[],
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const readings = await getMeterReadings(meterIds, signal);
  return buildReadingChartPoints(readings, range);
}

export function getPeriodStart(date: string, range: TimeRange): string {
  switch (range) {
    case 'day': return date;
    case 'week': return shiftDate(date, -6);
    case 'month': return `${date.slice(0, 7)}-01`;
    case 'year': return `${date.slice(0, 4)}-01-01`;
  }
}

function isHourlySnapshot(reading: MeterReading): boolean {
  return reading.notes?.toLowerCase() === 'hourly interval snapshot';
}

export async function getRecordedConsumptionChart(
  meterIds: readonly string[],
  range: TimeRange,
  date: string,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const from = getPeriodStart(date, range);
  const readings = await getMeterReadings(meterIds, signal, {
    fromUtc: `${from}T00:00:00.000Z`,
    toUtc: `${date}T23:59:59.9999999Z`,
  });
  if (readings.length === 0) return [];

  const meterDay = (reading: MeterReading) => `${reading.meterId}/${reading.timestamp.slice(0, 10)}`;
  const dailyKeys = new Set(readings.filter((reading) => !isHourlySnapshot(reading)).map(meterDay));
  const daily = readings.filter((reading) => !isHourlySnapshot(reading) || !dailyKeys.has(meterDay(reading)));
  if (range === 'day') {
    const hourly = readings.filter(isHourlySnapshot);
    const hourlyMeters = new Set(hourly.map((reading) => reading.meterId));
    if (hourlyMeters.size === meterIds.length) return sumReadingsByHour(hourly, date);
    return [{ label: date, value: daily.reduce((sum, reading) => sum + reading.consumption, 0) }];
  }

  return groupForPeriod(daily, range, date);
}
