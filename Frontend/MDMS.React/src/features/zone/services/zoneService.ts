import { backendHttp } from '../../../services/http';
import { getMeters as getBackendMeters } from '../../../services/api/metersApi';
import type { MeterDto, PagedResultDto } from '../../../services/api/contracts';
import type {
  Meter,
  MeterStatus,
  TariffCategory,
  User,
  UserRole,
  UserStatus,
} from '../../../shared/types';

interface BackendUserDto {
  id: string;
  code: string;
  name: string;
  email: string;
  phone?: string | null;
  role: string;
  status: string;
  zoneId?: string | null;
  zoneName?: string | null;
  meterCount: number;
  createdAtUtc: string;
  deactivatedAtUtc?: string | null;
}

function mapMeterStatus(status: string): MeterStatus {
  switch (status.toLowerCase()) {
    case 'deactivated':
      return 'deactivated';
    case 'maintenance':
      return 'maintenance';
    default:
      return 'active';
  }
}

function mapTariffCategory(category: string): TariffCategory {
  switch (category.toLowerCase()) {
    case 'commercial':
      return 'commercial';
    case 'industrial':
      return 'industrial';
    default:
      return 'residential';
  }
}

function mapMeter(dto: MeterDto): Meter {
  return {
    id: dto.id,
    meterCode: dto.code,
    meterNumber: dto.meterNumber,
    ownerId: dto.ownerId,
    ownerName: dto.ownerName,
    zoneId: dto.zoneId,
    zoneName: dto.zoneName,
    address: dto.address,
    status: mapMeterStatus(dto.status),
    lastReading: dto.lastReading,
    lastReadingAt: dto.lastReadingAtUtc ?? undefined,
    installedDate: dto.installedDate,
    tariffCategory: mapTariffCategory(dto.tariffCategory),
  };
}

function mapRole(role: string): UserRole {
  switch (role) {
    case 'EnterpriseAdmin':
    case 'enterprise':
      return 'enterprise';
    case 'ZoneAdmin':
    case 'zone':
      return 'zone';
    default:
      return 'end-user';
  }
}

function mapUserStatus(status: string): UserStatus {
  return status.toLowerCase() === 'deactivated' ? 'deactivated' : 'active';
}

function mapUser(dto: BackendUserDto): User {
  return {
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: mapRole(dto.role),
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    meterCount: dto.meterCount,
    status: mapUserStatus(dto.status),
    createdAt: dto.createdAtUtc,
    deactivatedAt: dto.deactivatedAtUtc ?? null,
  };
}

export async function getZoneMeters(zoneId?: string): Promise<Meter[]> {
  const result = await getBackendMeters({ zoneId, page: 1, pageSize: 100 });
  return result.items.map(mapMeter);
}

export async function getZoneUsers(zoneId?: string): Promise<User[]> {
  const response = await backendHttp.get<PagedResultDto<BackendUserDto>>('/api/users', {
    params: { zoneId, page: 1, pageSize: 100 },
  });
  return response.data.items.map(mapUser);
}
