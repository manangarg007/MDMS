import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ThemeProvider } from '../../../../shared/theme';
import LoginPage from '../LoginPage';

const mockLogin = vi.fn();
const mockShowToast = vi.fn();

vi.mock('../../AuthContext', () => ({
  useAuth: () => ({
    login: mockLogin,
  }),
}));

vi.mock('../../../../shared/components', async () => {
  const actual = await vi.importActual<typeof import('../../../../shared/components')>(
    '../../../../shared/components',
  );
  return {
    ...actual,
    useToast: () => ({
      showToast: mockShowToast,
    }),
  };
});

describe('LoginPage form validation', () => {
  beforeEach(() => {
    mockLogin.mockReset();
    mockShowToast.mockReset();
  });

  it('shows required validation messages when submitted empty', () => {
    render(
      <ThemeProvider>
        <MemoryRouter>
          <LoginPage />
        </MemoryRouter>
      </ThemeProvider>,
    );

    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(screen.getByText('Email is required.')).toBeInTheDocument();
    expect(screen.getByText('Password is required.')).toBeInTheDocument();
    expect(mockLogin).not.toHaveBeenCalled();
  });

  it('shows invalid email error when email format is wrong', () => {
    render(
      <ThemeProvider>
        <MemoryRouter>
          <LoginPage />
        </MemoryRouter>
      </ThemeProvider>,
    );

    fireEvent.change(screen.getByLabelText(/Email address/i), {
      target: { value: 'not-an-email' },
    });
    fireEvent.change(screen.getByLabelText(/Password/i, { selector: 'input' }), {
      target: { value: 'MdmsDemo123!' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    expect(screen.getByText(/valid email/i)).toBeInTheDocument();
    expect(mockLogin).not.toHaveBeenCalled();
  });

  it('submits valid credentials and shows success toast', async () => {
    mockLogin.mockResolvedValueOnce(undefined);

    render(
      <ThemeProvider>
        <MemoryRouter>
          <LoginPage />
        </MemoryRouter>
      </ThemeProvider>,
    );

    fireEvent.change(screen.getByLabelText(/Email address/i), {
      target: { value: 'enterprise.admin@mdms.in' },
    });
    fireEvent.change(screen.getByLabelText(/Password/i, { selector: 'input' }), {
      target: { value: 'MdmsDemo123!' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Sign in' }));

    await waitFor(() => {
      expect(mockLogin).toHaveBeenCalledWith('enterprise.admin@mdms.in', 'MdmsDemo123!', false);
    });
    expect(mockShowToast).toHaveBeenCalledWith({
      type: 'success',
      message: 'Signed in successfully.',
    });
  });
});
