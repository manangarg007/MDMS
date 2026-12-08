import type { User } from '../shared/types';

export const SESSION_KEY = 'mdms_auth_session';
const TOKEN_KEY = 'mdms_auth_token';
const ACTIVITY_KEY = 'mdms_auth_activity';
const IDLE_TIMEOUT_KEY = 'mdms_auth_idle_timeout';

function currentStorage(): Storage {
  return window.localStorage.getItem(SESSION_KEY) !== null
    ? window.localStorage
    : window.sessionStorage;
}

export function readSessionToken(): string | null {
  try {
    const storage = currentStorage();
    const token = storage.getItem(TOKEN_KEY);
    if (token) return token.trim() || null;

    const session = JSON.parse(storage.getItem(SESSION_KEY) ?? 'null');
    const candidate: unknown = session?.accessToken ?? session?.token;
    return typeof candidate === 'string' ? candidate.trim() || null : null;
  } catch {
    return null;
  }
}

export function tokenExpiry(token: string | null): number | null {
  try {
    const payload = token?.split('.')[1];
    if (!payload) return null;
    const decoded = JSON.parse(atob(payload.replace(/-/g, '+').replace(/_/g, '/')));
    const expiresAt = typeof decoded?.exp === 'number' ? decoded.exp * 1000 : NaN;
    return Number.isFinite(expiresAt) ? expiresAt : null;
  } catch {
    return null;
  }
}

function readSessionNumber(key: string): number | null {
  try {
    const value = Number(currentStorage().getItem(key));
    return Number.isFinite(value) && value > 0 ? value : null;
  } catch {
    return null;
  }
}

function writeSessionNumber(key: string, value: number): void {
  try {
    currentStorage().setItem(key, String(value));
  } catch {
    // The timer can continue with the in-memory timestamp.
  }
}

export const readLastActivity = () => readSessionNumber(ACTIVITY_KEY);
export const writeLastActivity = (value: number) => writeSessionNumber(ACTIVITY_KEY, value);
export const readIdleTimeout = () => readSessionNumber(IDLE_TIMEOUT_KEY);
export const writeIdleTimeout = (value: number) => writeSessionNumber(IDLE_TIMEOUT_KEY, value);

export function clearSession(): void {
  for (const type of ['localStorage', 'sessionStorage'] as const) {
    try {
      const storage = window[type];
      storage.removeItem(SESSION_KEY);
      storage.removeItem(TOKEN_KEY);
      storage.removeItem(ACTIVITY_KEY);
      storage.removeItem(IDLE_TIMEOUT_KEY);
    } catch {
      // The in-memory session must still be cleared.
    }
  }
}

export function saveSession(user: User, token: string, rememberMe: boolean): void {
  clearSession();
  const storage = rememberMe ? window.localStorage : window.sessionStorage;
  storage.setItem(TOKEN_KEY, token);
  storage.setItem(ACTIVITY_KEY, String(Date.now()));
  storage.setItem(SESSION_KEY, JSON.stringify(user));
}

export function updateAccessToken(token: string): void {
  currentStorage().setItem(TOKEN_KEY, token);
}
