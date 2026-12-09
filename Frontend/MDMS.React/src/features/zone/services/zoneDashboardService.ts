import { getZoneById as fetchZoneById } from '../../../services/api/zonesApi';
import { getAllBills, mapZoneDto } from '../../../services/listQuery';
import type { Zone } from '../../../shared/types';

export interface ZoneBillingTotals {
  currentMonthBillTotal: number;
  currentMonthPaidTotal: number;
  outstandingBillTotal: number;
}

export async function getZoneById(zoneId: string, signal?: AbortSignal): Promise<Zone> {
  const zone = await fetchZoneById(zoneId, signal);
  if (!zone) throw new Error('Zone was not found.');
  return mapZoneDto(zone);
}

export async function getZoneBillingTotals(zoneId: string, signal?: AbortSignal): Promise<ZoneBillingTotals> {
  const bills = await getAllBills({ zoneId }, signal);
  const now = new Date();
  const billingMonth = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
  const monthBills = bills.filter((bill) => bill.month === billingMonth);
  return {
    currentMonthBillTotal: monthBills.reduce((total, bill) => total + bill.amount, 0),
    currentMonthPaidTotal: monthBills.filter((bill) => bill.status === 'paid').reduce((total, bill) => total + bill.amount, 0),
    outstandingBillTotal: bills.filter((bill) => bill.status !== 'paid')
      .reduce((total, bill) => total + bill.amount + (bill.lateFeeIfPaidToday ?? 0), 0),
  };
}
