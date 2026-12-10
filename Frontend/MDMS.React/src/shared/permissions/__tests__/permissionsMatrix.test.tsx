import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ProtectedRoute } from '../../../app/ProtectedRoute';
import EnterprisePermissionsPage from '../../../features/enterprise/pages/EnterprisePermissionsPage';
import { ToastProvider } from '../../components';
import type { User } from '../../types';
import {
  canAccessPath,
  DEFAULT_PERMISSIONS_MATRIX,
  hasRolePermission,
  PERMISSIONS_STORAGE_KEY,
  resetPermissionsMatrix,
  savePermissionsMatrix,
} from '../permissionsMatrix';

let mockUser: User | null = null;
const mockLogout = vi.fn();

vi.mock('../../../features/auth/AuthContext', () => ({
  useAuth: () => ({
    user: mockUser,
    logout: mockLogout,
  }),
}));

describe('Enterprise Permissions Matrix', () => {
  beforeEach(() => {
    window.localStorage.removeItem(PERMISSIONS_STORAGE_KEY);
    resetPermissionsMatrix();
    mockLogout.mockReset();
    mockUser = null;
  });

  it('provides expected default role permissions', () => {
    expect(hasRolePermission('end-user', 'bills.view')).toBe(true);
    expect(hasRolePermission('end-user', 'zones.manage')).toBe(false);
    expect(hasRolePermission('zone', 'reports.view')).toBe(true);
    expect(hasRolePermission('enterprise', 'permissions.manage')).toBe(true);
    expect(canAccessPath('zone', '/zone/reports')).toBe(true);
  });

  it('redirects to /access-denied when ProtectedRoute denies a toggled-off permission', () => {
    const updated = {
      ...DEFAULT_PERMISSIONS_MATRIX,
      zone: {
        ...DEFAULT_PERMISSIONS_MATRIX.zone,
        'reports.view': false,
      },
    };
    savePermissionsMatrix(updated);

    mockUser = {
      id: 'za-1',
      code: 'ZA01',
      name: 'Zone Admin',
      email: 'zone.z01@mdms.in',
      role: 'zone',
      status: 'active',
    };

    render(
      <MemoryRouter initialEntries={['/zone/reports']}>
        <Routes>
          <Route path="/access-denied" element={<div>Access Denied Screen</div>} />
          <Route element={<ProtectedRoute allowedRoles={['zone']} />}>
            <Route path="/zone/reports" element={<div>Zone Reports</div>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    );

    expect(screen.getByText('Access Denied Screen')).toBeInTheDocument();
    expect(screen.queryByText('Zone Reports')).not.toBeInTheDocument();
    expect(mockLogout).not.toHaveBeenCalled();
  });

  it('allows Enterprise Admin to toggle, save, and reset role permissions', () => {
    render(
      <ToastProvider>
        <EnterprisePermissionsPage />
      </ToastProvider>,
    );

    const checkbox = screen.getByLabelText('View Reports & Analytics for Zone Admin') as HTMLInputElement;
    expect(checkbox.checked).toBe(true);

    fireEvent.click(checkbox);
    expect(checkbox.checked).toBe(false);

    fireEvent.click(screen.getByRole('button', { name: 'Save Permissions' }));
    expect(hasRolePermission('zone', 'reports.view')).toBe(false);

    fireEvent.click(screen.getByRole('button', { name: 'Reset to Defaults' }));
    expect(hasRolePermission('zone', 'reports.view')).toBe(true);
  });
});
