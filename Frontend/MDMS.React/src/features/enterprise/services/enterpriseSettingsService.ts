import http, { backendHttp } from '../../../services/http';
import type { EnterpriseSettings, User, UserRole, UserStatus } from '../../../shared/types';
import type {
  UpdateEnterpriseAdminProfileInput,
  UpdateEnterpriseSettingsInput,
} from '../types';

const ENTERPRISE_SETTINGS_ID = 'enterprise';
const DEFAULT_ENTERPRISE_ADMIN_ID = 'E01';
export const ENTERPRISE_SETTINGS_UPDATED_EVENT = 'mdms:enterprise-settings-updated';

interface BackendUserProfileDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly role: string;
  readonly zoneName: string | null;
}

function mapRole(role: string): UserRole {
  switch (role.toLowerCase()) {
    case 'zoneadmin': return 'zone';
    case 'enterpriseadmin': return 'enterprise';
    default: return 'end-user';
  }
}

export async function getEnterpriseSettings(
  signal?: AbortSignal,
): Promise<EnterpriseSettings> {
  const response = await backendHttp.get<EnterpriseSettings>(
    '/api/settings/enterprise',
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
  const response = await backendHttp.get<BackendUserProfileDto>(
    `/api/settings/users/${encodeURIComponent(userId)}/profile`,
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
    meterCount: 0,
    status: 'active' as UserStatus,
    createdAt: '',
    deactivatedAt: null,
  };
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
