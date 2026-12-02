import http from '../../../services/http';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { User } from '../../../shared/types';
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
        role: query.roleGroup === 'consumers' ? 'end-user' : query.roleGroup === 'admins' ? undefined : query.role,
        zoneId: query.zoneId,
        status: query.status,
      },
    },
    signal,
    {
      searchFields: USER_SEARCH_FIELDS,
      where: query.roleGroup === 'admins' ? { role: { ne: 'end-user' } } : undefined,
    },
  );
}

export interface EnterpriseUserStatusCounts {
  active: number;
  deactivated: number;
}

export async function getEnterpriseUserStatusCounts(
  year: number,
  signal?: AbortSignal,
): Promise<EnterpriseUserStatusCounts> {
  const response = await http.get<User[]>('/users', {
    signal,
  });
  const counts: EnterpriseUserStatusCounts = { active: 0, deactivated: 0 };
  for (const user of response.data) {
    const createdYear = user.createdAt ? new Date(user.createdAt).getUTCFullYear() : undefined;
    const deactivatedYear = user.deactivatedAt
      ? new Date(user.deactivatedAt).getUTCFullYear()
      : createdYear;

    if (user.status === 'active' && createdYear === year) counts.active += 1;
    if (user.status === 'deactivated' && deactivatedYear === year) counts.deactivated += 1;
  }
  return counts;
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
