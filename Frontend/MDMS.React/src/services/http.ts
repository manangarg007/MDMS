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

interface ProblemDetailsBody {
  readonly title?: string;
  readonly detail?: string;
  readonly status?: number;
}

function extractApiErrorMessage(error: AxiosError): string {
  const data: unknown = error.response?.data;
  if (typeof data === "object" && data !== null) {
    const problem = data as ProblemDetailsBody;
    if (typeof problem.detail === "string" && problem.detail.trim().length > 0) {
      return problem.detail;
    }
    if (typeof problem.title === "string" && problem.title.trim().length > 0) {
      return problem.title;
    }
  }
  return error.message || "HTTP request failed";
}

function toApiClientError(error: unknown): ApiClientError {
  if (error instanceof ApiClientError) {
    return error;
  }
  if (error instanceof AxiosError) {
    return new ApiClientError(
      extractApiErrorMessage(error),
      error.response?.status,
      error.response?.data,
    );
  }
  return error instanceof Error
    ? new ApiClientError(error.message)
    : new ApiClientError("Unknown HTTP error");
}

export async function getJson<T>(
  url: string,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<T> {
  try {
    const response = await client.get<T>(url, config);
    return response.data;
  } catch (error: unknown) {
    throw toApiClientError(error);
  }
}

export async function getJsonOrNull<T>(
  url: string,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<T | null> {
  try {
    const response = await client.get<T>(url, config);
    return response.data;
  } catch (error: unknown) {
    if (error instanceof AxiosError && error.response?.status === 404) {
      return null;
    }
    throw toApiClientError(error);
  }
}

export default http;
