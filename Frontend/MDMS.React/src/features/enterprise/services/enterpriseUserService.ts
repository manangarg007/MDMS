import http, { backendHttp } from '../../../services/http';
import type { PagedResultDto } from '../../../services/api/contracts';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { User, UserRole, UserStatus } from '../../../shared/types';
import type { EnterpriseUsersQuery, UpdateEnterpriseUserInput } from '../types';

interface BackendUserDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly email: string;
  readonly phone: string | null;
  readonly role: string;
  readonly status: string;
  readonly zoneId: string | null;
  readonly zoneName: string | null;
  readonly meterCount: number;
  readonly createdAtUtc: string;
  readonly deactivatedAtUtc: string | null;
}

interface BackendEnterpriseDashboardDto {
  readonly userBreakdown: {
    readonly year: number;
    readonly activeUsers: number;
    readonly deactivatedUsers: number;
  };
}

function mapRole(role: string): UserRole {
  switch (role.toLowerCase()) {
    case 'zoneadmin': return 'zone';
    case 'enterpriseadmin': return 'enterprise';
    default: return 'end-user';
  }
}

function toBackendRole(role?: string): string | undefined {
  if (!role) return undefined;
  switch (role.toLowerCase()) {
    case 'end-user': return 'EndUser';
    case 'zone-admin':
    case 'zone': return 'ZoneAdmin';
    case 'enterprise-admin':
    case 'enterprise': return 'EnterpriseAdmin';
    default: return role;
  }
}

function mapUser(dto: BackendUserDto): User {
  return {
    id: dto.id,
    code: dto.code,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: mapRole(dto.role),
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    meterCount: dto.meterCount,
    status: dto.status.toLowerCase() as UserStatus,
    createdAt: dto.createdAtUtc,
    deactivatedAt: dto.deactivatedAtUtc,
  };
}

export async function getEnterpriseUsersPage(
  query: EnterpriseUsersQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<User>> {
  const status = query.status
    ? (query.status.toLowerCase() === 'deactivated' ? 'Deactivated' : 'Active')
    : undefined;

  if (query.roleGroup === 'admins') {
    const [zoneAdmins, enterpriseAdmins] = await Promise.all([
      backendHttp.get<PagedResultDto<BackendUserDto>>('/api/users', {
        params: {
          role: 'ZoneAdmin',
          zoneId: query.zoneId || undefined,
          status,
          search: query.search || undefined,
          page: 1,
          pageSize: 100,
          sortBy: query.sortBy,
          sortDirection: query.sortOrder,
        },
        signal,
      }),
      backendHttp.get<PagedResultDto<BackendUserDto>>('/api/users', {
        params: {
          role: 'EnterpriseAdmin',
          zoneId: query.zoneId || undefined,
          status,
          search: query.search || undefined,
          page: 1,
          pageSize: 100,
          sortBy: query.sortBy,
          sortDirection: query.sortOrder,
        },
        signal,
      }),
    ]);

    const combined = [
      ...zoneAdmins.data.items.map(mapUser),
      ...enterpriseAdmins.data.items.map(mapUser),
    ];
    const page = Math.max(1, Math.trunc(query.page ?? 1));
    const limit = Math.max(1, Math.trunc(query.limit ?? 10));
    return {
      data: combined.slice((page - 1) * limit, page * limit),
      total: zoneAdmins.data.totalCount + enterpriseAdmins.data.totalCount,
    };
  }

  const response = await backendHttp.get<PagedResultDto<BackendUserDto>>('/api/users', {
    params: {
      role: query.roleGroup === 'consumers' ? 'EndUser' : toBackendRole(query.role),
      zoneId: query.zoneId || undefined,
      status,
      search: query.search || undefined,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy,
      sortDirection: query.sortOrder,
    },
    signal,
  });

  return {
    data: response.data.items.map(mapUser),
    total: response.data.totalCount,
  };
}

export interface EnterpriseUserStatusCounts {
  active: number;
  deactivated: number;
}

export async function getEnterpriseUserStatusCounts(
  year: number,
  signal?: AbortSignal,
): Promise<EnterpriseUserStatusCounts> {
  const response = await backendHttp.get<BackendEnterpriseDashboardDto>('/api/dashboard/enterprise', {
    params: { year },
    signal,
  });
  return {
    active: response.data.userBreakdown.activeUsers,
    deactivated: response.data.userBreakdown.deactivatedUsers,
  };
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
