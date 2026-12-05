import { getCustomers as fetchCustomers } from '../../../services/api/customersApi';
import {
  createMeter,
  getMeters,
  setMeterStatus,
  updateMeter,
} from '../../../services/api/metersApi';
import type {
  CustomerDto,
  MeterDto,
  MeterStatus as ApiMeterStatus,
  TariffCategory as ApiTariffCategory,
} from '../../../services/api/contracts';
import type { ApiPage } from '../../../services/apiTableQuery';
import type { Meter, MeterStatus, TariffCategory, User } from '../../../shared/types';

export type MeterActivationStatus = Extract<Meter['status'], 'active' | 'deactivated'>;

export interface MeterInput {
  meterNumber: string;
  ownerId: string;
  address?: string;
  installedDate: string;
  tariffCategory: TariffCategory;
  lastReading: number;
}

export type MeterUpdateInput = Partial<MeterInput> & { concurrencyToken?: string };

export interface MeterListQuery {
  page: number;
  limit: number;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
  search?: string;
  filters?: Record<string, string | number | boolean | undefined>;
}

const TO_API_TARIFF: Record<TariffCategory, ApiTariffCategory> = {
  residential: 'Residential',
  commercial: 'Commercial',
  industrial: 'Industrial',
};

const TO_API_STATUS: Record<MeterActivationStatus, ApiMeterStatus> = {
  active: 'Active',
  deactivated: 'Deactivated',
};

function toMeterStatus(status: ApiMeterStatus): MeterStatus {
  const lower = status.toLowerCase();
  if (lower === 'deactivated' || lower === 'maintenance') return lower;
  return 'active';
}

function toTariffCategory(category: ApiTariffCategory): TariffCategory {
  const lower = category.toLowerCase();
  if (lower === 'commercial' || lower === 'industrial') return lower;
  return 'residential';
}

function mapMeterDto(dto: MeterDto): Meter {
  return {
    id: dto.id,
    meterCode: dto.code,
    meterNumber: dto.meterNumber,
    ownerId: dto.ownerId,
    ownerName: dto.ownerName,
    zoneId: dto.zoneId,
    zoneName: dto.zoneName,
    address: dto.address,
    status: toMeterStatus(dto.status),
    lastReading: dto.lastReading,
    lastReadingAt: dto.lastReadingAtUtc ?? undefined,
    installedDate: dto.installedDate,
    tariffCategory: toTariffCategory(dto.tariffCategory),
    concurrencyToken: dto.concurrencyToken,
  };
}

function mapCustomerDto(dto: CustomerDto, fallbackZoneId: string): User {
  return {
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: 'end-user',
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
    zoneId: dto.zoneId ?? fallbackZoneId,
    zoneName: dto.zoneName ?? undefined,
    createdAt: dto.createdAtUtc,
  };
}

function toOptionalApiStatus(value: string | number | boolean | undefined): ApiMeterStatus | undefined {
  if (typeof value !== 'string') return undefined;
  const lower = value.trim().toLowerCase();
  if (lower === 'active') return 'Active';
  if (lower === 'deactivated' || lower === 'inactive') return 'Deactivated';
  if (lower === 'maintenance') return 'Maintenance';
  return undefined;
}

export const meterService = {
  async getPage(sessionZoneId: string, query: MeterListQuery, signal?: AbortSignal): Promise<ApiPage<Meter>> {
    const result = await getMeters(
      {
        zoneId: sessionZoneId || undefined,
        ownerId: typeof query.filters?.ownerId === 'string' ? query.filters.ownerId : undefined,
        page: query.page,
        pageSize: query.limit,
        search: query.search?.trim() || undefined,
        status: toOptionalApiStatus(query.filters?.status),
        sortBy: query.sortBy,
        sortDirection: query.sortOrder,
      },
      signal,
    );
    return {
      data: result.items.map(mapMeterDto),
      total: result.totalCount,
    };
  },

  async getCustomers(sessionZoneId: string, signal?: AbortSignal): Promise<User[]> {
    const result = await fetchCustomers(
      {
        zoneId: sessionZoneId || undefined,
        page: 1,
        pageSize: 100,
      },
      signal,
    );
    return result.items.map((item) => mapCustomerDto(item, sessionZoneId));
  },

  async create(sessionZoneId: string, _actorId: string, rawInput: MeterInput): Promise<Meter> {
    const created = await createMeter({
      meterNumber: rawInput.meterNumber.trim(),
      ownerId: rawInput.ownerId.trim(),
      zoneId: sessionZoneId || null,
      address: rawInput.address?.trim() ?? '',
      installedDate: rawInput.installedDate,
      tariffCategory: TO_API_TARIFF[rawInput.tariffCategory],
      lastReading: rawInput.lastReading,
      status: 'Active',
    });
    return mapMeterDto(created);
  },

  async update(sessionZoneId: string, _actorId: string, meterId: string, rawInput: MeterUpdateInput): Promise<Meter> {
    const updated = await updateMeter(meterId, {
      meterNumber: rawInput.meterNumber?.trim() ?? '',
      ownerId: rawInput.ownerId?.trim() ?? '',
      zoneId: sessionZoneId || null,
      address: rawInput.address?.trim() ?? '',
      installedDate: rawInput.installedDate ?? '',
      tariffCategory: TO_API_TARIFF[rawInput.tariffCategory ?? 'residential'],
      lastReading: rawInput.lastReading ?? 0,
      concurrencyToken: rawInput.concurrencyToken,
    });
    return mapMeterDto(updated);
  },

  async setStatus(
    _sessionZoneId: string,
    _actorId: string,
    meterId: string,
    status: MeterActivationStatus,
    concurrencyToken?: string,
  ): Promise<Meter> {
    const updated = await setMeterStatus(meterId, {
      status: TO_API_STATUS[status],
      concurrencyToken,
    });
    return mapMeterDto(updated);
  },
};

export default meterService;
