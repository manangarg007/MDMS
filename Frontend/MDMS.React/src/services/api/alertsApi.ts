import type { Alert, AlertSeverity, AlertStatus } from '../../shared/types';
import { getJson, getJsonOrNull } from '../http';
import type { PagedResultDto } from './contracts';

export interface BackendAlertDto {
  readonly id: string;
  readonly code: string;
  readonly zoneId: string;
  readonly zoneName: string;
  readonly meterId: string | null;
  readonly meterNumber: string | null;
  readonly title: string;
  readonly message: string;
  readonly severity: string;
  readonly status: string;
  readonly createdAtUtc: string;
  readonly acknowledgedAtUtc: string | null;
  readonly resolvedAtUtc: string | null;
}

export interface AlertQueryParams {
  readonly zoneId?: string;
  readonly meterId?: string;
  readonly severity?: string;
  readonly status?: string;
  readonly search?: string;
  readonly page?: number;
  readonly pageSize?: number;
  readonly sortBy?: string;
  readonly sortDirection?: 'asc' | 'desc';
}

export function mapBackendAlertToAlert(dto: BackendAlertDto): Alert {
  return {
    id: dto.id,
    code: dto.code,
    zoneId: dto.zoneId,
    zoneName: dto.zoneName,
    meterId: dto.meterId ?? undefined,
    meterNumber: dto.meterNumber ?? undefined,
    title: dto.title,
    message: dto.message,
    severity: dto.severity.toLowerCase() as AlertSeverity,
    status: dto.status.toLowerCase() as AlertStatus,
    createdAt: dto.createdAtUtc,
    acknowledgedAt: dto.acknowledgedAtUtc ?? undefined,
    resolvedAt: dto.resolvedAtUtc ?? undefined,
  };
}

export function toBackendAlertStatus(status?: string): string | undefined {
  if (!status) return undefined;
  switch (status.toLowerCase()) {
    case 'pending': return 'Pending';
    case 'acknowledged': return 'Acknowledged';
    case 'resolved': return 'Resolved';
    default: return status;
  }
}

export function toBackendAlertSeverity(severity?: string): string | undefined {
  if (!severity) return undefined;
  switch (severity.toLowerCase()) {
    case 'info': return 'Info';
    case 'warning': return 'Warning';
    case 'critical': return 'Critical';
    default: return severity;
  }
}

export function getAlerts(
  params?: AlertQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<BackendAlertDto>> {
  return getJson<PagedResultDto<BackendAlertDto>>('/api/alerts', {
    params,
    signal,
  });
}

export function getAlertById(
  id: string,
  signal?: AbortSignal,
): Promise<BackendAlertDto | null> {
  return getJsonOrNull<BackendAlertDto>(
    `/api/alerts/${encodeURIComponent(id)}`,
    { signal },
  );
}
