import http from '../../../services/http';
import {
  getMeterById as fetchBackendMeterById,
  getMeterReadings as fetchBackendMeterReadings,
  getMeters as fetchBackendMeters,
  mapBackendMeterReadingToMeterReading,
  mapBackendMeterToMeter,
  toBackendMeterStatus,
  toBackendTariffCategory,
} from '../../../services/api/metersApi';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { Meter, MeterReading, MeterStatus } from '../../../shared/types';
import type {
  CreateZoneMeterInput,
  UpdateZoneMeterInput,
  ZoneMetersQuery,
} from '../types';
import { getZoneAlertsPage } from './zoneAlertService';

const TAMPER_ALERT_SEARCH = 'tamper';
const MAX_ZONE_TAMPER_ROWS = 100;

async function getTamperedMetersPage(
  query: ZoneMetersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  const [metersPage, alertsPage] = await Promise.all([
    getZoneMetersPage({ ...query, page: 1, limit: MAX_ZONE_TAMPER_ROWS, status: undefined }, signal),
    getZoneAlertsPage({
      zoneId: query.zoneId,
      page: 1,
      limit: MAX_ZONE_TAMPER_ROWS,
      search: TAMPER_ALERT_SEARCH,
    }, signal),
  ]);
  const tamperedMeterIds = new Set(
    alertsPage.data.flatMap((alert) => alert.meterId ? [alert.meterId] : []),
  );
  const matches = metersPage.data.filter((meter) => tamperedMeterIds.has(meter.id));
  const page = Math.max(1, Math.trunc(query.page ?? 1));
  const limit = Math.max(1, Math.trunc(query.limit ?? 10));
  const start = (page - 1) * limit;

  return {
    data: matches.slice(start, start + limit),
    total: matches.length,
  };
}

export async function getZoneMetersPage(
  query: ZoneMetersQuery,
  signal?: AbortSignal,
): Promise<JsonServerPage<Meter>> {
  if (query.status === 'tampered') {
    return getTamperedMetersPage(query, signal);
  }

  const result = await fetchBackendMeters(
    {
      zoneId: query.zoneId,
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy,
      sortDirection: query.sortOrder,
      search: query.search,
      status: toBackendMeterStatus(query.status),
      tariffCategory: toBackendTariffCategory(query.tariffCategory),
    },
    signal,
  );

  return {
    data: result.items.map(mapBackendMeterToMeter),
    total: result.totalCount,
  };
}

export async function getZoneMeterById(
  meterId: string,
  signal?: AbortSignal,
): Promise<Meter> {
  const dto = await fetchBackendMeterById(meterId, signal);
  if (!dto) {
    throw new Error(`Meter '${meterId}' was not found.`);
  }
  return mapBackendMeterToMeter(dto);
}

export async function getZoneMeterReadings(
  meterId: string,
  limit = 20,
  signal?: AbortSignal,
): Promise<MeterReading[]> {
  const result = await fetchBackendMeterReadings(
    meterId,
    { page: 1, pageSize: limit },
    signal,
  );
  return result.items.map(mapBackendMeterReadingToMeterReading);
}

export async function createMeter(payload: CreateZoneMeterInput): Promise<Meter> {
  const sequence = await http.get<{ value: number }>('/meterIdCounter');
  const existingMeters = await http.get<Array<Pick<Meter, 'id' | 'meterCode' | 'meterNumber'>>>('/meters', {
    params: {},
  });
  const highestVisibleMeterNumber = existingMeters.data.reduce((highest, meter) => {
    const identifiers = [meter.meterCode, meter.id, meter.meterNumber];
    return identifiers.reduce((currentHighest, identifier) => {
      const match = identifier ? /^M(\d+)$/.exec(identifier) : null;
      return match ? Math.max(currentHighest, Number(match[1])) : currentHighest;
    }, highest);
  }, 0);
  const nextSequence = Math.max(sequence.data.value, highestVisibleMeterNumber) + 1;
  const meterCode = `M${String(nextSequence).padStart(3, '0')}`;

  await http.patch('/meterIdCounter', { value: nextSequence });

  const body: Omit<Meter, 'id'> = {
    meterCode,
    meterNumber: payload.meterNumber,
    ownerId: payload.ownerId,
    ownerName: payload.ownerName,
    zoneId: payload.zoneId,
    zoneName: payload.zoneName,
    address: payload.address,
    status: payload.status ?? 'active',
    lastReading: payload.lastReading ?? 0,
    lastReadingAt: new Date().toISOString(),
    installedDate: payload.installedDate,
    tariffCategory: payload.tariffCategory,
  };

  const response = await http.post<Meter>('/meters', body);
  return response.data;
}

export async function updateMeter(
  meterId: string,
  payload: UpdateZoneMeterInput,
): Promise<Meter> {
  const response = await http.patch<Meter>(
    `/meters/${encodeURIComponent(meterId)}`,
    payload,
  );
  return response.data;
}

export async function updateMeterStatus(
  meterId: string,
  status: MeterStatus,
): Promise<Meter> {
  return updateMeter(meterId, { status });
}
