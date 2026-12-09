import type { BillDay } from '../../shared/types';

export interface ProgressiveTariff {
  readonly firstSlabLimit: number;
  readonly secondSlabLimit: number;
  readonly firstSlabRate: number;
  readonly secondSlabRate: number;
  readonly thirdSlabRate: number;
  readonly fixedCharge: number;
  readonly taxRate: number;
  readonly lateFee: number;
}

export interface BillCalculation {
  readonly energyCharge: number;
  readonly fixedCharge: number;
  readonly taxAmount: number;
  readonly lateFee: number;
  readonly total: number;
}

export interface TariffBreakdown {
  readonly currency: string;
  readonly slabs: readonly {
    readonly fromUnits: number;
    readonly toUnits: number | null;
    readonly units: number;
    readonly ratePerKwh: number;
    readonly amount: number;
  }[];
  readonly energyCharge: number;
  readonly fixedCharge: number;
  readonly taxRate: number;
  readonly taxAmount: number;
  readonly isReference?: boolean;
}

export const DEFAULT_PROGRESSIVE_TARIFF: ProgressiveTariff = {
  firstSlabLimit: 100,
  secondSlabLimit: 200,
  firstSlabRate: 3.5,
  secondSlabRate: 4.8,
  thirdSlabRate: 6,
  fixedCharge: 50,
  taxRate: 0.05,
  lateFee: 25,
};

function roundMoney(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}

/** The shared tariff calculation. Intermediate charges stay unrounded; only the final total is rounded. */
export function calculateBill(
  units: number,
  tariff: ProgressiveTariff = DEFAULT_PROGRESSIVE_TARIFF,
  lateFee = 0,
): BillCalculation {
  if (!Number.isFinite(units) || units < 0) {
    throw new RangeError('Bill consumption must be a finite, non-negative number.');
  }
  if (tariff.firstSlabLimit <= 0 || tariff.secondSlabLimit <= tariff.firstSlabLimit) {
    throw new RangeError('Tariff slab limits are invalid.');
  }

  const firstSlabUnits = Math.min(units, tariff.firstSlabLimit);
  const secondSlabUnits = Math.max(0, Math.min(units, tariff.secondSlabLimit) - tariff.firstSlabLimit);
  const thirdSlabUnits = Math.max(0, units - tariff.secondSlabLimit);
  const energyCharge = firstSlabUnits * tariff.firstSlabRate
    + secondSlabUnits * tariff.secondSlabRate
    + thirdSlabUnits * tariff.thirdSlabRate;
  const taxAmount = (energyCharge + tariff.fixedCharge) * tariff.taxRate;

  return {
    energyCharge,
    fixedCharge: tariff.fixedCharge,
    taxAmount,
    lateFee,
    total: roundMoney(energyCharge + tariff.fixedCharge + taxAmount + lateFee),
  };
}

export function tariffFromBreakdown(breakdown: TariffBreakdown): ProgressiveTariff {
  const [first, second, third] = breakdown.slabs;
  if (!first || !second || !third || second.toUnits === null) {
    return DEFAULT_PROGRESSIVE_TARIFF;
  }

  return {
    firstSlabLimit: first.toUnits ?? second.fromUnits,
    secondSlabLimit: second.toUnits,
    firstSlabRate: first.ratePerKwh,
    secondSlabRate: second.ratePerKwh,
    thirdSlabRate: third.ratePerKwh,
    fixedCharge: breakdown.fixedCharge,
    taxRate: breakdown.taxRate,
    lateFee: DEFAULT_PROGRESSIVE_TARIFF.lateFee,
  };
}

/** Allocate the monthly tax/fixed charge through daily rows so displayed costs sum to the bill total. */
export function calculateDailyBillCosts(
  days: readonly BillDay[],
  units: number,
  billAmount: number,
  tariff: ProgressiveTariff,
  lateFee = 0,
): BillDay[] {
  if (days.length === 0) return [];

  let cumulativeUnits = 0;
  let cumulativeTotal = 0;
  const rows = days.map((day) => {
    const previousTotal = roundMoney(calculateBill(cumulativeUnits, tariff).total);
    cumulativeUnits = Math.min(units, cumulativeUnits + Math.max(0, day.consumption));
    const nextTotal = roundMoney(calculateBill(cumulativeUnits, tariff).total);
    const cost = roundMoney(nextTotal - previousTotal);
    cumulativeTotal = roundMoney(cumulativeTotal + cost);
    return { ...day, cost };
  });

  const targetTotal = roundMoney(billAmount + lateFee);
  const lastIndex = rows.length - 1;
  rows[lastIndex] = {
    ...rows[lastIndex],
    cost: roundMoney(rows[lastIndex].cost + targetTotal - cumulativeTotal),
  };
  return rows;
}
