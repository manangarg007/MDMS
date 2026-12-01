import http from '../../../services/http';
import type { EnterpriseSettings, User } from '../../../shared/types';
import type {
  UpdateEnterpriseAdminProfileInput,
  UpdateEnterpriseSettingsInput,
} from '../types';

const ENTERPRISE_SETTINGS_ID = 'enterprise';
const DEFAULT_ENTERPRISE_ADMIN_ID = 'E01';
export const ENTERPRISE_SETTINGS_UPDATED_EVENT = 'mdms:enterprise-settings-updated';

export async function getEnterpriseSettings(
  signal?: AbortSignal,
): Promise<EnterpriseSettings> {
  const response = await http.get<EnterpriseSettings>(
    `/settings/${ENTERPRISE_SETTINGS_ID}`,
    { signal },
  );
  return response.data;
}

export async function updateEnterpriseSettings(
  payload: UpdateEnterpriseSettingsInput,
): Promise<EnterpriseSettings> {
  const response = await http.patch<EnterpriseSettings>(
    `/settings/${ENTERPRISE_SETTINGS_ID}`,
    payload,
  );
  window.dispatchEvent(new Event(ENTERPRISE_SETTINGS_UPDATED_EVENT));
  return response.data;
}

export async function getEnterpriseAdminProfile(
  userId: string = DEFAULT_ENTERPRISE_ADMIN_ID,
  signal?: AbortSignal,
): Promise<User> {
  const response = await http.get<User>(`/users/${encodeURIComponent(userId)}`, {
    signal,
  });
  return response.data;
}

export async function updateEnterpriseAdminProfile(
  userId: string,
  payload: UpdateEnterpriseAdminProfileInput,
): Promise<User> {
  const response = await http.patch<User>(
    `/users/${encodeURIComponent(userId)}`,
    payload,
  );
  return response.data;
}
