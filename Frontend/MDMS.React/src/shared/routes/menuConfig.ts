import type { RoleMenuMap, RoleMeta, UserRole } from '../types';

const ROLE_STORAGE_KEY = 'mdms_active_role';

export const ROLE_META: Record<UserRole, RoleMeta> = {
  'end-user': {
    role: 'end-user',
    label: 'navigation.endUser',
    defaultPath: '/user/dashboard',
    badgeText: 'navigation.customerPortal',
  },
  zone: {
    role: 'zone',
    label: 'navigation.zoneAdmin',
    defaultPath: '/zone/dashboard',
    badgeText: 'navigation.zoneOperations',
  },
  enterprise: {
    role: 'enterprise',
    label: 'navigation.enterprise',
    defaultPath: '/enterprise/dashboard',
    badgeText: 'navigation.enterpriseAdmin',
  },
};

export const ROLE_MENU_CONFIG: RoleMenuMap = {
  'end-user': [
    { id: 'user-dashboard', label: 'navigation.dashboard', path: '/user/dashboard', icon: 'dashboard' },
    { id: 'user-bills', label: 'navigation.billsAndPayments', path: '/user/bills', icon: 'bills' },
    { id: 'user-meter-data', label: 'navigation.meterData', path: '/user/meter-data', icon: 'meter-data' },
    { id: 'user-alerts', label: 'navigation.alerts', path: '/user/alerts', icon: 'alerts' },
  ],
  zone: [
    { id: 'zone-dashboard', label: 'navigation.dashboard', path: '/zone/dashboard', icon: 'dashboard' },
    { id: 'zone-meters', label: 'navigation.meterManagement', path: '/zone/meters', icon: 'meters' },
    { id: 'zone-users', label: 'navigation.userManagement', path: '/zone/users', icon: 'users' },
    { id: 'zone-reports', label: 'navigation.reportsAndAnalytics', path: '/zone/reports', icon: 'reports' },
    { id: 'zone-alerts', label: 'navigation.alerts', path: '/zone/alerts', icon: 'alerts' },
    { id: 'zone-settings', label: 'navigation.settings', path: '/zone/settings', icon: 'settings' },
  ],
  enterprise: [
    { id: 'ent-dashboard', label: 'navigation.dashboard', path: '/enterprise/dashboard', icon: 'dashboard' },
    { id: 'ent-zones', label: 'navigation.zoneManagement', path: '/enterprise/zones', icon: 'zones' },
    { id: 'ent-meters', label: 'navigation.meterManagement', path: '/enterprise/meters', icon: 'meters' },
    { id: 'ent-users', label: 'navigation.userAndRoleManagement', path: '/enterprise/users', icon: 'users' },
    { id: 'ent-reports', label: 'navigation.reportsAndAnalytics', path: '/enterprise/reports', icon: 'reports' },
    { id: 'ent-alerts', label: 'navigation.alerts', path: '/enterprise/alerts', icon: 'alerts' },
    { id: 'ent-audit-logs', label: 'navigation.auditLogs', path: '/enterprise/audit-logs', icon: 'audit-logs' },
    { id: 'ent-permissions', label: 'Permissions Matrix', path: '/enterprise/permissions', icon: 'settings' },
    { id: 'ent-settings', label: 'navigation.settings', path: '/enterprise/settings', icon: 'settings' },
  ],
};

export function resolveRoleFromPath(pathname: string, fallback: UserRole): UserRole {
  if (pathname.startsWith('/user')) {
    return 'end-user';
  }
  if (pathname.startsWith('/zone')) {
    return 'zone';
  }
  if (pathname.startsWith('/enterprise')) {
    return 'enterprise';
  }
  return fallback;
}

export function getStoredRole(): UserRole {
  if (typeof window === 'undefined') {
    return 'end-user';
  }
  const saved = window.localStorage.getItem(ROLE_STORAGE_KEY);
  if (saved === 'end-user' || saved === 'zone' || saved === 'enterprise') {
    return saved;
  }
  return 'end-user';
}

export function setStoredRole(role: UserRole): void {
  if (typeof window !== 'undefined') {
    window.localStorage.setItem(ROLE_STORAGE_KEY, role);
  }
}

export function getAlertsPathForRole(role: UserRole): string {
  if (role === 'end-user') {
    return '/user/alerts';
  }
  if (role === 'zone') {
    return '/zone/alerts';
  }
  return '/enterprise/alerts';
}
