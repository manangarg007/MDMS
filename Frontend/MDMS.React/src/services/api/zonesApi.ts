import { getJson, getJsonOrNull, patchJson, postJson, putJson } from "../http";
import type {
  CreateZoneRequest,
  PagedResultDto,
  SetZoneStatusRequest,
  UpdateZoneRequest,
  ZoneDetailsDto,
  ZoneDto,
  ZoneImpactDto,
  ZoneQueryParams,
  ZoneStatus,
} from "./contracts";

export function getZones(
  params?: ZoneQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<ZoneDto>> {
  return getJson<PagedResultDto<ZoneDto>>("/api/zones", { params, signal });
}

export function getZoneById(
  id: string,
  signal?: AbortSignal,
): Promise<ZoneDetailsDto | null> {
  return getJsonOrNull<ZoneDetailsDto>(
    `/api/zones/${encodeURIComponent(id)}`,
    { signal },
  );
}

export function getZoneDeactivationImpact(
  id: string,
  signal?: AbortSignal,
): Promise<ZoneImpactDto> {
  return getJson<ZoneImpactDto>(
    `/api/zones/${encodeURIComponent(id)}/deactivation-impact`,
    { signal },
  );
}

export function createZone(
  zone: CreateZoneRequest,
  signal?: AbortSignal,
): Promise<ZoneDto> {
  return postJson<ZoneDto, CreateZoneRequest>("/api/zones", zone, { signal });
}

export function updateZone(
  id: string,
  zone: UpdateZoneRequest,
  signal?: AbortSignal,
): Promise<ZoneDto> {
  return putJson<ZoneDto, UpdateZoneRequest>(
    `/api/zones/${encodeURIComponent(id)}`,
    zone,
    { signal },
  );
}

export function toggleZoneStatus(
  id: string,
  status: ZoneStatus,
  concurrencyToken?: string,
  signal?: AbortSignal,
): Promise<ZoneDto> {
  return patchJson<ZoneDto, SetZoneStatusRequest>(
    `/api/zones/${encodeURIComponent(id)}/status`,
    { status, concurrencyToken },
    { signal },
  );
}
