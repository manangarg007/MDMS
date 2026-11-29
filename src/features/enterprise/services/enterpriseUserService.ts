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
    params: {
      'createdAt:gte': `${year}-01-01T00:00:00.000Z`,
      'createdAt:lt': `${year + 1}-01-01T00:00:00.000Z`,
    },
    signal,
  });
  return response.data.reduce<EnterpriseUserStatusCounts>(
    (counts, user) => {
      if (user.status === 'active') counts.active += 1;
      else counts.deactivated += 1;
      return counts;
    },
    { active: 0, deactivated: 0 },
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
