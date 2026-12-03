import { backendHttp, getJson, getJsonOrNull } from "../http";
import type {
  CreateCustomerRequest,
  CustomerDetailsDto,
  CustomerDto,
  CustomerQueryParams,
  PagedResultDto,
  SetCustomerStatusRequest,
  UpdateCustomerRequest,
  UserStatus,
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

export function createCustomer(
  request: CreateCustomerRequest,
): Promise<CustomerDto> {
  return backendHttp
    .post<CustomerDto>("/api/customers", request)
    .then((response) => response.data);
}

export function updateCustomer(
  id: string,
  request: UpdateCustomerRequest,
): Promise<CustomerDto> {
  return backendHttp
    .put<CustomerDto>(
      `/api/customers/${encodeURIComponent(id)}`,
      request,
    )
    .then((response) => response.data);
}

export function setCustomerStatus(
  id: string,
  status: UserStatus,
): Promise<CustomerDto> {
  return backendHttp
    .patch<CustomerDto>(
      `/api/customers/${encodeURIComponent(id)}/status`,
      { status },
    )
    .then((response) => response.data);
}
