import { describe, expect, it } from 'vitest';
import type { Meter, MeterReading, Zone } from '../../types';
import {
  sumReadingsByDay,
  sumReadingsByHour,
  sumReadingsByMonth,
  sumReadingsByWeek,
  sumReadingsByZone,
} from '../chartGrouping';

function makeReading(
  id: string,
  meterId: string,
  timestamp: string,
  consumption: number,
): MeterReading {
  return {
    id,
    meterId,
    timestamp,
    reading: consumption,
    consumption,
  };
}

describe('chartGrouping helpers', () => {
  it('sumReadingsByHour returns 24 buckets and excludes 23:59 daily closing summary', () => {
    const readings: MeterReading[] = [
      makeReading('r1', 'm1', '2026-12-01T09:15:00Z', 4.5),
      makeReading('r2', 'm1', '2026-12-01T09:45:00Z', 2.5),
      makeReading('r3', 'm1', '2026-12-01T23:59:00Z', 99),
      makeReading('r4', 'm1', '2026-12-02T09:00:00Z', 10),
    ];

    const buckets = sumReadingsByHour(readings, '2026-12-01');
    expect(buckets).toHaveLength(24);
    expect(buckets[9]).toEqual({ label: '09:00', value: 7 });
    expect(buckets[23]).toEqual({ label: '23:00', value: 0 });
  });

  it('sumReadingsByDay returns 7 consecutive days and prefers hourly sums over 23:59 closing', () => {
    const readings: MeterReading[] = [
      makeReading('r1', 'm1', '2026-12-01T10:00:00Z', 5),
      makeReading('r2', 'm1', '2026-12-01T23:59:00Z', 50),
      makeReading('r3', 'm1', '2026-12-03T23:59:00Z', 12),
    ];

    const series = sumReadingsByDay(readings, '2026-12-01');
    expect(series).toHaveLength(7);
    expect(series[0].value).toBe(5);
    expect(series[1].value).toBe(0);
    expect(series[2].value).toBe(12);
  });

  it('sumReadingsByWeek groups month days into 5 week buckets', () => {
    const readings: MeterReading[] = [
      makeReading('r1', 'm1', '2026-12-02T08:00:00Z', 10),
      makeReading('r2', 'm1', '2026-12-10T08:00:00Z', 20),
      makeReading('r3', 'm1', '2026-12-30T08:00:00Z', 30),
    ];

    const weeks = sumReadingsByWeek(readings, '2026-12');
    expect(weeks).toHaveLength(5);
    expect(weeks[0]).toEqual({ label: 'Dec W1', value: 10 });
    expect(weeks[1]).toEqual({ label: 'Dec W2', value: 20 });
    expect(weeks[4]).toEqual({ label: 'Dec W5', value: 30 });
  });

  it('sumReadingsByMonth and sumReadingsByZone aggregate across year and zones accurately', () => {
    const zones: Zone[] = [
      { id: 'z1', name: 'North', location: 'BLR', pincode: '560001', description: '', adminId: 'za-1', status: 'active', totalMeters: 1 },
      { id: 'z2', name: 'South', location: 'BLR', pincode: '560002', description: '', adminId: 'za-2', status: 'active', totalMeters: 1 },
    ];
    const meters: Meter[] = [
      { id: 'm1', meterNumber: 'MTR-1', ownerId: 'u1', zoneId: 'z1', address: 'A', status: 'active', lastReading: 10, installedDate: '2026-01-01', tariffCategory: 'residential' },
      { id: 'm2', meterNumber: 'MTR-2', ownerId: 'u2', zoneId: 'z2', address: 'B', status: 'active', lastReading: 20, installedDate: '2026-01-01', tariffCategory: 'residential' },
    ];
    const readings: MeterReading[] = [
      makeReading('r1', 'm1', '2026-03-05T10:00:00Z', 15.25),
      makeReading('r2', 'm2', '2026-11-12T23:59:00Z', 40.5),
      makeReading('r3', 'm2', '2026-12-20T23:59:00Z', 99),
    ];

    const months = sumReadingsByMonth(readings, 2026);
    expect(months).toHaveLength(12);
    expect(months[2]).toEqual({ label: 'Mar', value: 15.25 });
    expect(months[10]).toEqual({ label: 'Nov', value: 40.5 });

    const byZone = sumReadingsByZone(zones, meters, readings, 'year', '2026-12-01');
    expect(byZone).toEqual([
      { zoneId: 'z1', zoneName: 'North', consumptionKwh: 15.25 },
      { zoneId: 'z2', zoneName: 'South', consumptionKwh: 40.5 },
    ]);
  });
});
