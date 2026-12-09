import { useCallback } from 'react';
import { useAuth } from '../../auth/AuthContext';
import { usePolling } from '../../../shared/hooks/usePolling';
import type { TimeRange } from '../../../shared/types';
import { getConsumptionSeries } from '../services/consumptionService';
import { getPrimaryMeter, getReadings } from '../services/meterService';

export interface UseMeterDataOptions {
  range: TimeRange;
  from: string;
  to: string;
  readingAt?: string;
  page: number;
  limit?: number;
}

export function useMeterData({
  range,
  from,
  to,
  readingAt,
  page,
  limit = 10,
}: UseMeterDataOptions) {
  const { user } = useAuth();
  const userId = user?.id;
  const loadMeter = useCallback((signal: AbortSignal) => getPrimaryMeter(userId ?? '', signal), [userId]);
  const assignedMeter = usePolling(userId ? loadMeter : null, 0);
  const meter = assignedMeter.data;
  const meterId = meter?.id;
  const loadSeries = useCallback((signal: AbortSignal) => getConsumptionSeries('user', userId ?? '', range, signal), [range, userId]);
  const series = usePolling(userId ? loadSeries : null);
  const loadReadings = useCallback((signal: AbortSignal) => {
    const selectedInstant = readingAt ? new Date(readingAt) : null;
    const hasInstant = selectedInstant && !Number.isNaN(selectedInstant.getTime());
    const queryFrom = hasInstant ? selectedInstant.toISOString() : `${from}T00:00:00.000Z`;
    const queryTo = hasInstant
      ? new Date(selectedInstant.getTime() + 60_000 - 1).toISOString()
      : `${to}T23:59:59.999Z`;
    return getReadings({ meterId: meterId ?? '', from: queryFrom, to: queryTo, page, limit, signal });
  }, [from, limit, meterId, page, readingAt, to]);
  const readings = usePolling(meterId ? loadReadings : null);

  return {
    meter,
    points: series.data?.points ?? [],
    seriesLoading: series.loading,
    seriesError: series.data ? null : series.error?.message ?? null,
    reloadSeries: series.refresh,
    readings: readings.data?.items ?? [],
    totalReadings: readings.data?.total ?? 0,
    readingsLoading: assignedMeter.loading || readings.loading,
    readingsError: assignedMeter.error?.message ?? (readings.data ? null : readings.error?.message ?? null),
    reloadReadings: assignedMeter.error ? assignedMeter.refresh : readings.refresh,
    lastSyncedAt: series.lastSyncedAt === null || readings.lastSyncedAt === null
      ? null : Math.min(series.lastSyncedAt, readings.lastSyncedAt),
    stale: Boolean(series.error || readings.error),
  };
}
