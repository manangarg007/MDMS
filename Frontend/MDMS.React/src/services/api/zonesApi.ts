import { getJson, getJsonOrNull } from "../http";
import type {
  PagedResultDto,
  ZoneDetailsDto,
  ZoneDto,
  ZoneQueryParams,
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
  return getJsonOrNull<ZoneDetailsDto>(`/api/zones/${encodeURIComponent(id)}`, {
    signal,
  });
}
