import { getMeterById, getMeterReadings } from '../../../services/api/metersApi';
import { mapMeterDto, mapMeterReadingDto } from '../../../services/listQuery';
import type { Meter, MeterReading } from '../../../shared/types';

export async function getZoneMeterById(meterId: string, signal?: AbortSignal): Promise<Meter> {
  const meter = await getMeterById(meterId, signal);
  if (!meter) throw new Error('Meter was not found.');
  return mapMeterDto(meter);
}

export async function getZoneMeterReadings(meterId: string, limit = 20, signal?: AbortSignal): Promise<MeterReading[]> {
  const now = Date.now();
  const from = new Date(now - 30 * 86_400_000).toISOString();
  const to = new Date(now).toISOString();
  const result = await getMeterReadings(meterId, { from, to, limit: Math.min(limit, 100) }, signal);
  return result.items.map(mapMeterReadingDto);
}
