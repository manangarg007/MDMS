import { getJson, getJsonOrNull, patchJson, postJson } from "../http";
import type {
  CsvImportResult,
  CsvImportValidationResult,
  CustomerCsvRow,
  CreateCustomerRequest,
  UserStatus,
  CustomerDetailsDto,
  CustomerDto,
  CustomerQueryParams,
  PagedResultDto,
} from "./contracts";

export function getCustomers(
  params?: CustomerQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<CustomerDto>> {
  return getJson<PagedResultDto<CustomerDto>>("/api/customers", {
    params,
    signal,
  });
}

export function getCustomerById(
  id: string,
  signal?: AbortSignal,
): Promise<CustomerDetailsDto | null> {
  return getJsonOrNull<CustomerDetailsDto>(
    `/api/customers/${encodeURIComponent(id)}`,
    { signal },
  );
}

export function validateCustomerImport(
  rows: readonly CustomerCsvRow[],
  signal?: AbortSignal,
): Promise<CsvImportValidationResult> {
  return postJson<CsvImportValidationResult, { rows: readonly CustomerCsvRow[] }>(
    "/api/customers/import/validate",
    { rows },
    { signal },
  );
}

export function importCustomerCsv(rows: readonly (CustomerCsvRow | null)[]): Promise<CsvImportResult> {
  return postJson<CsvImportResult, { rows: readonly (CustomerCsvRow | null)[] }>(
    "/api/customers/import/csv",
    { rows },
    { timeout: 0 },
  );
}

export function createCustomer(request: CreateCustomerRequest): Promise<CustomerDto> {
  return postJson<CustomerDto, CreateCustomerRequest>("/api/customers", request);
}

export function setCustomerStatus(id: string, status: UserStatus, concurrencyToken?: string): Promise<CustomerDto> {
  return patchJson<CustomerDto, { status: UserStatus; concurrencyToken?: string }>(
    `/api/customers/${encodeURIComponent(id)}/status`,
    { status, concurrencyToken },
  );
}
