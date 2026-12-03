import axios, { AxiosError, type AxiosInstance, type AxiosRequestConfig } from "axios";
import { applyZoneApiScope } from './zoneApiScope';

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || "http://localhost:3000";
export const BACKEND_API_BASE_URL =
  import.meta.env.VITE_BACKEND_API_BASE_URL || "http://localhost:5000";

export class ApiClientError extends Error {
  readonly status?: number;
  readonly details?: unknown;
  readonly fieldErrors?: Record<string, string>;

  constructor(
    message: string,
    status?: number,
    details?: unknown,
    fieldErrors?: Record<string, string>,
  ) {
    super(message);
    this.name = "ApiClientError";
    this.status = status;
    this.details = details;
    this.fieldErrors = fieldErrors;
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

const AUTH_SESSION_STORAGE_KEY = "mdms_auth_session";
const AUTH_TOKEN_STORAGE_KEY = "mdms_auth_token";

function readSessionToken(): string | null {
  if (typeof window === "undefined") {
    return null;
  }
  try {
    const directToken =
      window.localStorage.getItem(AUTH_TOKEN_STORAGE_KEY) ??
      window.sessionStorage.getItem(AUTH_TOKEN_STORAGE_KEY);
    if (directToken && directToken.trim().length > 0) {
      return directToken.trim();
    }

    const rawSession =
      window.localStorage.getItem(AUTH_SESSION_STORAGE_KEY) ??
      window.sessionStorage.getItem(AUTH_SESSION_STORAGE_KEY);
    if (!rawSession) {
      return null;
    }

    const parsed: unknown = JSON.parse(rawSession);
    if (typeof parsed === "object" && parsed !== null) {
      const record = parsed as Record<string, unknown>;
      const candidate = record.accessToken ?? record.token;
      if (typeof candidate === "string" && candidate.trim().length > 0) {
        return candidate.trim();
      }
    }
  } catch {
    // Storage may be unavailable in restricted contexts.
  }
  return null;
}

/**
 * Shared Axios instance configured for the ASP.NET Core Backend API.
 * Typed domain API clients use this instance without the JSON Server interceptor.
 */
export const backendHttp = createHttpClient(BACKEND_API_BASE_URL);

backendHttp.interceptors.request.use((config) => {
  const token = readSessionToken();
  if (token) {
    config.headers = config.headers ?? {};
    config.headers.Authorization = `Bearer ${token}`;
  }
  return config;
});

interface ProblemDetailsBody {
  readonly title?: string;
  readonly detail?: string;
  readonly status?: number;
  readonly errors?: Record<string, unknown>;
}

function toCamelCaseField(key: string): string {
  if (!key) return key;
  return key.charAt(0).toLowerCase() + key.slice(1);
}

function extractFieldErrors(error: AxiosError): Record<string, string> | undefined {
  const data: unknown = error.response?.data;
  if (typeof data !== "object" || data === null) {
    return undefined;
  }
  const problem = data as ProblemDetailsBody;
  if (!problem.errors || typeof problem.errors !== "object") {
    return undefined;
  }

  const mapped: Record<string, string> = {};
  for (const [rawKey, rawMessages] of Object.entries(problem.errors)) {
    const key = toCamelCaseField(rawKey);
    if (Array.isArray(rawMessages)) {
      const first = rawMessages.find((item): item is string => typeof item === "string" && item.trim().length > 0);
      if (first) {
        mapped[key] = first;
      }
    } else if (typeof rawMessages === "string" && rawMessages.trim().length > 0) {
      mapped[key] = rawMessages;
    }
  }

  return Object.keys(mapped).length > 0 ? mapped : undefined;
}

function extractApiErrorMessage(error: AxiosError, fieldErrors?: Record<string, string>): string {
  const data: unknown = error.response?.data;
  if (typeof data === "object" && data !== null) {
    const problem = data as ProblemDetailsBody;
    if (typeof problem.detail === "string" && problem.detail.trim().length > 0) {
      return problem.detail;
    }
    if (fieldErrors) {
      const firstFieldMessage = Object.values(fieldErrors)[0];
      if (firstFieldMessage) {
        return firstFieldMessage;
      }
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
    const fieldErrors = extractFieldErrors(error);
    return new ApiClientError(
      extractApiErrorMessage(error, fieldErrors),
      error.response?.status,
      error.response?.data,
      fieldErrors,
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

export async function postJson<TResponse, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<TResponse> {
  try {
    const response = await client.post<TResponse>(url, body, config);
    return response.data;
  } catch (error: unknown) {
    throw toApiClientError(error);
  }
}

export async function putJson<TResponse, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<TResponse> {
  try {
    const response = await client.put<TResponse>(url, body, config);
    return response.data;
  } catch (error: unknown) {
    throw toApiClientError(error);
  }
}

export async function patchJson<TResponse, TBody = unknown>(
  url: string,
  body?: TBody,
  config?: AxiosRequestConfig,
  client: AxiosInstance = backendHttp,
): Promise<TResponse> {
  try {
    const response = await client.patch<TResponse>(url, body, config);
    return response.data;
  } catch (error: unknown) {
    throw toApiClientError(error);
  }
}

export default http;
