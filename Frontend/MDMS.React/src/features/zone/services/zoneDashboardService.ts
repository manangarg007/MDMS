import { getZoneById as fetchZoneById } from '../../../services/api/zonesApi';
import { mapZoneDto } from '../../../services/listQuery';
import type { Zone } from '../../../shared/types';

export async function getZoneById(zoneId: string, signal?: AbortSignal): Promise<Zone> {
  const zone = await fetchZoneById(zoneId, signal);
  if (!zone) throw new Error('Zone was not found.');
  return mapZoneDto(zone);
}
