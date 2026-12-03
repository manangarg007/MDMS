import http, { backendHttp } from '../../../services/http';
import { getZoneById as fetchBackendZoneById, getZones as fetchBackendZones } from '../../../services/api/zonesApi';
import { sendCredentialsEmail } from '../../../services/mailService';
import type { JsonServerPage } from '../../../services/tableQuery';
import type { ChartSeriesPoint, TimeRange, User, Zone, ZoneStatus } from '../../../shared/types';
import type {
  CreateEnterpriseZoneInput,
  EnterpriseZoneDetails,
  EnterpriseZonesQuery,
  UpdateEnterpriseZoneInput,
} from '../types';

export async function getEnterpriseZonesPage(
  query: EnterpriseZonesQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Zone>> {
  const result = await fetchBackendZones(
    {
      page: query.page ?? 1,
      pageSize: query.limit ?? 10,
      sortBy: query.sortBy,
      sortDirection: query.sortOrder,
      search: query.search,
      status: query.status
        ? (query.status.toLowerCase() === 'deactivated' ? 'Deactivated' : 'Active')
        : undefined,
      adminId: query.adminId,
    },
    signal,
  );

  return {
    data: result.items.map((dto) => ({
      id: dto.id,
      code: dto.code,
      name: dto.name,
      location: dto.location,
      pincode: dto.pincode,
      description: dto.description,
      latitude: dto.latitude ?? 0,
      longitude: dto.longitude ?? 0,
      adminId: dto.adminId ?? '',
      adminName: dto.adminName ?? undefined,
      totalMeters: dto.totalMeters,
      status: dto.status.toLowerCase() as ZoneStatus,
    })),
    total: result.totalCount,
  };
}

export async function getEnterpriseZoneById(
  zoneId: string,
  signal?: AbortSignal,
): Promise<Zone> {
  const dto = await fetchBackendZoneById(zoneId, signal);
  if (!dto) {
    throw new Error(`Zone '${zoneId}' was not found.`);
  }
  return {
    id: dto.id,
    code: dto.code,
    name: dto.name,
    location: dto.location,
    pincode: dto.pincode,
    description: dto.description,
    latitude: dto.latitude ?? 0,
    longitude: dto.longitude ?? 0,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status.toLowerCase() as ZoneStatus,
  };
}

function toBackendRange(range: TimeRange): string {
  switch (range) {
    case 'day': return 'Day';
    case 'week': return 'Week';
    case 'month': return 'Month';
    case 'year': return 'Year';
  }
}

export async function getEnterpriseZoneDetails(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<EnterpriseZoneDetails> {
  const [dto, dashboardRes] = await Promise.all([
    fetchBackendZoneById(zoneId, signal),
    backendHttp.get<{ consumptionTrend: readonly ChartSeriesPoint[] }>(
      `/api/dashboard/zone/${encodeURIComponent(zoneId)}`,
      { params: { range: toBackendRange(range) }, signal },
    ),
  ]);
  if (!dto) {
    throw new Error(`Zone '${zoneId}' was not found.`);
  }

  const zone: Zone = {
    id: dto.id,
    code: dto.code,
    name: dto.name,
    location: dto.location,
    pincode: dto.pincode,
    description: dto.description,
    latitude: dto.latitude ?? 0,
    longitude: dto.longitude ?? 0,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status.toLowerCase() as ZoneStatus,
  };

  return {
    zone,
    metersCount: dto.totalMeters,
    activeMetersCount: dto.activeMeters,
    usersCount: dto.customerCount,
    openAlertsCount: dto.openAlerts,
    admin: dto.adminId
      ? {
          id: dto.adminId,
          name: dto.adminName ?? 'Zone Admin',
          email: '',
          role: 'zone',
          zoneId: dto.id,
          zoneName: dto.name,
          meterCount: 0,
          status: 'active',
          createdAt: '',
        }
      : undefined,
    consumptionTrend: [...dashboardRes.data.consumptionTrend],
  };
}

export async function createZone(payload: CreateEnterpriseZoneInput): Promise<Zone> {
  const body: Omit<Zone, 'id'> = {
    name: payload.name,
    location: payload.location,
    pincode: payload.pincode,
    description: payload.description,
    adminId: payload.adminId,
    adminName: payload.adminName,
    totalMeters: payload.totalMeters ?? 0,
    status: payload.status ?? 'active',
    createdAt: new Date().toISOString(),
  };

  const response = await http.post<Zone>('/zones', body);
  const createdZone = response.data;

  if (payload.adminId) {
    try {
      const adminRes = await http.get<User>(
        `/users/${encodeURIComponent(payload.adminId)}`,
      );
      if (adminRes.data?.email) {
        await sendCredentialsEmail({
          to: adminRes.data.email,
          name: adminRes.data.name,
          role: 'zone',
          zoneName: createdZone.name,
          temporaryPassword: 'MdmsDemo123!',
        });
      }
    } catch {
      // Best-effort mail preview dispatch; do not fail zone creation if lookup/mail fails
    }
  }

  return createdZone;
}

export async function updateZone(
  zoneId: string,
  payload: UpdateEnterpriseZoneInput,
): Promise<Zone> {
  const response = await http.patch<Zone>(
    `/zones/${encodeURIComponent(zoneId)}`,
    payload,
  );
  return response.data;
}

export async function updateZoneStatus(
  zoneId: string,
  status: ZoneStatus,
): Promise<Zone> {
  return updateZone(zoneId, { status });
}
