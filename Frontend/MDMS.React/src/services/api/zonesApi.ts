import { backendHttp } from "../http";
import type {
  PagedResultDto,
  ZoneDto,
  ZoneDetailsDto,
  ZoneStatus,
  ZoneQueryParams,
} from "./contracts";

export async function getZones(
  params?: ZoneQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<ZoneDto>> {
  const paramsObj = params
    ? { params: { ...params } as Record<string, string | number | boolean | undefined> }
    : {};
  const response = await backendHttp.get<PagedResultDto<ZoneDto>>(
    "/api/zones",
    { signal, ...paramsObj }
  );
  return response.data;
}

export async function getZoneById(
  id: string,
  signal?: AbortSignal,
): Promise<ZoneDetailsDto | null> {
  const response = await backendHttp.get<ZoneDetailsDto>(
    `/api/zones/${encodeURIComponent(id)}`,
    { signal }
  );
  return response.data ?? null;
}

export async function createZone(
  zone: {
    code: string;
    name: string;
    description?: string;
    latitude: number;
    longitude: number;
    adminName: string;
    adminEmail: string;
  },
  signal?: AbortSignal,
): Promise<ZoneDto> {
  const response = await backendHttp.post<ZoneDto>("/api/zones", zone, { signal });
  return response.data;
}

export async function updateZone(
  id: string,
  zone: {
    code: string;
    name: string;
    description?: string;
    latitude: number;
    longitude: number;
  },
  signal?: AbortSignal,
): Promise<ZoneDto> {
  const response = await backendHttp.put<ZoneDto>(
    `/api/zones/${encodeURIComponent(id)}`,
    zone,
    { signal }
  );
  return response.data;
}

export async function toggleZoneStatus(
  id: string,
  status: ZoneStatus,
  signal?: AbortSignal,
): Promise<ZoneDto> {
  const response = await backendHttp.patch<ZoneDto>(
    `/api/zones/${encodeURIComponent(id)}/status`,
    { status },
    { signal }
  );
  return response.data;
}
