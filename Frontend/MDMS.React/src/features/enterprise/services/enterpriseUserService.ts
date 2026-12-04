import { getEnterpriseDashboard } from '../../../services/api/dashboardApi';
import type { UserQueryParams } from '../../../services/api/contracts';
import { getUsers } from '../../../services/api/usersApi';
import { API_ROLES, getAllUsers, mapUserDto } from '../../../services/listQuery';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { User } from '../../../shared/types';
import type { EnterpriseUsersQuery } from '../types';

export async function getEnterpriseUsersPage(
  query: EnterpriseUsersQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<User>> {
  const page = query.page ?? 1;
  const pageSize = Math.min(query.limit ?? 10, 100);
  const role = query.roleGroup === 'consumers' ? 'end-user' : query.role;
  const params: UserQueryParams = {
    page, pageSize,
    sortBy: query.sortBy === 'id' ? 'code' : query.sortBy,
    sortDirection: query.sortOrder,
    search: query.search?.trim() || undefined,
    role: role ? API_ROLES[role] : undefined,
    zoneId: query.zoneId,
    status: query.status === 'deactivated' ? 'Deactivated' : query.status === 'active' ? 'Active' : undefined,
  };

  if (query.roleGroup === 'admins') {
    const admins = (await getAllUsers({ ...params, role: undefined }, signal))
      .filter((user) => user.role !== 'end-user');
    const offset = (page - 1) * pageSize;
    return { data: admins.slice(offset, offset + pageSize), total: admins.length };
  }

  const result = await getUsers(params, signal);
  return { data: result.items.map(mapUserDto), total: result.totalCount };
}

export async function getEnterpriseUserStatusCounts(year: number, signal?: AbortSignal) {
  const { userBreakdown } = await getEnterpriseDashboard('month', signal, year);
  return { active: userBreakdown.activeUsers, deactivated: userBreakdown.deactivatedUsers };
}
