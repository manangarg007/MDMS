import type { UserRole } from '../types';

export type PermissionKey =
  | 'dashboard.view'
  | 'bills.view'
  | 'bills.pay'
  | 'meterData.view'
  | 'alerts.view'
  | 'alerts.manage'
  | 'meters.manage'
  | 'users.manage'
  | 'zones.manage'
  | 'reports.view'
  | 'auditLogs.view'
  | 'settings.manage'
  | 'permissions.manage';

export type RolePermissions = Record<PermissionKey, boolean>;
export type PermissionsMatrix = Record<UserRole, RolePermissions>;

export interface PermissionDefinition {
  key: PermissionKey;
  label: string;
  description: string;
  category: 'Core' | 'Operations' | 'Governance';
  lockedForEnterprise?: boolean;
}

export const PERMISSIONS_STORAGE_KEY = 'mdms_permissions_matrix_v1';
export const PERMISSIONS_UPDATED_EVENT = 'mdms:permissions-matrix-updated';

export const PERMISSION_DEFINITIONS: readonly PermissionDefinition[] = [
  {
    key: 'dashboard.view',
    label: 'View Dashboard',
    description: 'Access role summary metrics and consumption charts.',
    category: 'Core',
  },
  {
    key: 'bills.view',
    label: 'View Bills & Statements',
    description: 'View monthly bills, tariff breakdowns, and PDFs.',
    category: 'Core',
  },
  {
    key: 'bills.pay',
    label: 'Pay Bills',
    description: 'Initiate bill payments and download receipts.',
    category: 'Core',
  },
  {
    key: 'meterData.view',
    label: 'View Meter Readings',
    description: 'Inspect historical and daily meter consumption readings.',
    category: 'Core',
  },
  {
    key: 'alerts.view',
    label: 'View Alerts',
    description: 'Read meter and zone threshold alerts.',
    category: 'Operations',
  },
  {
    key: 'alerts.manage',
    label: 'Manage Alert Lifecycle',
    description: 'Acknowledge and resolve threshold alerts.',
    category: 'Operations',
  },
  {
    key: 'meters.manage',
    label: 'Manage Meters & CSV',
    description: 'Create, edit, deactivate, import, and export meters.',
    category: 'Operations',
  },
  {
    key: 'users.manage',
    label: 'Manage Users & Customers',
    description: 'Create, edit, and activate/deactivate users or customers.',
    category: 'Operations',
  },
  {
    key: 'zones.manage',
    label: 'Manage Zones',
    description: 'Create, edit, and activate/deactivate distribution zones.',
    category: 'Governance',
  },
  {
    key: 'reports.view',
    label: 'View Reports & Analytics',
    description: 'Generate consumption and billing reports.',
    category: 'Governance',
  },
  {
    key: 'auditLogs.view',
    label: 'View Audit Logs',
    description: 'Inspect organization-wide security and operational audit logs.',
    category: 'Governance',
  },
  {
    key: 'settings.manage',
    label: 'Manage Settings',
    description: 'Update zone or global enterprise configuration.',
    category: 'Governance',
    lockedForEnterprise: true,
  },
  {
    key: 'permissions.manage',
    label: 'Manage Permissions Matrix',
    description: 'Grant or deny role permissions across the workspace.',
    category: 'Governance',
    lockedForEnterprise: true,
  },
];

export const DEFAULT_PERMISSIONS_MATRIX: PermissionsMatrix = {
  'end-user': {
    'dashboard.view': true,
    'bills.view': true,
    'bills.pay': true,
    'meterData.view': true,
    'alerts.view': true,
    'alerts.manage': false,
    'meters.manage': false,
    'users.manage': false,
    'zones.manage': false,
    'reports.view': false,
    'auditLogs.view': false,
    'settings.manage': false,
    'permissions.manage': false,
  },
  zone: {
    'dashboard.view': true,
    'bills.view': false,
    'bills.pay': false,
    'meterData.view': true,
    'alerts.view': true,
    'alerts.manage': true,
    'meters.manage': true,
    'users.manage': true,
    'zones.manage': false,
    'reports.view': true,
    'auditLogs.view': false,
    'settings.manage': true,
    'permissions.manage': false,
  },
  enterprise: {
    'dashboard.view': true,
    'bills.view': true,
    'bills.pay': false,
    'meterData.view': true,
    'alerts.view': true,
    'alerts.manage': true,
    'meters.manage': true,
    'users.manage': true,
    'zones.manage': true,
    'reports.view': true,
    'auditLogs.view': true,
    'settings.manage': true,
    'permissions.manage': true,
  },
};

