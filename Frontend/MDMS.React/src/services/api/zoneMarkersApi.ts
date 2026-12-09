import { getJson } from '../http';

export interface ZoneMarkerDto {
  id: string;
  name: string;
  latitude: number | null;
  longitude: number | null;
  customerCount: number;
  monthlyConsumptionKwh: number;
  criticalAlertCount: number;
  topCriticalAlertRules?: string[] | null;
}

export function getZoneMarkers(signal?: AbortSignal): Promise<ZoneMarkerDto[]> {
  return getJson<ZoneMarkerDto[]>('/api/zones/markers', { signal });
}
