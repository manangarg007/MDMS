import { getEndUserDashboard, mapDashboardChart } from '../../../services/api/dashboardApi';
import { getAllMeters } from '../../../services/listQuery';
import { getMeterConsumptionChart, getPeriodStart, getRecordedConsumptionChart } from '../../../services/readingAnalytics';
import type { TimeRange } from '../../../shared/types';
import type { ConsumptionScope, ConsumptionSeries } from '../types/consumption';

export async function getConsumptionSeries(
  scope: ConsumptionScope,
  scopeId: string,
  range: TimeRange,
  signal?: AbortSignal,
): Promise<ConsumptionSeries> {
  const id = `${scope}-${scopeId}-${range}`;
  if (scope !== 'user') {
    const meters = await getAllMeters({ zoneId: scope === 'zone' ? scopeId : undefined }, signal);
    const points = await getMeterConsumptionChart(meters.map((meter) => meter.id), range, signal);
    return { id, scope, scopeId, range, points };
  }

  const dashboard = await getEndUserDashboard(scopeId, range, signal);
  const latest = dashboard.lastSyncedAtUtc ? new Date(dashboard.lastSyncedAtUtc) : null;
  if (!latest || Number.isNaN(latest.getTime())) return { id, scope, scopeId, range, points: [] };

  const date = latest.toISOString().slice(0, 10);
  const today = new Date().toISOString().slice(0, 10);
  const start = getPeriodStart(today, range);
  const currentPoints = mapDashboardChart(dashboard.consumptionTrend);
  if (date >= start && currentPoints.length > 0) {
    return { id, scope, scopeId, range, points: currentPoints };
  }

  const meters = await getAllMeters({ ownerId: scopeId }, signal);
  const points = await getRecordedConsumptionChart(meters.map((meter) => meter.id), range, date, signal);
  const from = getPeriodStart(date, range);
  const recordedPeriod = from === date ? date : `${from} to ${date}`;
  return { id, scope, scopeId, range, points, recordedPeriod };
}
