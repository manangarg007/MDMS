import { getJson, patchJson, putJson } from "../http";
import type {
  PagedResultDto,
  SetUserStatusRequest,
  UpdateUserRequest,
  UserDto,
  UserQueryParams,
} from "./contracts";

export function getUsers(
  params?: UserQueryParams,
  signal?: AbortSignal,
): Promise<PagedResultDto<UserDto>> {
  return getJson<PagedResultDto<UserDto>>("/api/users", { params, signal });
}

export function updateUser(
  id: string,
  request: UpdateUserRequest,
  signal?: AbortSignal,
): Promise<UserDto> {
  return putJson<UserDto, UpdateUserRequest>(
    `/api/users/${encodeURIComponent(id)}`,
    request,
    { signal },
  );
}

export function setUserStatus(
  id: string,
  request: SetUserStatusRequest,
  signal?: AbortSignal,
): Promise<UserDto> {
  return patchJson<UserDto, SetUserStatusRequest>(
    `/api/users/${encodeURIComponent(id)}/status`,
    request,
    { signal },
  );
}
