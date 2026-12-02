import http from '../../../services/http';
import { sendCredentialsEmail } from '../../../services/mailService';
import type { JsonServerPage } from '../../../services/tableQuery';
import { fetchJsonServerPage } from '../../../services/tableQuery';
import type { Alert, Meter, TimeRange, User, Zone, ZoneStatus } from '../../../shared/types';
import type {
  CreateEnterpriseZoneInput,
  EnterpriseConsumptionSeries,
  EnterpriseZoneDetails,
  EnterpriseZonesQuery,
  UpdateEnterpriseZoneInput,
} from '../types';

const ZONE_SEARCH_FIELDS = ['id', 'name', 'location', 'pincode', 'adminName'];

export async function getEnterpriseZonesPage(
  query: EnterpriseZonesQuery = {},
  signal?: AbortSignal,
): Promise<JsonServerPage<Zone>> {
  return fetchJsonServerPage<Zone>(
    '/zones',
    {
      page: query.page ?? 1,
      limit: query.limit ?? 10,
      sortBy: query.sortBy,
      sortOrder: query.sortOrder,
      search: query.search,
      filters: {
        status: query.status,
        adminId: query.adminId,
      },
    },
    signal,
    {
      searchFields: ZONE_SEARCH_FIELDS,
    },
  );
}

export async function getEnterpriseZoneById(
  zoneId: string,
  signal?: AbortSignal,
): Promise<Zone> {
  const response = await http.get<Zone>(`/zones/${encodeURIComponent(zoneId)}`, {
    signal,
  });
  return response.data;
}

export async function getEnterpriseZoneDetails(
  zoneId: string,
  range: TimeRange = 'month',
  signal?: AbortSignal,
): Promise<EnterpriseZoneDetails> {
  const [zone, metersRes, usersRes, alertsRes, trendRes] = await Promise.all([
    getEnterpriseZoneById(zoneId, signal),
    http.get<Meter[]>('/meters', { params: { zoneId }, signal }),
    http.get<User[]>('/users', { params: { zoneId }, signal }),
    http.get<Alert[]>('/alerts', { params: { zoneId }, signal }),
    http.get<EnterpriseConsumptionSeries[]>('/consumptionSeries', {
      params: { scope: 'zone', scopeId: zoneId, range },
      signal,
    }),
  ]);

  const admin = zone.adminId
    ? usersRes.data.find((user) => user.id === zone.adminId)
    : undefined;

  return {
    zone,
    metersCount: metersRes.data.length,
    activeMetersCount: metersRes.data.filter((meter) => meter.status === 'active').length,
    usersCount: usersRes.data.length,
    openAlertsCount: alertsRes.data.filter((alert) => alert.status !== 'resolved').length,
    admin,
    consumptionTrend: trendRes.data[0]?.points ?? [],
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
