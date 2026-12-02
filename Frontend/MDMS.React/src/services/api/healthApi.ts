import { getJson } from "../http";
import type { ApiHealthDto } from "./contracts";

export function getHealth(signal?: AbortSignal): Promise<ApiHealthDto> {
  return getJson<ApiHealthDto>("/api/health", { signal });
}
