import { getProfile, saveNotificationPreferences, saveProfile, type UserProfileDto } from '../../../services/api/settingsApi';
import { getZoneById as getBackendZoneById } from '../../../services/api/zonesApi';
import { mapZoneDto } from '../../../services/listQuery';
import type { User, UserRole, Zone } from '../../../shared/types';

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

function mapUserProfile(dto: UserProfileDto): User {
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

export async function getUserById(id: string, signal?: AbortSignal): Promise<User> {
  return mapUserProfile(await getProfile(id, signal));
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
  const current = await getProfile(id);
  return mapUserProfile(await saveProfile(id, {
    name: payload.name ?? current.name,
    email: payload.email ?? current.email,
    phone: payload.phone ?? current.phone ?? undefined,
  }));
}

export async function updateUserNotificationPreferences(
  id: string,
  payload: UpdateUserNotificationPreferencesInput,
): Promise<User> {
  const current = await getProfile(id);
  const preferences = await saveNotificationPreferences(id, {
    emailEnabled: payload.emailNotifications ?? current.notificationPreferences.emailEnabled,
    smsEnabled: payload.smsNotifications ?? current.notificationPreferences.smsEnabled,
  });
  return mapUserProfile({ ...current, notificationPreferences: preferences });
}

export async function getZoneById(id: string): Promise<Zone> {
  const dto = await getBackendZoneById(id);
  if (!dto) {
    throw new Error(`Zone '${id}' was not found.`);
  }
  return mapZoneDto(dto);
}
