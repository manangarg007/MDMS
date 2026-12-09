import { useCallback, useEffect, useMemo, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { TimeRange } from '../../../shared/types';
import { usePolling } from '../../../shared/hooks/usePolling';
import { getBills, getOutstandingBills, getUserPayments } from '../services/billService';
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
  lastSyncedAt: number | null;
  stale: boolean;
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
  const activeSummary = summaryState?.userId === userId && summaryState?.zoneId === zoneId ? summaryState : null;
  const summary = activeSummary?.summary ?? null;
  const meterId = summary?.meter.id;

  useEffect(() => {
    if (!userId) return;
    const controller = new AbortController();

    async function loadSummary(id: string) {
      const now = new Date();
      const billingMonth = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
      const [customer, meter, currentMonthBills, outstandingBills, pendingBills, paidBills, payments] = await Promise.all([
        getUserById(id, controller.signal),
        getPrimaryMeter(id, controller.signal),
        getBills({ userId: id, billingMonth, page: 1, limit: 1 }),
        getOutstandingBills(id),
        getBills({ userId: id, status: 'pending', page: 1, limit: 1 }),
        getBills({ userId: id, status: 'paid', page: 1, limit: 1 }),
        getUserPayments(controller.signal).catch(() => []),
      ]);
      const latestBill = currentMonthBills.items[0] ?? null;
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
          lastPayment: payments[0]
            ? { amount: payments[0].amount, processedAtUtc: payments[0].processedAtUtc }
            : null,
          currentConsumption: latestBill?.units ?? null,
          currentConsumptionSource: latestBill ? 'bill' : null,
          outstandingBalance: outstandingBills.reduce(
            (total, bill) => total + bill.amount + (bill.lateFeeIfPaidToday ?? 0),
            0,
          ),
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

  const loadReading = useCallback(async (signal: AbortSignal) => {
    if (!meterId) return null;
    const now = Date.now();
    const from = new Date(now - 30 * 86_400_000).toISOString();
    const to = new Date(now).toISOString();
    const readings = await getReadings({ meterId, from, to, page: 1, limit: 1, signal });
    return readings.items[0] ?? null;
  }, [meterId]);
  const loadSeries = useCallback((signal: AbortSignal) => getConsumptionSeries('user', userId ?? '', range, signal), [range, userId]);
  const latest = usePolling(meterId ? loadReading : null);
  const trend = usePolling(userId ? loadSeries : null);
  const reading = latest.data;
  const liveSummary = useMemo(() => summary && reading ? {
    ...summary,
    meter: { ...summary.meter, lastReading: reading.reading, lastReadingAt: reading.timestamp },
    currentConsumption: reading.consumption,
    currentConsumptionSource: 'reading' as const,
  } : summary, [reading, summary]);

  return {
    summary: liveSummary,
    isSummaryLoading: Boolean(userId && !activeSummary),
    summaryError: activeSummary?.error ?? null,
    consumption: {
      range,
      series: trend.data,
      isLoading: trend.loading,
      error: trend.data ? null : trend.error?.message ?? null,
    },
    lastSyncedAt: latest.lastSyncedAt === null || trend.lastSyncedAt === null
      ? null : Math.min(latest.lastSyncedAt, trend.lastSyncedAt),
    stale: Boolean(latest.error || trend.error),
  };
}
