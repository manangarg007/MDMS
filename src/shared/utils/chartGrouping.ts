import type { ChartSeriesPoint, MeterReading } from '../types';

const DAILY_CLOSING_TIME = '23:59';

function isDailyClosingReading(reading: MeterReading): boolean {
  return reading.timestamp.slice(11, 16) === DAILY_CLOSING_TIME;
}

function getDailyConsumption(readings: readonly MeterReading[]): Map<string, number> {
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
  return new Date(`${date}T00:00:00.000Z`).toLocaleDateString('en-US', {
    day: 'numeric',
    month: 'short',
    timeZone: 'UTC',
  });
}

/** Returns 24 hourly consumption buckets for one UTC calendar day. */
export function sumReadingsByHour(
  readings: readonly MeterReading[],
  date: string,
): ChartSeriesPoint[] {
  const hourlyTotals = new Map<number, number>();

  for (const reading of readings) {
    if (!reading.timestamp.startsWith(`${date}T`) || isDailyClosingReading(reading)) continue;

    const hour = Number(reading.timestamp.slice(11, 13));
    if (Number.isInteger(hour) && hour >= 0 && hour < 24) {
      hourlyTotals.set(hour, (hourlyTotals.get(hour) ?? 0) + reading.consumption);
    }
  }

  return Array.from({ length: 24 }, (_, hour) => ({
    label: `${String(hour).padStart(2, '0')}:00`,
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
  const [year, month] = yearMonth.split('-').map(Number);
  const monthStart = new Date(Date.UTC(year, month - 1, 1));
  const daysInMonth = new Date(Date.UTC(year, month, 0)).getUTCDate();
  const weekTotals = Array.from({ length: 5 }, () => 0);

  for (let day = 1; day <= daysInMonth; day++) {
    const date = `${yearMonth}-${String(day).padStart(2, '0')}`;
    const weekIndex = Math.ceil(day / 7) - 1;
    weekTotals[weekIndex] += dailyTotals.get(date) ?? 0;
  }

  const monthLabel = monthStart.toLocaleDateString('en-US', { month: 'short', timeZone: 'UTC' });
  return weekTotals.map((value, index) => ({ label: `${monthLabel} W${index + 1}`, value }));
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
    label: new Date(Date.UTC(year, index, 1)).toLocaleDateString('en-US', {
      month: 'short',
      timeZone: 'UTC',
    }),
    value,
  }));
}
