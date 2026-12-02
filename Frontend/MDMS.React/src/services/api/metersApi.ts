import { getJson, getJsonOrNull } from "../http";
import type {
  MeterDetailsDto,
  MeterDto,
  MeterQueryParams,
  MeterReadingDto,
  MeterReadingQueryParams,
  PagedResultDto,
} from "./contracts";

export function getMeters(
  params?: MeterQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<MeterDto>> {
  return getJson<PagedResultDto<MeterDto>>("/api/meters", { params, signal });
}

export function getMeterById(
  id: string,
  signal?: AbortSignal,
): Promise<MeterDetailsDto | null> {
  return getJsonOrNull<MeterDetailsDto>(
    `/api/meters/${encodeURIComponent(id)}`,
    { signal },
  );
}

export function getMeterReadings(
  meterId: string,
  params?: MeterReadingQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<MeterReadingDto>> {
  return getJson<PagedResultDto<MeterReadingDto>>(
    `/api/meters/${encodeURIComponent(meterId)}/readings`,
    { params, signal },
  );
}
