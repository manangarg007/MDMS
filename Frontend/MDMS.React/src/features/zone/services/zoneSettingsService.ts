import { backendHttp } from '../../../services/http';
import type { ZoneSettings } from '../../../shared/types';
import type { UpdateZoneSettingsInput } from '../types';

export async function getZoneSettings(
  zoneId: string,
  signal?: AbortSignal,
): Promise<ZoneSettings> {
  const response = await backendHttp.get<ZoneSettings>(
    `/api/settings/zones/${encodeURIComponent(zoneId)}`,
    { signal },
  );
  return response.data;
}

export async function updateZoneSettings(
  zoneId: string,
  payload: UpdateZoneSettingsInput,
): Promise<ZoneSettings> {
  const response = await backendHttp.put<ZoneSettings>(
    `/api/settings/zones/${encodeURIComponent(zoneId)}`,
    payload,
  );
  return response.data;
}