function cloneDefaults(): PermissionsMatrix {
  return {
    'end-user': { ...DEFAULT_PERMISSIONS_MATRIX['end-user'] },
    zone: { ...DEFAULT_PERMISSIONS_MATRIX.zone },
    enterprise: { ...DEFAULT_PERMISSIONS_MATRIX.enterprise },
  };
}

function normalizeMatrix(raw: Partial<PermissionsMatrix> | null | undefined): PermissionsMatrix {
  const result = cloneDefaults();
  if (!raw || typeof raw !== 'object') return result;

  for (const role of ['end-user', 'zone', 'enterprise'] as const) {
    const incomingRole = raw[role];
    if (!incomingRole || typeof incomingRole !== 'object') continue;

    for (const def of PERMISSION_DEFINITIONS) {
      if (role === 'enterprise' && def.lockedForEnterprise) {
        result[role][def.key] = true;
        continue;
      }
      if (typeof incomingRole[def.key] === 'boolean') {
        result[role][def.key] = incomingRole[def.key];
      }
    }
  }

  return result;
}

export function loadPermissionsMatrix(): PermissionsMatrix {
  try {
    const raw = window.localStorage.getItem(PERMISSIONS_STORAGE_KEY);
    if (!raw) return cloneDefaults();
    return normalizeMatrix(JSON.parse(raw) as Partial<PermissionsMatrix>);
  } catch {
    return cloneDefaults();
  }
}

export function savePermissionsMatrix(matrix: PermissionsMatrix): PermissionsMatrix {
  const normalized = normalizeMatrix(matrix);
  try {
    window.localStorage.setItem(PERMISSIONS_STORAGE_KEY, JSON.stringify(normalized));
  } catch {
    // Keep going even if storage quota is unavailable.
  }
  window.dispatchEvent(new Event(PERMISSIONS_UPDATED_EVENT));
  return normalized;
}

export function resetPermissionsMatrix(): PermissionsMatrix {
  const defaults = cloneDefaults();
  try {
    window.localStorage.removeItem(PERMISSIONS_STORAGE_KEY);
  } catch {
    // Ignore storage removal errors.
  }
  window.dispatchEvent(new Event(PERMISSIONS_UPDATED_EVENT));
  return defaults;
}

export function hasRolePermission(
  role: UserRole,
  permission: PermissionKey,
  matrix: PermissionsMatrix = loadPermissionsMatrix(),
): boolean {
  return Boolean(matrix[role]?.[permission]);
}

export function resolveRequiredPermissionForPath(pathname: string): PermissionKey | null {
  const normalized = pathname.toLowerCase();
  if (normalized === '/profile') return null;
  if (normalized.endsWith('/dashboard')) return 'dashboard.view';
  if (normalized.startsWith('/user/bills')) return 'bills.view';
  if (normalized.startsWith('/user/meter-data')) return 'meterData.view';
  if (normalized.endsWith('/alerts')) return 'alerts.view';
  if (normalized.startsWith('/zone/meters') || normalized.startsWith('/enterprise/meters')) return 'meters.manage';
  if (normalized.startsWith('/zone/users') || normalized.startsWith('/enterprise/users')) return 'users.manage';
  if (normalized.startsWith('/enterprise/zones')) return 'zones.manage';
  if (normalized.endsWith('/reports')) return 'reports.view';
  if (normalized.startsWith('/enterprise/audit-logs')) return 'auditLogs.view';
  if (normalized.endsWith('/settings')) return 'settings.manage';
  if (normalized.startsWith('/enterprise/permissions')) return 'permissions.manage';
  return null;
}

export function canAccessPath(
  role: UserRole,
  pathname: string,
  matrix: PermissionsMatrix = loadPermissionsMatrix(),
): boolean {
  const requiredPermission = resolveRequiredPermissionForPath(pathname);
  if (!requiredPermission) return true;
  return hasRolePermission(role, requiredPermission, matrix);
}
