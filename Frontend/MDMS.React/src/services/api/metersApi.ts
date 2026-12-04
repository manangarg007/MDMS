import { getJson, getJsonOrNull, patchJson, postJson, putJson } from "../http";
import { buildBackendTableParams, type JsonServerTableQuery } from "../tableQuery";
import type {
  CsvImportResult,
  CsvImportValidationResult,
  MeterCsvRow,
  CreateMeterRequest,
  MeterDetailsDto,
  MeterDto,
  MeterQueryParams,
  MeterReadingDto,
  MeterReadingQueryParams,
  PagedResultDto,
  SetMeterStatusRequest,
  UpdateMeterRequest,
} from "./contracts";

export function getMeters(
  params?: MeterQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<MeterDto>> {
  return getJson<PagedResultDto<MeterDto>>("/api/meters", { params, signal });
}

export function exportMeters(
  query: JsonServerTableQuery,
  zoneId: string,
  signal?: AbortSignal,
): Promise<readonly MeterDto[]> {
  const { ownerId, search, status, tariffCategory, sortBy, sortDirection } =
    buildBackendTableParams(query);

  return getJson<readonly MeterDto[]>("/api/meters/export", {
    params: { zoneId, ownerId, search, status, tariffCategory, sortBy, sortDirection },
    signal,
  });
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

export function createMeter(
  request: CreateMeterRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return postJson<MeterDto, CreateMeterRequest>("/api/meters", request, { signal });
}

export function updateMeter(
  id: string,
  request: UpdateMeterRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return putJson<MeterDto, UpdateMeterRequest>(
    `/api/meters/${encodeURIComponent(id)}`,
    request,
    { signal },
  );
}

export function setMeterStatus(
  id: string,
  request: SetMeterStatusRequest,
  signal?: AbortSignal,
): Promise<MeterDto> {
  return patchJson<MeterDto, SetMeterStatusRequest>(
    `/api/meters/${encodeURIComponent(id)}/status`,
    request,
    { signal },
  );
}

interface BulkDeactivateMetersResult {
  readonly deactivatedCount: number;
  readonly skippedCount: number;
}

export function bulkDeactivateMeters(meterIds: readonly string[]): Promise<BulkDeactivateMetersResult> {
  return postJson<BulkDeactivateMetersResult, { meterIds: readonly string[] }>(
    "/api/meters/bulk-deactivate",
    { meterIds },
  );
}

export function validateMeterImport(
  rows: readonly MeterCsvRow[],
  signal?: AbortSignal,
): Promise<CsvImportValidationResult> {
  return postJson<CsvImportValidationResult, { rows: readonly MeterCsvRow[] }>(
    "/api/meters/import/validate",
    { rows },
    { signal },
  );
}

export function importMeterCsv(rows: readonly (MeterCsvRow | null)[]): Promise<CsvImportResult> {
  return postJson<CsvImportResult, { rows: readonly (MeterCsvRow | null)[] }>(
    "/api/meters/import/csv",
    { rows },
    { timeout: 0 },
  );
}
