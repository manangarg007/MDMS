import axios from 'axios';
import { backendHttp } from '../../../services/http';
import type { PasswordResetToken, User, UserRole, UserStatus } from '../../../shared/types';

export type AuthErrorCode = 'unknown-email' | 'wrong-password' | 'deactivated';
export type ResetTokenFailureReason = 'not-found' | 'used' | 'expired';

export type ResetTokenValidationResult =
  | { valid: true; record?: PasswordResetToken }
  | { valid: false; reason: ResetTokenFailureReason };

interface BackendAuthUserDto {
  id: string;
  code: string;
  name: string;
  email: string;
  phone?: string | null;
  role: string;
  status: string;
  zoneId?: string | null;
  zoneName?: string | null;
  createdAtUtc: string;
}

interface BackendLoginResponseDto {
  accessToken: string;
  expiresAtUtc: string;
  user: BackendAuthUserDto;
}

interface BackendValidateResetTokenResponseDto {
  valid: boolean;
  reason?: string | null;
}

interface ProblemDetailsPayload {
  detail?: string;
  title?: string;
  code?: string;
}

export interface AuthSessionResult {
  user: User;
  accessToken: string;
}

export class AuthError extends Error {
  readonly code: AuthErrorCode;

  constructor(code: AuthErrorCode, message?: string, options?: ErrorOptions) {
    super(
      message ??
        (code === 'unknown-email'
          ? 'No account was found with that email address.'
          : code === 'wrong-password'
            ? 'The password you entered is incorrect.'
            : 'This account is deactivated. Contact your administrator.'),
      options,
    );
    this.name = 'AuthError';
    this.code = code;
  }
}

export class ResetTokenError extends Error {
  readonly reason: ResetTokenFailureReason;

  constructor(reason: ResetTokenFailureReason, message?: string, options?: ErrorOptions) {
    super(
      message ??
        (reason === 'used'
          ? 'This password reset link has already been used.'
          : reason === 'expired'
            ? 'This password reset link has expired.'
            : 'This password reset link is invalid.'),
      options,
    );
    this.name = 'ResetTokenError';
    this.reason = reason;
  }
}

const PASSWORD_ITERATIONS = 120_000;

function createRandomToken(): string {
  if (typeof window !== 'undefined' && window.crypto?.randomUUID) {
    return window.crypto.randomUUID();
  }
  return `prt-${Date.now()}-${Math.random().toString(36).slice(2, 12)}`;
}

/** Used by legacy password hashing helper; authentication is handled by MDMS.API. */
export async function hashPassword(password: string, customSalt?: string): Promise<string> {
  const salt = customSalt ?? createRandomToken();
  const key = await window.crypto.subtle.importKey(
    'raw',
    new TextEncoder().encode(password),
    'PBKDF2',
    false,
    ['deriveBits'],
  );
  const bits = await window.crypto.subtle.deriveBits(
    { name: 'PBKDF2', hash: 'SHA-256', salt: new TextEncoder().encode(salt), iterations: PASSWORD_ITERATIONS },
    key,
    256,
  );
  const hex = Array.from(new Uint8Array(bits), (byte) => byte.toString(16).padStart(2, '0')).join('');
  return `pbkdf2-sha256$${PASSWORD_ITERATIONS}$${salt}$${hex}`;
}

function mapRole(role: string): UserRole {
  switch (role) {
    case 'EnterpriseAdmin':
    case 'enterprise':
      return 'enterprise';
    case 'ZoneAdmin':
    case 'zone':
      return 'zone';
    default:
      return 'end-user';
  }
}

function mapStatus(status: string): UserStatus {
  return status === 'Deactivated' || status === 'deactivated' ? 'deactivated' : 'active';
}

function mapAuthUser(dto: BackendAuthUserDto): User {
  return {
    id: dto.id,
    name: dto.name,
    email: dto.email,
    phone: dto.phone ?? undefined,
    role: mapRole(dto.role),
    zoneId: dto.zoneId ?? undefined,
    zoneName: dto.zoneName ?? undefined,
    status: mapStatus(dto.status),
    createdAt: dto.createdAtUtc,
  };
}

