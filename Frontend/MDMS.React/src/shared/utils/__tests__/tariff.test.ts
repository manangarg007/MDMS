import { describe, expect, it } from 'vitest';
import { calculateBill, DEFAULT_TARIFF } from '../tariff';

describe('calculateBill', () => {
  it('calculates fixed charge and 5% tax for 0 units', () => {
    const result = calculateBill(0);
    expect(result).toEqual({
      units: 0,
      energyCharge: 0,
      fixedCharge: 50,
      tax: 2.5,
      lateFee: 0,
      total: 52.5,
    });
  });

  it('calculates exact first slab boundary at 100 units', () => {
    const result = calculateBill(100);
    expect(result.energyCharge).toBe(350);
    expect(result.fixedCharge).toBe(50);
    expect(result.tax).toBe(20);
    expect(result.total).toBe(420);
  });

  it('applies second slab rate starting at 101 units', () => {
    const result = calculateBill(101);
    expect(result.energyCharge).toBe(354.8);
    expect(result.fixedCharge).toBe(50);
    expect(result.tax).toBe(20.24);
    expect(result.total).toBe(425.04);
  });

  it('calculates exact second slab boundary at 200 units', () => {
    const result = calculateBill(200);
    expect(result.energyCharge).toBe(830);
    expect(result.fixedCharge).toBe(50);
    expect(result.tax).toBe(44);
    expect(result.total).toBe(924);
  });

  it('applies third slab rate starting at 201 units', () => {
    const result = calculateBill(201);
    expect(result.energyCharge).toBe(836);
    expect(result.fixedCharge).toBe(50);
    expect(result.tax).toBe(44.3);
    expect(result.total).toBe(930.3);
  });

  it('matches the worked 256-unit example without and with overdue late fee', () => {
    const onTime = calculateBill(256, DEFAULT_TARIFF, { isOverdue: false });
    expect(onTime).toEqual({
      units: 256,
      energyCharge: 1166,
      fixedCharge: 50,
      tax: 60.8,
      lateFee: 0,
      total: 1276.8,
    });

    const overdue = calculateBill(256, DEFAULT_TARIFF, { isOverdue: true });
    expect(overdue.lateFee).toBe(25);
    expect(overdue.total).toBe(1301.8);
  });

  it('clamps negative or non-finite unit values to zero', () => {
    expect(calculateBill(-15).units).toBe(0);
    expect(calculateBill(Number.NaN).total).toBe(52.5);
  });
});
