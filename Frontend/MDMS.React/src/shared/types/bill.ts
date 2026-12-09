import type { ListQueryParams } from './common';

export type BillStatus = 'pending' | 'paid' | 'overdue';

/**
 * Monthly electricity bill generated for a customer's meter.
 */
export interface Bill {
  tariffBreakdown?: {
    currency: string;
    slabs: { fromUnits: number; toUnits: number | null; units: number; ratePerKwh: number; amount: number }[];
    energyCharge: number;
    fixedCharge: number;
    taxRate: number;
    taxAmount: number;
    isReference?: boolean;
  } | null;
  id: string;
  code?: string;
  userId: string;
  userName?: string;
  meterId: string;
  meterNumber?: string;
  month: string;
  units: number;
  amount: number;
  generatedDate?: string;
  dueDate: string;
  paidDate?: string;
  status: BillStatus;
  lateFeeIfPaidToday?: number;
}

export interface BillDay {
  id: string;
  billId: string;
  date: string;
  reading: number;
  consumption: number;
  cost: number;
}

export interface BillQueryParams extends ListQueryParams {
  userId?: string;
  meterId?: string;
  status?: BillStatus;
  month?: string;
}
