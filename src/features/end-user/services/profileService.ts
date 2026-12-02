import http from '../../../services/http';
import type { User, Zone } from '../../../shared/types';

export async function getUserById(id: string, signal?: AbortSignal): Promise<User> {
  const response = await http.get<User>(`/users/${encodeURIComponent(id)}`, { signal });
  return response.data;
}

export type UpdateUserProfileInput = Partial<
  Pick<User, 'name' | 'email' | 'phone' | 'notificationPreferences'>
>;

export type UpdateUserNotificationPreferencesInput = Pick<
  User,
  'emailNotifications' | 'smsNotifications'
>;

export async function updateUserProfile(
  id: string,
  payload: UpdateUserProfileInput,
): Promise<User> {
  const response = await http.patch<User>(`/users/${encodeURIComponent(id)}`, payload);
  return response.data;
}

export async function updateUserNotificationPreferences(
  id: string,
  payload: UpdateUserNotificationPreferencesInput,
): Promise<User> {
  const response = await http.patch<User>(`/users/${encodeURIComponent(id)}`, payload);
  return response.data;
}

export async function getZoneById(id: string): Promise<Zone> {
  const response = await http.get<Zone>(`/zones/${encodeURIComponent(id)}`);
  return response.data;
}