function readProblemDetails(err: unknown): ProblemDetailsPayload | undefined {
  if (!axios.isAxiosError(err)) return undefined;
  const data = err.response?.data;
  if (typeof data === 'object' && data !== null) {
    return data as ProblemDetailsPayload;
  }
  return undefined;
}

function toResetFailureReason(reason?: string | null): ResetTokenFailureReason {
  if (reason === 'used' || reason === 'expired' || reason === 'not-found') {
    return reason;
  }
  return 'not-found';
}

export async function authenticate(email: string, password: string, rememberMe: boolean): Promise<AuthSessionResult> {
  try {
    const response = await backendHttp.post<BackendLoginResponseDto>('/api/auth/login', {
      email: email.trim(),
      password,
      rememberMe,
    });

    return {
      user: mapAuthUser(response.data.user),
      accessToken: response.data.accessToken,
    };
  } catch (err: unknown) {
    const problem = readProblemDetails(err);
    if (
      problem?.code === 'unknown-email' ||
      problem?.code === 'wrong-password' ||
      problem?.code === 'deactivated'
    ) {
      throw new AuthError(problem.code, problem.detail, { cause: err });
    }
    if (problem?.detail) {
      throw new Error(problem.detail, { cause: err });
    }
    throw err;
  }
}

export async function revokeAuthSession(): Promise<void> {
  try {
    await backendHttp.post('/api/auth/logout', {});
  } catch {
    // Clear the local session even when the API cannot be reached.
  }
}

export async function changePassword(
  _userId: string,
  currentPassword: string,
  newPassword: string,
): Promise<void> {
  try {
    await backendHttp.post('/api/auth/change-password', {
      currentPassword,
      newPassword,
    });
  } catch (err: unknown) {
    const problem = readProblemDetails(err);
    if (problem?.detail) {
      throw new Error(problem.detail, { cause: err });
    }
    throw err;
  }
}

export async function requestPasswordReset(email: string): Promise<void> {
  const normalizedEmail = email.trim();
  if (!normalizedEmail) return;

  try {
    await backendHttp.post('/api/auth/forgot-password', {
      email: normalizedEmail,
    });
  } catch (err: unknown) {
    const problem = readProblemDetails(err);
    if (problem?.detail) {
      throw new Error(problem.detail, { cause: err });
    }
    throw err;
  }
}

export async function validateResetToken(
  token: string,
  signal?: AbortSignal,
): Promise<ResetTokenValidationResult> {
  const trimmed = token.trim();
  if (!trimmed) {
    return { valid: false, reason: 'not-found' };
  }

  const response = await backendHttp.get<BackendValidateResetTokenResponseDto>(
    `/api/auth/reset-password/${encodeURIComponent(trimmed)}/validate`,
    { signal },
  );

  if (!response.data.valid) {
    return { valid: false, reason: toResetFailureReason(response.data.reason) };
  }

  return { valid: true };
}

export async function resetPasswordWithToken(
  token: string,
  newPassword: string,
): Promise<void> {
  try {
    await backendHttp.post('/api/auth/reset-password', {
      token: token.trim(),
      newPassword,
    });
  } catch (err: unknown) {
    const problem = readProblemDetails(err);
    if (
      problem?.code === 'not-found' ||
      problem?.code === 'used' ||
      problem?.code === 'expired'
    ) {
      throw new ResetTokenError(problem.code, problem.detail, { cause: err });
    }
    if (problem?.detail) {
      throw new Error(problem.detail, { cause: err });
    }
    throw err;
  }
}

export async function setupPasswordWithToken(token: string, newPassword: string): Promise<void> {
  try {
    await backendHttp.post('/api/auth/setup-password', { token, newPassword });
  } catch (err: unknown) {
    const problem = readProblemDetails(err);
    if (problem?.detail) {
      throw new Error(problem.detail, { cause: err });
    }
    throw err;
  }
}
