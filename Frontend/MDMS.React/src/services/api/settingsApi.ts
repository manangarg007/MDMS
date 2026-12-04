import { getJson, putJson } from '../http';
import type { EnterpriseSettings, ZoneSettings } from '../../shared/types';

interface NotificationPreferenceDto {
  userId: string;
  emailEnabled: boolean;
  smsEnabled: boolean;
}

export interface UserProfileDto {
  id: string;
  code: string;
  name: string;
  email: string;
  phone: string | null;
  role: string;
  zoneName: string | null;
  notificationPreferences: NotificationPreferenceDto;
}

type ZoneSettingsDto = ZoneSettings & { zoneName: string; tamperAlertsEnabled: boolean };
type ZoneSettingsRequest = Omit<ZoneSettingsDto, 'id' | 'zoneId' | 'zoneName'>;
type EnterpriseSettingsRequest = Omit<EnterpriseSettings, 'id'>;

function profilePath(userId: string): string {
  return `/api/settings/users/${encodeURIComponent(userId)}/profile`;
}

export function getProfile(userId: string, signal?: AbortSignal) {
  return getJson<UserProfileDto>(profilePath(userId), { signal });
}

export function saveProfile(userId: string, request: { name: string; email: string; phone?: string }) {
  return putJson<UserProfileDto>(profilePath(userId), request);
}

export function saveNotificationPreferences(userId: string, request: { emailEnabled: boolean; smsEnabled: boolean }) {
  return putJson<NotificationPreferenceDto>(
    `/api/settings/users/${encodeURIComponent(userId)}/notification-preferences`,
    request,
  );
}

export function getZoneSettings(zoneId: string, signal?: AbortSignal) {
  return getJson<ZoneSettingsDto>(`/api/settings/zones/${encodeURIComponent(zoneId)}`, { signal });
}

export function saveZoneSettings(zoneId: string, request: ZoneSettingsRequest) {
  return putJson<ZoneSettingsDto>(`/api/settings/zones/${encodeURIComponent(zoneId)}`, request);
}

export function getEnterpriseSettings(signal?: AbortSignal) {
  return getJson<EnterpriseSettings>('/api/settings/enterprise', { signal });
}

export function saveEnterpriseSettings(request: EnterpriseSettingsRequest) {
  return putJson<EnterpriseSettings>('/api/settings/enterprise', request);
}
