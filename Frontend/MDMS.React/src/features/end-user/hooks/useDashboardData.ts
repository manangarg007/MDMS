import { useEffect, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { TimeRange } from '../../../shared/types';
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
      const readings = await getReadings({ meterId: meter.id, page: 1, limit: 1, signal: controller.signal });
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

      const latestReading = readings.items[0];
      setSummaryState({
        userId: id,
        zoneId,
        error: null,
        summary: {
          user: customer, zone, meter, latestBill,
          latestPendingBill: pendingBills.items[0] ?? null,
          latestPaidBill: paidBills.items[0] ?? null,
          currentConsumption: latestReading?.consumption ?? latestBill?.units ?? null,
          currentConsumptionSource: latestReading ? 'reading' : latestBill ? 'bill' : null,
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
    if (!userId) return;
    let isCurrent = true;
    const controller = new AbortController();

    getConsumptionSeries('user', userId, range, controller.signal)
      .then((series) => {
        if (isCurrent) {
          setConsumption({ userId, range, series, isLoading: false, error: null });
        }
      })
      .catch((error: unknown) => {
        if (isCurrent) {
          setConsumption({
            userId,
            range,
            series: null,
            isLoading: false,
            error: `Unable to load consumption data: ${getErrorMessage(error)}`,
          });
        }
      });

    return () => {
      isCurrent = false;
      controller.abort();
    };
  }, [range, userId]);

  const activeConsumption =
    consumption.range === range && consumption.userId === userId
      ? consumption
      : { range, series: null, isLoading: true, error: null };

  const activeSummary = summaryState && summaryState.userId === userId && summaryState.zoneId === zoneId
    ? summaryState
    : null;

  return {
    summary: activeSummary?.summary ?? null,
    isSummaryLoading: Boolean(userId && !activeSummary),
    summaryError: activeSummary?.error ?? null,
    consumption: activeConsumption,
  };
}
