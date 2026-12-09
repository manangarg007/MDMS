import { useEffect } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../features/auth/AuthContext';
import { usePermission } from '../shared/permissions/usePermission';
import type { UserRole } from '../shared/types';

interface ProtectedRouteProps {
  allowedRoles?: readonly UserRole[];
}

function SignOutFromForbiddenPath() {
  const { logout } = useAuth();
  useEffect(() => logout(), [logout]);
  return <Navigate to="/login" replace />;
}

export function ProtectedRoute({ allowedRoles }: ProtectedRouteProps) {
  const { user } = useAuth();
  const location = useLocation();
  const { canAccess } = usePermission(user?.role);

  if (!user) {
    return (
      <Navigate
        to="/login"
        replace
        state={{ from: `${location.pathname}${location.search}${location.hash}` }}
      />
    );
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    return <SignOutFromForbiddenPath />;
  }

  if (!canAccess(location.pathname)) {
    return <Navigate to="/access-denied" replace />;
  }

  return <Outlet />;
}
