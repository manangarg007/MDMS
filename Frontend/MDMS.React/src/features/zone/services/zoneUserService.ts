import {
  createCustomer as createBackendCustomer,
  getCustomerById as fetchBackendCustomerById,
  getCustomers as fetchBackendCustomers,
  setCustomerStatus as setBackendCustomerStatus,
  updateCustomer as updateBackendCustomer,
} from '../../../services/api/customersApi';
import type { CustomerDto } from '../../../services/api/contracts';
import { mapBackendMeterToMeter } from '../../../services/api/metersApi';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { User, UserStatus } from '../../../shared/types';
import type {
  UpdateZoneUserInput,
  ZoneUserDetails,
  ZoneUsersQuery,
} from '../types';

function mapCustomerToUser(dto: CustomerDto): User {
  return {
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: 'end-user',
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    meterCount: dto.meterCount,
    status: dto.status.toLowerCase() as UserStatus,
    createdAt: dto.createdAtUtc,
    deactivatedAt: null,
  };
}

function toBackendUserStatus(status?: string): CustomerDto['status'] | undefined {
  if (!status) return undefined;
  return status.toLowerCase() === 'deactivated' ? 'Deactivated' : 'Active';
}

export async function getZoneUsersPage(
  query: ZoneUsersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<User>> {
  const result = await fetchBackendCustomers(
    {
      zoneId: query.zoneId,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy,
      sortDirection: query.sortOrder,
      search: query.search,
      status: toBackendUserStatus(query.status),
    },
    signal,
  );

  return {
    data: result.items.map(mapCustomerToUser),
    total: result.totalCount,
  };
}

export async function getZoneUserById(
  userId: string,
  signal?: AbortSignal,
): Promise<User> {
  const details = await fetchBackendCustomerById(userId, signal);
  if (!details) {
    throw new Error(`Customer '${userId}' was not found.`);
  }
  return {
    id: details.id,
    name: details.name,
    email: details.email,
    phone: details.phone ?? undefined,
    role: 'end-user',
    zoneId: details.zoneId ?? undefined,
    zoneName: details.zoneName ?? undefined,
    meterCount: details.meters.length,
    status: details.status.toLowerCase() as UserStatus,
    createdAt: details.createdAtUtc,
    deactivatedAt: null,
  };
}

export async function getZoneUserDetails(
  userId: string,
  signal?: AbortSignal,
): Promise<ZoneUserDetails> {
  const details = await fetchBackendCustomerById(userId, signal);
  if (!details) {
    throw new Error(`Customer '${userId}' was not found.`);
  }

  return {
    user: {
      id: details.id,
      name: details.name,
      email: details.email,
      phone: details.phone ?? undefined,
      role: 'end-user',
      zoneId: details.zoneId ?? undefined,
      zoneName: details.zoneName ?? undefined,
      meterCount: details.meters.length,
      status: details.status.toLowerCase() as UserStatus,
      createdAt: details.createdAtUtc,
      deactivatedAt: null,
    },
    meters: details.meters.map(mapBackendMeterToMeter),
  };
}

export async function updateZoneUser(
  userId: string,
  payload: UpdateZoneUserInput,
): Promise<User> {
  const existing = await getZoneUserById(userId);
  const updated = await updateBackendCustomer(userId, {
    name: payload.name ?? existing.name,
    email: payload.email ?? existing.email,
    phone: payload.phone ?? existing.phone ?? null,
  });
  return mapCustomerToUser(updated);
}

export async function updateZoneUserStatus(
  userId: string,
  status: UserStatus,
): Promise<User> {
  const updated = await setBackendCustomerStatus(
    userId,
    status === 'deactivated' ? 'Deactivated' : 'Active',
  );
  return mapCustomerToUser(updated);
}

export interface CreateZoneCustomerInput {
  name: string;
  email: string;
  phone?: string;
  zoneId: string;
  zoneName?: string;
  temporaryPassword?: string;
}

export async function createZoneCustomer(
  payload: CreateZoneCustomerInput,
): Promise<User> {
  const created = await createBackendCustomer({
    name: payload.name.trim(),
    email: payload.email.trim(),
    phone: payload.phone?.trim() || null,
  });
  return mapCustomerToUser(created);
}
