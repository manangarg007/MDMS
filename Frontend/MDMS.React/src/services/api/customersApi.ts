import { getJson, getJsonOrNull } from "../http";
import type {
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
