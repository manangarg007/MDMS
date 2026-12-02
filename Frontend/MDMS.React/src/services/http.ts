import axios, { AxiosError, type AxiosInstance, type AxiosRequestConfig } from "axios";
import { applyZoneApiScope } from './zoneApiScope';

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || "http://localhost:3000";
export const BACKEND_API_BASE_URL =
  import.meta.env.VITE_BACKEND_API_BASE_URL || "http://localhost:5000";

export class ApiClientError extends Error {
  readonly status?: number;
  readonly details?: unknown;

  constructor(message: string, status?: number, details?: unknown) {
    super(message);
    this.name = "ApiClientError";
    this.status = status;
    this.details = details;
  }
}

export function createHttpClient(baseURL: string): AxiosInstance {
  return axios.create({
    baseURL,
    timeout: 10000,
    headers: {
      "Content-Type": "application/json",
    },
  });
}

/**
 * Shared Axios instance configured with the JSON Server / primary API base URL.
 * Existing feature services import this client instead of calling Axios in JSX.
 */
export const http = createHttpClient(API_BASE_URL);

http.interceptors.request.use(applyZoneApiScope);

/**
 * Shared Axios instance configured for the ASP.NET Core Backend API.
 * Typed domain API clients use this instance without the JSON Server interceptor.
 */
export const backendHttp = createHttpClient(BACKEND_API_BASE_URL);

export async function getJson<T>(
  url: string,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<T> {
  try {
    const response = await client.get<T>(url, config);
    return response.data;
  } catch (error: unknown) {
    if (error instanceof AxiosError) {
      throw new ApiClientError(
        error.message || "HTTP request failed",
        error.response?.status,
        error.response?.data,
      );
    }
    throw error instanceof Error ? error : new ApiClientError("Unknown HTTP error");
  }
}

export default http;
