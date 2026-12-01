import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import type { User } from '../../shared/types';
import { setStoredRole } from '../../shared/routes';
import { authenticate } from './services/authService';

const SESSION_STORAGE_KEY = 'mdms_auth_session';

interface AuthContextValue {
  user: User | null;
  login: (email: string, password: string, rememberMe: boolean) => Promise<User>;
  updateUser: (user: User) => void;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

function readSession(): User | null {
  if (typeof window === 'undefined') return null;
  try {
    const raw = window.localStorage.getItem(SESSION_STORAGE_KEY) ?? window.sessionStorage.getItem(SESSION_STORAGE_KEY);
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

  const updateUser = useCallback((updatedUser: User) => {
    setUser((current) => current?.id === updatedUser.id ? updatedUser : current);
    try {
      const storage = window.localStorage.getItem(SESSION_STORAGE_KEY) !== null
        ? window.localStorage
        : window.sessionStorage;
      const raw = storage.getItem(SESSION_STORAGE_KEY);
      if (!raw) return;
      const current: unknown = JSON.parse(raw);
      if (typeof current === 'object' && current !== null && 'id' in current && current.id === updatedUser.id) {
        storage.setItem(SESSION_STORAGE_KEY, JSON.stringify(updatedUser));
      }
    } catch {
      // Keep the in-memory session usable when browser storage is unavailable.
    }
  }, []);

  const login = useCallback(async (email: string, password: string, rememberMe: boolean) => {
    const authenticatedUser = await authenticate(email, password);
    const storage = rememberMe ? window.localStorage : window.sessionStorage;
    window.localStorage.removeItem(SESSION_STORAGE_KEY);
    window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
    storage.setItem(SESSION_STORAGE_KEY, JSON.stringify(authenticatedUser));
    setStoredRole(authenticatedUser.role);
    setUser(authenticatedUser);
    return authenticatedUser;
  }, []);

  const logout = useCallback(() => {
    window.localStorage.removeItem(SESSION_STORAGE_KEY);
    window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
    setUser(null);
  }, []);

  const value = useMemo(() => ({ user, login, updateUser, logout }), [user, login, updateUser, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used within an AuthProvider');
  return context;
}
