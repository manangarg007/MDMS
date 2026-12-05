import { createContext, useContext } from 'react';
import type { User } from '../../shared/types';

export interface AuthContextValue {
  user: User | null;
  expiresAt: number | null;
  login: (email: string, password: string, rememberMe: boolean) => Promise<User>;
  updateUser: (user: User) => void;
  logout: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext);
  if (!context) throw new Error('useAuth must be used within an AuthProvider');
  return context;
}
