import { getJson } from '../http';
import type { ChartSeriesPoint, TimeRange } from '../../shared/types';
import { mapConsumptionBuckets, type ConsumptionBucketDto } from '../../shared/utils/reporting';

export interface ConsumptionReportQuery {
  fromDate: string;
  toDate: string;
  range: TimeRange;
  meterId?: string;
  zoneId?: string;
}

interface ConsumptionReportDto {
  buckets: ConsumptionBucketDto[];
}

export async function getConsumptionReport(
  query: ConsumptionReportQuery,
  signal?: AbortSignal,
): Promise<ChartSeriesPoint[]> {
  const report = await getJson<ConsumptionReportDto>('/api/reports/consumption', {
    params: query,
    signal,
  });
  return mapConsumptionBuckets(report.buckets);
}
