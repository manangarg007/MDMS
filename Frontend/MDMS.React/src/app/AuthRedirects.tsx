import type { ReactNode } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../features/auth/AuthContext';
import { ROLE_META } from '../shared/routes';

export function HomeRedirect() {
  const { user } = useAuth();
  return <Navigate to={user ? ROLE_META[user.role].defaultPath : '/login'} replace />;
}

export function LoginRedirect({ children }: { children?: ReactNode }) {
  const { user } = useAuth();
  const location = useLocation();
  if (!user) return children ? <>{children}</> : <Outlet />;

  const state = location.state;
  const destination =
    typeof state === 'object' && state !== null && 'from' in state && typeof state.from === 'string'
      ? state.from
      : ROLE_META[user.role].defaultPath;
  const safeDestination =
    destination.startsWith('/') && !destination.startsWith('//') && !destination.includes('\\') &&
    !/^\/(login|session-expired)([/?#]|$)/i.test(destination)
      ? destination
      : ROLE_META[user.role].defaultPath;
  return <Navigate to={safeDestination} replace />;
}
