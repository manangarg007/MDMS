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
  const points = await getConsumptionReport({
    ...getConsumptionPeriod(range),
    range,
    zoneId: scope === 'zone' ? scopeId : undefined,
  }, signal);
  return { id, scope, scopeId, range, points };
}
