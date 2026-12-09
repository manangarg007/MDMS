export interface TariffConfig {
  firstSlabLimit: number;
  secondSlabLimit: number;
  firstSlabRate: number;
  secondSlabRate: number;
  thirdSlabRate: number;
  fixedCharge: number;
  taxRate: number;
  lateFee: number;
}

export interface BillCalculationOptions {
  isOverdue?: boolean;
}

export interface BillCalculationResult {
  units: number;
  energyCharge: number;
  fixedCharge: number;
  tax: number;
  lateFee: number;
  total: number;
}

export const DEFAULT_TARIFF: TariffConfig = {
  firstSlabLimit: 100,
  secondSlabLimit: 200,
  firstSlabRate: 3.5,
  secondSlabRate: 4.8,
  thirdSlabRate: 6.0,
  fixedCharge: 50,
  taxRate: 0.05,
  lateFee: 25,
};

function roundCurrency(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}

/**
 * Pure progressive-slab bill calculation aligned with MDMS.API BillingTariffOptions:
 * - 0..100 units @ Rs 3.50
 * - 101..200 units @ Rs 4.80
 * - >200 units @ Rs 6.00
 * - Rs 50 fixed charge + 5% tax on (energyCharge + fixedCharge)
 * - Single rounding to 2 decimals, plus optional Rs 25 overdue late fee.
 */
export function calculateBill(
  rawUnits: number,
  tariff: TariffConfig = DEFAULT_TARIFF,
  options: BillCalculationOptions = {},
): BillCalculationResult {
  const units = Number.isFinite(rawUnits) && rawUnits > 0 ? rawUnits : 0;

  const firstBand = Math.min(units, tariff.firstSlabLimit);
  const secondBand = Math.max(0, Math.min(units, tariff.secondSlabLimit) - tariff.firstSlabLimit);
  const thirdBand = Math.max(0, units - tariff.secondSlabLimit);

  const rawEnergy =
    firstBand * tariff.firstSlabRate +
    secondBand * tariff.secondSlabRate +
    thirdBand * tariff.thirdSlabRate;

  const rawTax = (rawEnergy + tariff.fixedCharge) * tariff.taxRate;
  const lateFee = options.isOverdue ? tariff.lateFee : 0;
  const total = roundCurrency(rawEnergy + tariff.fixedCharge + rawTax + lateFee);

  return {
    units,
    energyCharge: roundCurrency(rawEnergy),
    fixedCharge: roundCurrency(tariff.fixedCharge),
    tax: roundCurrency(rawTax),
    lateFee: roundCurrency(lateFee),
    total,
  };
}
