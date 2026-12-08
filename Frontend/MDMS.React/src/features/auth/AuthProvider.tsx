import { useCallback, useMemo, useState, type ReactNode } from 'react';
import type { User } from '../../shared/types';
import { setStoredRole } from '../../shared/routes';
import { clearSession, readSessionToken, saveSession, SESSION_KEY, tokenExpiry } from '../../services/authSession';
import { authenticate, revokeAuthSession } from './services/authService';
import { AuthContext } from './AuthContext';

function readSession(): User | null {
  if (typeof window === 'undefined') return null;
  try {
    const raw = window.localStorage.getItem(SESSION_KEY) ?? window.sessionStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const parsed: unknown = JSON.parse(raw);
    if (
      typeof parsed === 'object' && parsed !== null &&
      'id' in parsed && typeof parsed.id === 'string' &&
      'email' in parsed && typeof parsed.email === 'string' &&
      'role' in parsed && (parsed.role === 'end-user' || parsed.role === 'zone' || parsed.role === 'enterprise')
    ) {
      return parsed as User;
    }
  } catch {
    // Storage can be unavailable in private or restricted browsing contexts.
  }
  return null;
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(readSession);
  const [expiresAt, setExpiresAt] = useState(() => tokenExpiry(readSessionToken()));

  const updateUser = useCallback((updatedUser: User) => {
    setUser((current) => current?.id === updatedUser.id ? updatedUser : current);
    try {
      const storage = window.localStorage.getItem(SESSION_KEY) !== null
        ? window.localStorage
        : window.sessionStorage;
      const raw = storage.getItem(SESSION_KEY);
      if (!raw) return;
      const current: unknown = JSON.parse(raw);
      if (typeof current === 'object' && current !== null && 'id' in current && current.id === updatedUser.id) {
        storage.setItem(SESSION_KEY, JSON.stringify(updatedUser));
      }
    } catch {
      // Keep the in-memory session usable when browser storage is unavailable.
    }
  }, []);

  const login = useCallback(async (email: string, password: string, rememberMe: boolean) => {
    const { user: authenticatedUser, accessToken } = await authenticate(email, password, rememberMe);
    const deadline = tokenExpiry(accessToken);
    if (deadline === null || deadline <= Date.now()) throw new Error('The access token has expired.');
    saveSession(authenticatedUser, accessToken, rememberMe);
    setExpiresAt(deadline);
    setStoredRole(authenticatedUser.role);
    setUser(authenticatedUser);
    return authenticatedUser;
  }, []);

  const logout = useCallback(() => {
    void revokeAuthSession();
    clearSession();
    setExpiresAt(null);
    setUser(null);
  }, []);

  const value = useMemo(() => ({ user, expiresAt, login, updateUser, logout }), [user, expiresAt, login, updateUser, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

