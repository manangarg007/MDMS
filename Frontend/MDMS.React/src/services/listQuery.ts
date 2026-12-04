import type { Meter, MeterReading, User, UserRole, Zone } from '../shared/types';
import { getAlerts, mapAlertDto } from './api/alertsApi';
import { getBills, mapBillDto } from './api/billsApi';
import type { MeterDto, MeterReadingDto, PagedResultDto, UserDto, ZoneDto } from './api/contracts';
import { getMeters } from './api/metersApi';
import { getUsers } from './api/usersApi';
import { getZones } from './api/zonesApi';

export async function collectPages<T>(
  load: (page: number, pageSize: number) => Promise<PagedResultDto<T>>,
): Promise<T[]> {
  const items: T[] = [];
  let page = 1;
  while (true) {
    const result = await load(page, 100);
    items.push(...result.items);
    if (page >= result.totalPages || result.items.length === 0) return items;
    page += 1;
  }
}

export function mapMeterDto(dto: MeterDto): Meter {
  return {
    ...dto,
    meterCode: dto.code,
    status: dto.status.toLowerCase() as Meter['status'],
    tariffCategory: dto.tariffCategory.toLowerCase() as Meter['tariffCategory'],
    lastReadingAt: dto.lastReadingAtUtc ?? undefined,
  };
}

export function mapMeterReadingDto(dto: MeterReadingDto): MeterReading {
  return {
    id: dto.id,
    meterId: dto.meterId,
    timestamp: new Date(dto.readingTimestampUtc).toISOString(),
    reading: dto.readingValue,
    consumption: dto.consumption,
    notes: dto.notes ?? undefined,
  };
}

export function mapZoneDto(dto: ZoneDto): Zone {
  return {
    ...dto,
    latitude: dto.latitude ?? undefined,
    longitude: dto.longitude ?? undefined,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
  };
}

export const API_ROLES = {
  'end-user': 'EndUser',
  zone: 'ZoneAdmin',
  enterprise: 'EnterpriseAdmin',
} as const satisfies Record<UserRole, string>;

export function mapUserDto(dto: UserDto): User {
  return {
    ...dto,
    role: dto.role === 'EnterpriseAdmin' ? 'enterprise' : dto.role === 'ZoneAdmin' ? 'zone' : 'end-user',
    phone: dto.phone ?? undefined,
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
    createdAt: dto.createdAtUtc,
    deactivatedAt: dto.deactivatedAtUtc,
  };
}

export async function getAllMeters(params?: Parameters<typeof getMeters>[0], signal?: AbortSignal) {
  const items = await collectPages((page, pageSize) => getMeters({ ...params, page, pageSize }, signal));
  return items.map(mapMeterDto);
}

export async function getAllZones(params?: Parameters<typeof getZones>[0], signal?: AbortSignal) {
  const items = await collectPages((page, pageSize) => getZones({ ...params, page, pageSize }, signal));
  return items.map(mapZoneDto);
}

export async function getAllUsers(params?: Parameters<typeof getUsers>[0], signal?: AbortSignal) {
  const items = await collectPages((page, pageSize) => getUsers({ ...params, page, pageSize }, signal));
  return items.map(mapUserDto);
}

export async function getAllAlerts(params?: Parameters<typeof getAlerts>[0], signal?: AbortSignal) {
  const items = await collectPages((page, pageSize) => getAlerts({ ...params, page, pageSize }, signal));
  return items.map(mapAlertDto);
}

export async function getAllBills(params?: Parameters<typeof getBills>[0], signal?: AbortSignal) {
  const items = await collectPages((page, pageSize) => getBills({ ...params, page, pageSize }, signal));
  return items.map(mapBillDto);
}
