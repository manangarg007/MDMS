import { useEffect, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { MeterReading, TimeRange } from '../../../shared/types';
import { startPolling } from '../../../shared/hooks/startPolling';
import { getBills, getLatestBill, getOutstandingBills } from '../services/billService';
import { getConsumptionSeries } from '../services/consumptionService';
import { getPrimaryMeter, getReadings } from '../services/meterService';
import { getUserById } from '../services/profileService';
import type { ConsumptionSeries } from '../types/consumption';
import type { DashboardSummary } from '../types/dashboard';

interface ConsumptionState {
  range: TimeRange | null;
  series: ConsumptionSeries | null;
  isLoading: boolean;
  error: string | null;
}

export interface UseDashboardDataResult {
  summary: DashboardSummary | null;
  isSummaryLoading: boolean;
  summaryError: string | null;
  consumption: ConsumptionState;
}

function getErrorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'An unexpected error occurred.';
}

export function useDashboardData(range: TimeRange): UseDashboardDataResult {
  const { user } = useAuth();
  const userId = user?.id;
  const zoneId = user?.zoneId;
  const [summaryState, setSummaryState] = useState<{
    userId: string;
    zoneId?: string;
    summary: DashboardSummary | null;
    error: string | null;
  } | null>(null);
  const [consumption, setConsumption] = useState<ConsumptionState & { userId?: string }>({
    range: null,
    series: null,
    isLoading: true,
    error: null,
  });
  const [latest, setLatest] = useState<{ userId: string; meterId: string; reading?: MeterReading }>();
  const activeSummary = summaryState?.userId === userId && summaryState?.zoneId === zoneId ? summaryState : null;
  const summary = activeSummary?.summary ?? null;
  const meterId = summary?.meter.id;

  useEffect(() => {
    if (!userId) return;
    const controller = new AbortController();

    async function loadSummary(id: string) {
      const [customer, meter, latestBill, outstandingBills, pendingBills, paidBills] = await Promise.all([
        getUserById(id, controller.signal),
        getPrimaryMeter(id, controller.signal),
        getLatestBill(id),
        getOutstandingBills(id),
        getBills({ userId: id, status: 'pending', page: 1, limit: 1 }),
        getBills({ userId: id, status: 'paid', page: 1, limit: 1 }),
      ]);
      if (controller.signal.aborted) return;
      if (!meter) throw new Error('No meter is assigned to your account.');
      // The member-facing profile and meter expose the zone label; zone details are admin-only.
      const zone: DashboardSummary['zone'] = {
        id: meter.zoneId,
        name: meter.zoneName || customer.zoneName || 'Your zone',
        location: '',
        pincode: '',
        adminId: '',
        totalMeters: 0,
        status: 'active',
      };
      if (controller.signal.aborted) return;

      setSummaryState({
        userId: id,
        zoneId,
        error: null,
        summary: {
          user: customer, zone, meter, latestBill,
          latestPendingBill: pendingBills.items[0] ?? null,
          latestPaidBill: paidBills.items[0] ?? null,
          currentConsumption: latestBill?.units ?? null,
          currentConsumptionSource: latestBill ? 'bill' : null,
          outstandingBalance: outstandingBills.reduce((total, bill) => total + bill.amount, 0),
        },
      });
    }

    void loadSummary(userId).catch((error: unknown) => {
      if (!controller.signal.aborted) {
        setSummaryState({ userId, zoneId, summary: null, error: getErrorMessage(error) });
      }
    });

    return () => controller.abort();
  }, [userId, zoneId]);

  useEffect(() => {
    if (!userId || !meterId) return;
    return startPolling((signal) => getReadings({ meterId, page: 1, limit: 1, signal })
      .then(({ items }) => {
        if (!signal.aborted) setLatest({ userId, meterId, reading: items[0] });
      })
      .catch(() => {
        // Keep the latest successful reading while the next poll retries.
      }));
  }, [meterId, userId]);

  useEffect(() => {
    if (!userId) return;
    return startPolling((signal, background) =>
      getConsumptionSeries('user', userId, range, signal)
      .then((series) => {
        if (!signal.aborted) {
          setConsumption({ userId, range, series, isLoading: false, error: null });
        }
      })
      .catch((error: unknown) => {
        if (!signal.aborted && !background) {
          setConsumption({
            userId,
            range,
            series: null,
            isLoading: false,
            error: `Unable to load consumption data: ${getErrorMessage(error)}`,
          });
        }
      }));
  }, [range, userId]);

  const activeConsumption =
    consumption.range === range && consumption.userId === userId
      ? consumption
      : { range, series: null, isLoading: true, error: null };

  const reading = latest?.userId === userId && latest?.meterId === meterId ? latest?.reading : undefined;

  return {
    summary: summary && reading ? {
      ...summary,
      meter: { ...summary.meter, lastReading: reading.reading, lastReadingAt: reading.timestamp },
      currentConsumption: reading.consumption,
      currentConsumptionSource: 'reading',
    } : summary,
    isSummaryLoading: Boolean(userId && !activeSummary),
    summaryError: activeSummary?.error ?? null,
    consumption: activeConsumption,
  };
}
