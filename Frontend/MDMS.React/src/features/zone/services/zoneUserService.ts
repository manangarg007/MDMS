import {
  createCustomer,
  getCustomerById,
  getCustomers,
  setCustomerStatus,
} from '../../../services/api/customersApi';
import type { CreateCustomerRequest, CustomerDto } from '../../../services/api/contracts';
import type { JsonServerPage, JsonServerTableQuery } from '../../../services/tableQuery';
import type { Meter, User, UserStatus } from '../../../shared/types';
import type { ZoneUserDetails } from '../types';

const CUSTOMER_SORT_FIELDS = ['code', 'name', 'email', 'meterCount', 'status', 'createdAt'];

function mapCustomer(dto: CustomerDto): User {
  return {
    id: dto.id,
    code: dto.code,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: 'end-user',
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    meterCount: dto.meterCount,
    createdAt: dto.createdAtUtc,
  };
}

export async function getZoneUsersPage(
  query: JsonServerTableQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<User>> {
  const status = query.filters?.status;
  const sortField = query.sortBy === 'id' ? 'code' : query.sortBy;
  const result = await getCustomers({
    page: query.page,
    pageSize: query.limit,
    sortBy: CUSTOMER_SORT_FIELDS.find((field) => field === sortField) ?? 'name',
    sortDirection: query.sortOrder,
    search: query.search?.trim() || undefined,
    status: status === 'active' ? 'Active' : status === 'deactivated' ? 'Deactivated' : undefined,
  }, signal);

  return { data: result.items.map(mapCustomer), total: result.totalCount };
}

export async function getZoneUserById(userId: string, signal?: AbortSignal): Promise<User> {
  return (await getZoneUserDetails(userId, signal)).user;
}

export async function getZoneUserDetails(userId: string, signal?: AbortSignal): Promise<ZoneUserDetails> {
  const customer = await getCustomerById(userId, signal);
  if (!customer) throw new Error('Customer was not found.');

  return {
    user: mapCustomer({ ...customer, meterCount: customer.meters.length }),
    meters: customer.meters.map((meter): Meter => ({
      id: meter.id,
      meterCode: meter.code,
      meterNumber: meter.meterNumber,
      ownerId: meter.ownerId,
      ownerName: meter.ownerName,
      zoneId: meter.zoneId,
      zoneName: meter.zoneName,
      address: meter.address,
      status: meter.status.toLowerCase() as Meter['status'],
      lastReading: meter.lastReading,
      lastReadingAt: meter.lastReadingAtUtc ?? undefined,
      installedDate: meter.installedDate,
      tariffCategory: meter.tariffCategory.toLowerCase() as Meter['tariffCategory'],
    })),
  };
}

export async function updateZoneUserStatus(userId: string, status: UserStatus): Promise<User> {
  const updated = await setCustomerStatus(userId, status === 'active' ? 'Active' : 'Deactivated');
  return mapCustomer(updated);
}

export type CreateZoneCustomerInput = CreateCustomerRequest;

export async function createZoneCustomer(payload: CreateZoneCustomerInput): Promise<User> {
  const created = await createCustomer(payload);
  return mapCustomer(created);
}
