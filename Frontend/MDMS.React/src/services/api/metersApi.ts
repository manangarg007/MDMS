import type { Meter, MeterReading, MeterStatus, TariffCategory } from "../../shared/types";
import { getJson, getJsonOrNull, patchJson, postJson, putJson } from "../http";
import type {
  CreateMeterRequest,
  MeterDetailsDto,
  MeterDto,
  MeterQueryParams,
  MeterReadingDto,
  MeterReadingQueryParams,
  PagedResultDto,
  SetMeterStatusRequest,
  UpdateMeterRequest,
} from "./contracts";

export function mapBackendMeterToMeter(dto: MeterDto): Meter {
  return {
    id: dto.id,
    meterCode: dto.code,
    meterNumber: dto.meterNumber,
    ownerId: dto.ownerId,
    ownerName: dto.ownerName,
    zoneId: dto.zoneId,
    zoneName: dto.zoneName,
    address: dto.address,
    status: dto.status.toLowerCase() as MeterStatus,
    lastReading: dto.lastReading,
    lastReadingAt: dto.lastReadingAtUtc ?? '',
    installedDate: dto.installedDate,
    tariffCategory: dto.tariffCategory.toLowerCase() as TariffCategory,
  };
}

export function mapBackendMeterReadingToMeterReading(dto: MeterReadingDto): MeterReading {
  return {
    id: dto.id,
    meterId: dto.meterId,
    timestamp: dto.readingTimestampUtc,
    reading: dto.readingValue,
    consumption: dto.consumption,
    notes: dto.notes ?? undefined,
  };
}

export function toBackendMeterStatus(status?: string): MeterDto['status'] | undefined {
  if (!status) return undefined;
  switch (status.toLowerCase()) {
    case 'active': return 'Active';
    case 'deactivated':
    case 'inactive': return 'Deactivated';
    case 'maintenance': return 'Maintenance';
    default: return undefined;
  }
}

export function toBackendTariffCategory(category?: string): MeterDto['tariffCategory'] | undefined {
  if (!category) return undefined;
  switch (category.toLowerCase()) {
    case 'residential': return 'Residential';
    case 'commercial': return 'Commercial';
    case 'industrial': return 'Industrial';
    default: return undefined;
  }
}

export function getMeters(
  params?: MeterQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<MeterDto>> {
  return getJson<PagedResultDto<MeterDto>>("/api/meters", { params, signal });
}

export function getMeterById(
  id: string,
  signal?: AbortSignal,
): Promise<MeterDetailsDto | null> {
  return getJsonOrNull<MeterDetailsDto>(
    `/api/meters/${encodeURIComponent(id)}`,
    { signal },
  );
}

export function getMeterReadings(
  meterId: string,
  params?: MeterReadingQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<MeterReadingDto>> {
  return getJson<PagedResultDto<MeterReadingDto>>(
    `/api/meters/${encodeURIComponent(meterId)}/readings`,
    { params, signal },
  );
}

export function createMeter(
  request: CreateMeterRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return postJson<MeterDto, CreateMeterRequest>("/api/meters", request, { signal });
}

export function updateMeter(
  id: string,
  request: UpdateMeterRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return putJson<MeterDto, UpdateMeterRequest>(
    `/api/meters/${encodeURIComponent(id)}`,
    request,
    { signal },
  );
}

export function setMeterStatus(
  id: string,
  request: SetMeterStatusRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return patchJson<MeterDto, SetMeterStatusRequest>(
    `/api/meters/${encodeURIComponent(id)}/status`,
    request,
    { signal },
  );
}
