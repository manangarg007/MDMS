import http, { backendHttp } from '../../../services/http';
import type { User, Zone, ZoneSettings } from '../../../shared/types';
import type {
  UpdateZoneAdminProfileInput,
  UpdateZoneSettingsInput,
  ZoneProfileOverview,
} from '../types';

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

export async function getZoneAdminProfile(
  zoneId: string,
  signal?: AbortSignal,
): Promise<ZoneProfileOverview> {
  const zoneRes = await http.get<Zone>(`/zones/${encodeURIComponent(zoneId)}`, {
    signal,
  });
  const zone = zoneRes.data;

  if (!zone.adminId) {
    return { zone, admin: null };
  }

  const adminRes = await http.get<User>(
    `/users/${encodeURIComponent(zone.adminId)}`,
    { signal },
  );

  return {
    zone,
    admin: adminRes.data,
  };
}

export async function updateZoneAdminProfile(
  adminId: string,
  payload: UpdateZoneAdminProfileInput,
): Promise<User> {
  const response = await http.patch<User>(
    `/users/${encodeURIComponent(adminId)}`,
    payload,
  );
  return response.data;
}
