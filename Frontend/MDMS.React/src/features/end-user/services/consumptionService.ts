import { getMeters } from '../../../services/api/metersApi';
import { getMeterConsumptionChart } from '../../../services/readingAnalytics';
import type { TimeRange } from '../../../shared/types';
import type { ConsumptionScope, ConsumptionSeries } from '../types/consumption';

export async function getConsumptionSeries(
  scope: ConsumptionScope,
  scopeId: string,
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ConsumptionSeries> {
  const meterPage = await getMeters(
    {
      ...(scope === 'user' ? { ownerId: scopeId } : scope === 'zone' ? { zoneId: scopeId } : {}),
      pageSize: 100,
    },
    signal,
  );
  const meterIds = meterPage.items.map((meter) => meter.id);

  return {
    id: `${scope}-${scopeId}-${range}`,
    scope,
    scopeId,
    range,
    points: await getMeterConsumptionChart(meterIds, range, signal),
  };
}
