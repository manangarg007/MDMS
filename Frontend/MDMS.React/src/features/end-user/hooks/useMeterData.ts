import { useCallback, useEffect, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { ChartSeriesPoint, Meter, MeterReading, TimeRange } from '../../../shared/types';
import { getConsumptionSeries } from '../services/consumptionService';
import { getPrimaryMeter, getReadings } from '../services/meterService';

interface SeriesState {
  resolvedKey: string;
  points: ChartSeriesPoint[];
  error: string | null;
}

interface ReadingsState {
  resolvedKey: string;
  readings: MeterReading[];
  total: number;
  error: string | null;
}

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
  const [meterState, setMeterState] = useState<{ userId: string; meter: Meter | null; error: string | null } | null>(null);
  const activeMeter = meterState?.userId === userId ? meterState : null;
  const meter = activeMeter?.meter ?? null;
  const meterId = meter?.id;
  const meterLoading = Boolean(userId && !activeMeter);
  const [seriesReloadCount, setSeriesReloadCount] = useState(0);
  const [readingsReloadCount, setReadingsReloadCount] = useState(0);

  const seriesKey = `${userId ?? ''}-${range}-${seriesReloadCount}`;
  const readingsKey = `${meterId ?? ''}-${from}-${to}-${readingAt ?? ''}-${page}-${limit}-${readingsReloadCount}`;

  const [seriesState, setSeriesState] = useState<SeriesState>({
    resolvedKey: '',
    points: [],
    error: null,
  });

  const [readingsState, setReadingsState] = useState<ReadingsState>({
    resolvedKey: '',
    readings: [],
    total: 0,
    error: null,
  });

  const reloadSeries = useCallback(() => {
    setSeriesReloadCount((prev) => prev + 1);
  }, []);

  const reloadReadings = useCallback(() => {
    setReadingsReloadCount((prev) => prev + 1);
  }, []);

  useEffect(() => {
    if (!userId) return;
    const controller = new AbortController();
    void getPrimaryMeter(userId, controller.signal)
      .then((meter) => {
        if (!controller.signal.aborted) setMeterState({ userId, meter, error: null });
      })
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setMeterState({
            userId, meter: null,
            error: error instanceof Error ? error.message : 'Unable to load your assigned meters.',
          });
        }
      });
    return () => controller.abort();
  }, [userId]);

  // Load consumption series for the selected TimeRange
  useEffect(() => {
    if (!userId) return;
    let active = true;
    const controller = new AbortController();
    getConsumptionSeries('user', userId, range, controller.signal)
      .then((series) => {
        if (!active) return;
        setSeriesState({
          resolvedKey: seriesKey,
          points: series.points,
          error: null,
        });
      })
      .catch(() => {
        if (!active) return;
        setSeriesState({
          resolvedKey: seriesKey,
          points: [],
          error: 'Unable to load consumption chart data.',
        });
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [range, seriesKey, userId]);

  // Load paginated meter readings for the selected date range
  useEffect(() => {
    if (!meterId) return;
    const controller = new AbortController();
    let active = true;
    const selectedInstant = readingAt ? new Date(readingAt) : null;
    const queryFrom = selectedInstant && !Number.isNaN(selectedInstant.getTime())
      ? selectedInstant.toISOString()
      : `${from}T00:00:00.000Z`;
    const queryTo = selectedInstant && !Number.isNaN(selectedInstant.getTime())
      ? new Date(selectedInstant.getTime() + 60_000 - 1).toISOString()
      : `${to}T23:59:59.999Z`;

    getReadings({
      meterId,
      from: queryFrom,
      to: queryTo,
      page,
      limit,
      signal: controller.signal,
    })
      .then((result) => {
        if (!active) return;
        setReadingsState({
          resolvedKey: readingsKey,
          readings: result.items,
          total: result.total,
          error: null,
        });
      })
      .catch(() => {
        if (!active) return;
        setReadingsState({
          resolvedKey: readingsKey,
          readings: [],
          total: 0,
          error: 'Unable to load meter readings.',
        });
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [from, to, readingAt, page, limit, meterId, readingsKey]);

  const seriesLoading = seriesState.resolvedKey !== seriesKey;
  const readingsLoading = meterLoading || Boolean(meterId && readingsState.resolvedKey !== readingsKey);

  return {
    meter,
    points: seriesState.points,
    seriesLoading,
    seriesError: seriesLoading ? null : seriesState.error,
    reloadSeries,
    readings: readingsState.resolvedKey === readingsKey ? readingsState.readings : [],
    totalReadings: readingsState.resolvedKey === readingsKey ? readingsState.total : 0,
    readingsLoading,
    readingsError: readingsLoading ? null : activeMeter?.error ?? (meterId ? readingsState.error : null),
    reloadReadings,
  };
}
