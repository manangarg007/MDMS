import axios, { AxiosError, CanceledError, type AxiosInstance, type AxiosRequestConfig } from "axios";
import { createElement } from "react";
import { toast } from "react-toastify";
import { readSessionToken, tokenExpiry, updateAccessToken } from "./authSession";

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
    withCredentials: true,
    headers: {
      "Content-Type": "application/json",
      "X-MDMS-Frontend": "React",
    },
  });
}

type SessionFailure = 401 | 403 | "expired";
let handleSessionFailure: ((failure: SessionFailure) => void) | undefined;

export function subscribeToSessionFailures(handler: (failure: SessionFailure) => void): () => void {
  handleSessionFailure = handler;
  return () => {
    if (handleSessionFailure === handler) handleSessionFailure = undefined;
  };
}

function isPublicAuthRequest(url?: string): boolean {
  const path = url?.split("?")[0];
  return path === "/api/auth/login" || path === "/api/auth/forgot-password" ||
    path === "/api/auth/setup-password" || path === "/api/auth/reset-password" ||
    path === "/api/auth/refresh" || path === "/api/auth/logout" ||
    !!path?.startsWith("/api/auth/reset-password/");
}

/**
 * Shared Axios instance configured for the ASP.NET Core Backend API.
 */
export const backendHttp = createHttpClient(BACKEND_API_BASE_URL);

let refreshInFlight: Promise<string | null> | null = null;

async function refreshAccessToken(force = false, rejectedToken?: string): Promise<string | null> {
  if (!refreshInFlight) {
    const refresh = async (): Promise<string | null> => {
      const existing = readSessionToken();
      if (existing && (tokenExpiry(existing) ?? 0) > Date.now() &&
          (!force || (rejectedToken !== undefined && existing !== rejectedToken))) return existing;
      const { data } = await axios.post<{ accessToken: string }>(
        `${BACKEND_API_BASE_URL}/api/auth/refresh`, {},
        { withCredentials: true, headers: { "X-MDMS-Frontend": "React" }, timeout: 10000 },
      );
      if (!data.accessToken) return null;
      updateAccessToken(data.accessToken);
      return data.accessToken;
    };
    const coordinatedRefresh = typeof navigator !== 'undefined' && navigator.locks
      ? navigator.locks.request('mdms-refresh-token', refresh)
      : refresh();
    refreshInFlight = coordinatedRefresh.catch(() => null).finally(() => { refreshInFlight = null; });
  }
  return refreshInFlight;
}

backendHttp.interceptors.request.use(async (config) => {
  if (isPublicAuthRequest(config.url)) return config;

  let token = readSessionToken();
  if (token) {
    if ((tokenExpiry(token) ?? 0) <= Date.now()) {
      token = await refreshAccessToken() ?? "";
      if (!token) {
        handleSessionFailure?.("expired");
        throw new CanceledError("The session has expired.");
      }
    }
    config.headers.set("Authorization", `Bearer ${token}`);
  }
  return config;
});

backendHttp.interceptors.response.use(undefined, async (error: unknown) => {
  if (axios.isAxiosError(error) && error.config && !isPublicAuthRequest(error.config.url)) {
    const status = error.response?.status;
    if (status === 409) {
      toast.error(createElement("div", { role: "alert" },
        createElement("p", null, "Another administrator changed this record. Reload the latest data before retrying."),
        createElement("button", {
          type: "button",
          className: "mt-2 rounded border border-current px-2 py-1 font-semibold",
          onClick: () => window.location.reload(),
        }, "Reload latest data")), { autoClose: false });
    }
    if (status === 401 && !error.config.headers.get("X-MDMS-Retry")) {
      const sentAuthorization = error.config.headers.get("Authorization");
      const rejectedToken = typeof sentAuthorization === "string" && sentAuthorization.startsWith("Bearer ")
        ? sentAuthorization.slice(7)
        : undefined;
      const refreshedToken = await refreshAccessToken(true, rejectedToken);
      if (refreshedToken) {
        error.config.headers.set("Authorization", `Bearer ${refreshedToken}`);
        error.config.headers.set("X-MDMS-Retry", "1");
        return backendHttp(error.config);
      }
    }
    if (status === 401 || status === 403) {
      // A response from a previous session must have no effect on the current session.
      const token = readSessionToken();
      const sentAuthorization = error.config?.headers.get("Authorization");
      if (token ? sentAuthorization === `Bearer ${token}` : !sentAuthorization) {
        handleSessionFailure?.(token && (tokenExpiry(token) ?? 0) <= Date.now() ? "expired" : status);
      }
    }
  }
  return Promise.reject(error);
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

export default backendHttp;
