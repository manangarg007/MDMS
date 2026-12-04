import { getJson, getJsonOrNull, postJson } from "../http";
import type {
  CsvImportValidationResult,
  CustomerCsvRow,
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
