import http from '../../../services/http';
import { auditService } from '../../../services/auditService';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { Meter, TariffCategory, User, Zone } from '../../../shared/types';

export type MeterActivationStatus = Extract<Meter['status'], 'active' | 'deactivated'>;

export interface MeterInput {
  meterNumber: string;
  ownerId: string;
  address?: string;
  installedDate: string;
  tariffCategory: TariffCategory;
  lastReading: number;
}

export type MeterUpdateInput = Partial<MeterInput>;

export interface MeterListQuery {
  page: number;
  limit: number;
  sortBy?: string;
  sortOrder?: 'asc' | 'desc';
  search?: string;
  filters?: Record<string, string | number | boolean | undefined>;
}

function requireZoneId(sessionZoneId: string): string {
  const zoneId = sessionZoneId.trim();
  if (!zoneId) throw new Error('A signed-in zone admin is required to manage meters.');
  return zoneId;
}

async function getOwnerInZone(ownerId: string, zoneId: string): Promise<User> {
  const response = await http.get<User>(`/users/${encodeURIComponent(ownerId)}`);
  const owner = response.data;
  if (owner.role !== 'end-user' || owner.zoneId !== zoneId) {
    throw new Error('Select a customer from your zone.');
  }
  return owner;
}

async function assertUniqueMeterNumber(meterNumber: string, currentId?: string): Promise<void> {
  const response = await http.get<Meter[]>('/meters', { params: { meterNumber: meterNumber.trim() } });
  if (response.data.some((meter) => meter.id !== currentId)) {
    throw new Error('This meter number is already in use.');
  }
}

async function getZoneName(zoneId: string): Promise<string | undefined> {
  const response = await http.get<Zone>(`/zones/${encodeURIComponent(zoneId)}`);
  return response.data.name;
}

function validateMeterInput(input: MeterInput): MeterInput {
  const meterNumber = input.meterNumber.trim();
  const ownerId = input.ownerId.trim();
  if (!meterNumber) throw new Error('Meter number is required.');
  if (!ownerId) throw new Error('Customer is required.');
  if (!input.installedDate) throw new Error('Installed date is required.');
  if (!Number.isFinite(input.lastReading) || input.lastReading < 0) {
    throw new Error('Last reading must be a non-negative number.');
  }
  return {
    meterNumber,
    ownerId,
    address: input.address?.trim() || undefined,
    installedDate: input.installedDate,
    tariffCategory: input.tariffCategory,
    lastReading: input.lastReading,
  };
}

export const meterService = {
  async getPage(sessionZoneId: string, query: MeterListQuery, signal?: AbortSignal): Promise<JsonServerPage<Meter>> {
    const zoneId = requireZoneId(sessionZoneId);
    return fetchJsonServerPage<Meter>('/meters', {
      ...query,
      filters: { ...query.filters, zoneId },
    }, signal, { scope: { zoneId } });
  },

  async getCustomers(sessionZoneId: string, signal?: AbortSignal): Promise<User[]> {
    const zoneId = requireZoneId(sessionZoneId);
    const response = await http.get<User[]>('/users', {
      params: { zoneId, role: 'end-user' },
      signal,
    });
    return response.data;
  },

  async create(sessionZoneId: string, actorId: string, rawInput: MeterInput): Promise<Meter> {
    const zoneId = requireZoneId(sessionZoneId);
    if (!actorId.trim()) throw new Error('A signed-in actor is required to create meters.');
    const input = validateMeterInput(rawInput);
    const [owner, zoneName] = await Promise.all([
      getOwnerInZone(input.ownerId, zoneId),
      getZoneName(zoneId),
    ]);
    await assertUniqueMeterNumber(input.meterNumber);

    const response = await http.post<Meter>('/meters', {
      ...input,
      ownerId: owner.id,
      ownerName: owner.name,
      zoneId,
      zoneName,
      status: 'active',
      lastReadingAt: new Date().toISOString(),
    });
    await auditService.log({
      actorId,
      action: 'create',
      resource: 'meter',
      resourceId: response.data.id,
      status: 'success',
    });
    return response.data;
  },

  async update(sessionZoneId: string, actorId: string, meterId: string, rawInput: MeterUpdateInput): Promise<Meter> {
    const zoneId = requireZoneId(sessionZoneId);
    if (!actorId.trim()) throw new Error('A signed-in actor is required to edit meters.');
    const existingResponse = await http.get<Meter>(`/meters/${encodeURIComponent(meterId)}`);
    const existing = existingResponse.data;
    if (existing.zoneId !== zoneId) throw new Error('You can only edit meters in your zone.');

    const input = validateMeterInput({
      meterNumber: rawInput.meterNumber ?? existing.meterNumber,
      ownerId: rawInput.ownerId ?? existing.ownerId,
      address: rawInput.address ?? existing.address,
      installedDate: rawInput.installedDate ?? existing.installedDate,
      tariffCategory: rawInput.tariffCategory ?? existing.tariffCategory,
      lastReading: rawInput.lastReading ?? existing.lastReading,
    });
    const [owner] = await Promise.all([
      getOwnerInZone(input.ownerId, zoneId),
      assertUniqueMeterNumber(input.meterNumber, meterId),
    ]);
    const response = await http.patch<Meter>(`/meters/${encodeURIComponent(meterId)}`, {
      ...input,
      ownerId: owner.id,
      ownerName: owner.name,
      zoneId,
      zoneName: existing.zoneName,
      lastReadingAt: new Date().toISOString(),
    });
    await auditService.log({
      actorId,
      action: 'edit',
      resource: 'meter',
      resourceId: response.data.id,
      status: 'success',
    });
    return response.data;
  },

  async setStatus(
    sessionZoneId: string,
    actorId: string,
    meterId: string,
    status: MeterActivationStatus,
  ): Promise<Meter> {
    const zoneId = requireZoneId(sessionZoneId);
    if (!actorId.trim()) throw new Error('A signed-in actor is required to change meter status.');

    const currentResponse = await http.get<Meter>(`/meters/${encodeURIComponent(meterId)}`, {
      params: { zoneId },
    });
    if (currentResponse.data.zoneId !== zoneId) {
      throw new Error('You can only change meters in your zone.');
    }

    const response = await http.patch<Meter>(
      `/meters/${encodeURIComponent(meterId)}`,
      { status },
      { params: { zoneId } },
    );
    await auditService.log({
      actorId,
      action: status === 'active' ? 'activate' : 'deactivate',
      resource: 'meter',
      resourceId: response.data.id,
      status: 'success',
    });
    return response.data;
  },
};

export default meterService;
