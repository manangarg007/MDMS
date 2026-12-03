import {
  getMeterById as getBackendMeterById,
  getMeterReadings as getBackendMeterReadings,
} from '../../../services/api/metersApi';
import type { MeterDto, MeterReadingDto } from '../../../services/api/contracts';
import type { Meter, MeterReading, MeterStatus, PaginatedResult, TariffCategory } from '../../../shared/types';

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

function mapReading(dto: MeterReadingDto): MeterReading {
  return {
    id: dto.id,
    meterId: dto.meterId,
    timestamp: dto.readingTimestampUtc,
    reading: dto.readingValue,
    consumption: dto.consumption,
    notes: dto.notes ?? undefined,
  };
}

export interface GetReadingsParams {
  meterId: string;
  from?: string;
  to?: string;
  page: number;
  limit: number;
}

export async function getMeterById(id: string): Promise<Meter> {
  const meter = await getBackendMeterById(id);
  if (!meter) {
    throw new Error(`Meter '${id}' was not found.`);
  }
  return mapMeter(meter);
}

export async function getReadings({
  meterId,
  from,
  to,
  page,
  limit,
}: GetReadingsParams): Promise<PaginatedResult<MeterReading>> {
  const result = await getBackendMeterReadings(meterId, {
    fromUtc: from,
    toUtc: to,
    page,
    pageSize: limit,
  });

  return {
    items: result.items.map(mapReading),
    total: result.totalCount,
    page: result.page,
    limit: result.pageSize,
  };
}
