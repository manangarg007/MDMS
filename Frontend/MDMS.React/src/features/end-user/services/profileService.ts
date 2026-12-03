import http, { backendHttp } from '../../../services/http';
import { getZoneById as getBackendZoneById } from '../../../services/api/zonesApi';
import type { User, UserRole, Zone } from '../../../shared/types';

interface BackendUserProfileDto {
  id: string;
  code: string;
  name: string;
  email: string;
  phone?: string | null;
  role: string;
  zoneName?: string | null;
  notificationPreferences: {
    userId: string;
    emailEnabled: boolean;
    smsEnabled: boolean;
  };
}

function mapRole(role: string): UserRole {
  switch (role) {
    case 'EnterpriseAdmin':
    case 'enterprise':
      return 'enterprise';
    case 'ZoneAdmin':
    case 'zone':
      return 'zone';
    default:
      return 'end-user';
  }
}

export async function getUserById(id: string, signal?: AbortSignal): Promise<User> {
  const response = await backendHttp.get<BackendUserProfileDto>(
    `/api/settings/users/${encodeURIComponent(id)}/profile`,
    { signal },
  );
  const dto = response.data;
  return {
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: mapRole(dto.role),
    zoneName: dto.zoneName ?? undefined,
    status: 'active',
    notificationPreferences: {
      email: dto.notificationPreferences.emailEnabled,
      sms: dto.notificationPreferences.smsEnabled,
    },
    emailNotifications: dto.notificationPreferences.emailEnabled,
    smsNotifications: dto.notificationPreferences.smsEnabled,
  };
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
  const dto = await getBackendZoneById(id);
  if (!dto) {
    throw new Error(`Zone '${id}' was not found.`);
  }
  return {
    id: dto.id,
    name: dto.name,
    location: dto.location,
    latitude: dto.latitude ?? undefined,
    longitude: dto.longitude ?? undefined,
    pincode: dto.pincode,
    description: dto.description,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
  };
}
