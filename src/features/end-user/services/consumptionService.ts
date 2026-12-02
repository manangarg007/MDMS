import http from '../../../services/http';
import { getMeterConsumptionChart } from '../../../services/readingAnalytics';
import type { Meter, TimeRange } from '../../../shared/types';
import type { ConsumptionScope, ConsumptionSeries } from '../types/consumption';

export async function getConsumptionSeries(
  scope: ConsumptionScope,
  scopeId: string,
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ConsumptionSeries> {
  const meterResponse = await http.get<Meter[]>('/meters', {
    params: scope === 'user' ? { ownerId: scopeId } : scope === 'zone' ? { zoneId: scopeId } : undefined,
    signal,
  });
  const meterIds = meterResponse.data.map((meter) => meter.id);

  return {
    id: `${scope}-${scopeId}-${range}`,
    scope,
    scopeId,
    range,
    points: await getMeterConsumptionChart(meterIds, range, signal),
  };
}
