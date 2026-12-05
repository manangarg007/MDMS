import { getMeterReadings as getReadingsPage } from './api/metersApi';
import type { MeterReadingQueryParams } from './api/contracts';
import { collectPages, mapMeterReadingDto } from './listQuery';
import type { MeterReading } from '../shared/types';

/** Collects every API page of readings for the supplied meters. */
export async function getMeterReadings(
  meterIds: readonly string[],
  signal?: AbortSignal,
  range?: Pick<MeterReadingQueryParams, 'fromUtc' | 'toUtc'>,
): Promise<MeterReading[]> {
  const ids = [...new Set(meterIds)];
  const readings: MeterReading[] = [];
  const parallelMeters = 6;
  for (let index = 0; index < ids.length; index += parallelMeters) {
    const batch = await Promise.all(ids.slice(index, index + parallelMeters).map((id) =>
      collectPages((page, pageSize) => getReadingsPage(id, { ...range, page, pageSize }, signal)),
    ));
    readings.push(...batch.flatMap((items) => items.map(mapMeterReadingDto)));
  }
  return readings;
}
