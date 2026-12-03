import { backendHttp } from '../../../services/http';
import type { User } from '../../../shared/types';

export type AuthErrorCode = 'unknown-email' | 'wrong-password' | 'deactivated';
export type ResetTokenFailureReason = 'not-found' | 'used' | 'expired';

export type ResetTokenValidationResult =
  | { valid: true; record: Record<string, unknown> }
  | { valid: false; reason: ResetTokenFailureReason };

export class AuthError extends Error {
  readonly code: AuthErrorCode;

  constructor(code: AuthErrorCode) {
    super(
      code === 'unknown-email'
        ? 'No account was found with that email address.'
        : code === 'wrong-password'
          ? 'The password you entered is incorrect.'
          : 'This account is deactivated. Contact your administrator.',
    );
    this.name = 'AuthError';
    this.code = code;
  }
}

export class ResetTokenError extends Error {
  readonly reason: ResetTokenFailureReason;

  constructor(reason: ResetTokenFailureReason) {
    super(
      reason === 'used'
        ? 'This password reset link has already been used.'
        : reason === 'expired'
          ? 'This password reset link has expired.'
          : 'This password reset link is invalid.',
    );
    this.name = 'ResetTokenError';
    this.reason = reason;
  }
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  user: User;
  token?: string;
}

export async function authenticate(email: string, password: string): Promise<User> {
  const response = await backendHttp.post<{ user: User }>('/api/auth/login', { email, password });
  const user = response.data.user;
  if (!user) {
    throw new AuthError('unknown-email');
  }
  // In a real app you would also verify password here; the minimal endpoint
  // above checks a hard‑coded demo account.
  return user;
}

export async function changePassword(
  userId: string,
  currentPassword: string,
  newPassword: string,
): Promise<void> {
  throw new Error('Password change not implemented for backend auth demo.');
}

export async function requestPasswordReset(email: string): Promise<void> {
  throw new Error('Password reset not implemented for backend auth demo.');
}

export async function validateResetToken(
  token: string,
  signal?: AbortSignal,
): Promise<{ valid: boolean; reason?: ResetTokenFailureReason }> {
  throw new Error('Token validation not implemented for backend auth demo.');
}

export async function resetPasswordWithToken(
  token: string,
  newPassword: string,
): Promise<void> {
  throw new Error('Reset password with token not implemented for backend auth demo.');
}