import http from '../../../services/http';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { User, UserRole, UserStatus } from '../../../shared/types';
import type { EnterpriseUsersQuery, UpdateEnterpriseUserInput } from '../types';

const USER_SEARCH_FIELDS = ['id', 'name', 'email', 'phone', 'zoneName'];

export async function getEnterpriseUsersPage(
  query: EnterpriseUsersQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<User>> {
  return fetchJsonServerPage<User>(
    '/users',
    {
      page: query.page ?? 1,
      limit: query.limit ?? 10,
      sortBy: query.sortBy,
      sortOrder: query.sortOrder,
      search: query.search,
      filters: {
        role: query.role,
        zoneId: query.zoneId,
        status: query.status,
      },
    },
    signal,
    {
      searchFields: USER_SEARCH_FIELDS,
    },
  );
}

export async function getEnterpriseUserById(
  userId: string,
  signal?: AbortSignal,
): Promise<User> {
  const response = await http.get<User>(`/users/${encodeURIComponent(userId)}`, {
    signal,
  });
  return response.data;
}

export async function updateEnterpriseUser(
  userId: string,
  payload: UpdateEnterpriseUserInput,
): Promise<User> {
  const response = await http.patch<User>(
    `/users/${encodeURIComponent(userId)}`,
    payload,
  );
  return response.data;
}

export async function updateEnterpriseUserRole(
  userId: string,
  role: UserRole,
  zoneId?: string,
  zoneName?: string,
): Promise<User> {
  return updateEnterpriseUser(userId, {
    role,
    ...(zoneId !== undefined ? { zoneId } : {}),
    ...(zoneName !== undefined ? { zoneName } : {}),
  });
}

export async function updateEnterpriseUserStatus(
  userId: string,
  status: UserStatus,
): Promise<User> {
  return updateEnterpriseUser(userId, { status });
}
