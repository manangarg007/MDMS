import type { ChartSeriesPoint, TimeRange } from '../types';

export interface ConsumptionPeriod {
  fromDate: string;
  toDate: string;
}

export interface ConsumptionBucketDto {
  label: string;
  value: number;
  previousValue: number | null;
}

export function getConsumptionPeriod(
  range: TimeRange,
  referenceDate = new Date(),
): ConsumptionPeriod {
  const date = new Date(referenceDate);
  const year = date.getFullYear();
  const month = date.getMonth();
  const day = date.getDate();
  const format = (value: Date) =>
    `${value.getFullYear()}-${String(value.getMonth() + 1).padStart(2, '0')}-${String(value.getDate()).padStart(2, '0')}`;

  if (range === 'day') {
    const today = format(date);
    return { fromDate: today, toDate: today };
  }
  if (range === 'week') {
    const from = new Date(year, month, day - 6);
    return { fromDate: format(from), toDate: format(date) };
  }
  if (range === 'month') {
    return {
      fromDate: format(new Date(year, month, 1)),
      toDate: format(new Date(year, month + 1, 0)),
    };
  }
  return {
    fromDate: `${year}-01-01`,
    toDate: `${year}-12-31`,
  };
}

export function mapConsumptionBuckets(
  buckets: readonly ConsumptionBucketDto[],
): ChartSeriesPoint[] {
  return buckets.map(({ label, value, previousValue }) => ({
    label,
    value,
    previousValue: previousValue ?? undefined,
  }));
}

export function isValidConsumptionPeriod(
  range: TimeRange,
  fromDate: string,
  toDate: string,
): boolean {
  if (!fromDate || !toDate) return false;
  if (range === 'day') return fromDate === toDate;
  if (range === 'month') {
    const from = new Date(`${fromDate}T00:00:00Z`);
    const to = new Date(`${toDate}T00:00:00Z`);
    return from.getUTCFullYear() === to.getUTCFullYear()
      && from.getUTCMonth() === to.getUTCMonth()
      && from.getUTCDate() === 1
      && to.getUTCDate() === new Date(Date.UTC(to.getUTCFullYear(), to.getUTCMonth() + 1, 0)).getUTCDate();
  }
  const fromDay = new Date(`${fromDate}T00:00:00Z`).getTime();
  const toDay = new Date(`${toDate}T00:00:00Z`).getTime();
  const dayCount = (toDay - fromDay) / 86_400_000;
  if (range === 'week') return dayCount === 6;
  return fromDate.endsWith('-01-01')
    && toDate === `${fromDate.slice(0, 4)}-12-31`;
}

export function sumConsumptionSeries(
  series: readonly (readonly ChartSeriesPoint[])[],
): ChartSeriesPoint[] {
  const totals = new Map<string, ChartSeriesPoint>();
  for (const points of series) {
    for (const point of points) {
      const total = totals.get(point.label);
      if (total) {
        total.value += point.value;
        total.previousValue = (total.previousValue ?? 0) + (point.previousValue ?? 0);
      } else {
        totals.set(point.label, { ...point });
      }
    }
  }
  return [...totals.values()];
}
