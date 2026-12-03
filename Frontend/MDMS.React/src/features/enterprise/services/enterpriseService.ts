import { backendHttp } from '../../../services/http';
import { getZones as getBackendZones } from '../../../services/api/zonesApi';
import type { PagedResultDto, ZoneDto } from '../../../services/api/contracts';
import type {
  Alert,
  AlertSeverity,
  AlertStatus,
  AuditLog,
  AuditLogStatus,
  Zone,
} from '../../../shared/types';

interface BackendAlertDto {
  id: string;
  code: string;
  zoneId: string;
  zoneName: string;
  meterId?: string | null;
  meterNumber?: string | null;
  title: string;
  message: string;
  severity: string;
  status: string;
  createdAtUtc: string;
  acknowledgedAtUtc?: string | null;
  resolvedAtUtc?: string | null;
}

interface BackendAuditLogDto {
  id: string;
  code: string;
  timestampUtc: string;
  userId?: string | null;
  userName: string;
  action: string;
  resource: string;
  resourceId?: string | null;
  status: string;
  details?: string | null;
}

function mapZone(dto: ZoneDto): Zone {
  return {
    id: dto.id,
    name: dto.name,
    location: dto.location,
    latitude: dto.latitude ?? undefined,
    longitude: dto.longitude ?? undefined,
    pincode: dto.pincode,
    description: dto.description,
    adminId: dto.adminId ?? '',
    adminName: dto.adminName ?? undefined,
    totalMeters: dto.totalMeters,
    status: dto.status === 'Deactivated' ? 'deactivated' : 'active',
  };
}

function mapAlertSeverity(severity: string): AlertSeverity {
  switch (severity.toLowerCase()) {
    case 'critical':
      return 'critical';
    case 'warning':
      return 'warning';
    default:
      return 'info';
  }
}

function mapAlertStatus(status: string): AlertStatus {
  switch (status.toLowerCase()) {
    case 'acknowledged':
      return 'acknowledged';
    case 'resolved':
      return 'resolved';
    default:
      return 'pending';
  }
}

function mapAlert(dto: BackendAlertDto): Alert {
  return {
    id: dto.id,
    zoneId: dto.zoneId,
    zoneName: dto.zoneName,
    meterId: dto.meterId ?? undefined,
    meterNumber: dto.meterNumber ?? undefined,
    title: dto.title,
    message: dto.message,
    severity: mapAlertSeverity(dto.severity),
    status: mapAlertStatus(dto.status),
    createdAt: dto.createdAtUtc,
    acknowledgedAt: dto.acknowledgedAtUtc ?? undefined,
    resolvedAt: dto.resolvedAtUtc ?? undefined,
  };
}

function mapAuditStatus(status: string): AuditLogStatus {
  return status.toLowerCase() === 'failed' ? 'failed' : 'success';
}

function mapAuditLog(dto: BackendAuditLogDto): AuditLog {
  return {
    id: dto.id,
    timestamp: dto.timestampUtc,
    userId: dto.userId ?? '',
    userName: dto.userName,
    action: dto.action,
    resource: dto.resource,
    status: mapAuditStatus(dto.status),
  };
}

export async function getEnterpriseZones(): Promise<Zone[]> {
  const result = await getBackendZones({ page: 1, pageSize: 100 });
  return result.items.map(mapZone);
}

export async function getEnterpriseAlerts(): Promise<Alert[]> {
  const response = await backendHttp.get<PagedResultDto<BackendAlertDto>>('/api/alerts', {
    params: { page: 1, pageSize: 100 },
  });
  return response.data.items.map(mapAlert);
}

export async function getEnterpriseAuditLogs(): Promise<AuditLog[]> {
  const response = await backendHttp.get<PagedResultDto<BackendAuditLogDto>>('/api/audit-logs', {
    params: { page: 1, pageSize: 100 },
  });
  return response.data.items.map(mapAuditLog);
}
