import { useCallback, useEffect, useState } from 'react';
import type { UserRole } from '../types';
import {
  canAccessPath,
  hasRolePermission,
  loadPermissionsMatrix,
  PERMISSIONS_STORAGE_KEY,
  PERMISSIONS_UPDATED_EVENT,
  type PermissionKey,
  type PermissionsMatrix,
} from './permissionsMatrix';

export function usePermission(role?: UserRole) {
  const [matrix, setMatrix] = useState<PermissionsMatrix>(() => loadPermissionsMatrix());

  useEffect(() => {
    const sync = () => setMatrix(loadPermissionsMatrix());
    const onStorage = (event: StorageEvent) => {
      if (event.key === PERMISSIONS_STORAGE_KEY || event.key === null) {
        sync();
      }
    };

    window.addEventListener(PERMISSIONS_UPDATED_EVENT, sync);
    window.addEventListener('storage', onStorage);
    return () => {
      window.removeEventListener(PERMISSIONS_UPDATED_EVENT, sync);
      window.removeEventListener('storage', onStorage);
    };
  }, []);

  const hasPermission = useCallback(
    (permission: PermissionKey) => (role ? hasRolePermission(role, permission, matrix) : false),
    [matrix, role],
  );

  const canAccess = useCallback(
    (pathname: string) => (role ? canAccessPath(role, pathname, matrix) : false),
    [matrix, role],
  );

  return { matrix, hasPermission, canAccess };
}
