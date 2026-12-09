import { getEndUserDashboard, mapDashboardChart } from '../../../services/api/dashboardApi';
import { downsampleChart } from '../../../shared/utils/downsampleChart';
import { getConsumptionReport } from '../../../services/api/reportsApi';
import { getConsumptionPeriod } from '../../../shared/utils/reporting';
import type { TimeRange } from '../../../shared/types';
import type { ConsumptionScope, ConsumptionSeries } from '../types/consumption';

export async function getConsumptionSeries(
  scope: ConsumptionScope,
  scopeId: string,
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ConsumptionSeries> {
  const id = `${scope}-${scopeId}-${range}`;
  const points = scope === 'user'
    ? mapDashboardChart((await getEndUserDashboard(scopeId, range, signal)).consumptionTrend)
    : await getConsumptionReport({
    ...getConsumptionPeriod(range),
    range,
    zoneId: scope === 'zone' ? scopeId : undefined,
  }, signal);
  return { id, scope, scopeId, range, points: downsampleChart(points, (point) => point.value) };
}
