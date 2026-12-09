import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { User } from '../../shared/types';
import { ProtectedRoute } from '../ProtectedRoute';

const mockLogout = vi.fn();
let mockUser: User | null = null;

vi.mock('../../features/auth/AuthContext', () => ({
  useAuth: () => ({
    user: mockUser,
    logout: mockLogout,
  }),
}));

describe('ProtectedRoute', () => {
  beforeEach(() => {
    mockLogout.mockReset();
    mockUser = null;
  });

  it('redirects unauthenticated users to /login', () => {
    render(
      <MemoryRouter initialEntries={['/enterprise/zones']}>
        <Routes>
          <Route path="/login" element={<div>Login Screen</div>} />
          <Route element={<ProtectedRoute allowedRoles={['enterprise']} />}>
            <Route path="/enterprise/zones" element={<div>Enterprise Zones</div>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    );

    expect(screen.getByText('Login Screen')).toBeInTheDocument();
    expect(screen.queryByText('Enterprise Zones')).not.toBeInTheDocument();
    expect(mockLogout).not.toHaveBeenCalled();
  });

  it('signs out and redirects when authenticated user has an unauthorized role', () => {
    mockUser = {
      id: 'u-1',
      code: 'U001',
      name: 'Customer',
      email: 'u001@customers.mdms.in',
      role: 'end-user',
      status: 'active',
    };

    render(
      <MemoryRouter initialEntries={['/enterprise/zones']}>
        <Routes>
          <Route path="/login" element={<div>Login Screen</div>} />
          <Route element={<ProtectedRoute allowedRoles={['enterprise']} />}>
            <Route path="/enterprise/zones" element={<div>Enterprise Zones</div>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    );

    expect(screen.getByText('Login Screen')).toBeInTheDocument();
    expect(screen.queryByText('Enterprise Zones')).not.toBeInTheDocument();
    expect(mockLogout).toHaveBeenCalledTimes(1);
  });

  it('renders child route when user role is in allowedRoles', () => {
    mockUser = {
      id: 'e-1',
      code: 'E01',
      name: 'Enterprise Admin',
      email: 'enterprise.admin@mdms.in',
      role: 'enterprise',
      status: 'active',
    };

    render(
      <MemoryRouter initialEntries={['/enterprise/zones']}>
        <Routes>
          <Route path="/login" element={<div>Login Screen</div>} />
          <Route element={<ProtectedRoute allowedRoles={['enterprise']} />}>
            <Route path="/enterprise/zones" element={<div>Enterprise Zones</div>} />
          </Route>
        </Routes>
      </MemoryRouter>,
    );

    expect(screen.getByText('Enterprise Zones')).toBeInTheDocument();
    expect(mockLogout).not.toHaveBeenCalled();
  });
});
