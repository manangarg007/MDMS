import http from '../../../services/http';
import { sendPasswordResetEmail } from '../../../services/mailService';
import type { PasswordResetToken, User } from '../../../shared/types';

interface StoredAuthUser extends User {
  password: string;
}

const PASSWORD_ITERATIONS = 120_000;
const RESET_TOKEN_TTL_MS = 30 * 60 * 1000;

export type AuthErrorCode = 'unknown-email' | 'wrong-password' | 'deactivated';
export type ResetTokenFailureReason = 'not-found' | 'used' | 'expired';

export type ResetTokenValidationResult =
  | { valid: true; record: PasswordResetToken }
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

function createRandomToken(): string {
  if (typeof window !== 'undefined' && window.crypto?.randomUUID) {
    return window.crypto.randomUUID();
  }
  return `prt-${Date.now()}-${Math.random().toString(36).slice(2, 12)}`;
}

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

export async function matchesPassword(password: string, encodedHash: string): Promise<boolean> {
  const [algorithm, iterationsValue, salt, expectedHash] = encodedHash.split('$');
  const iterations = Number(iterationsValue);
  if (
    algorithm !== 'pbkdf2-sha256' ||
    !Number.isInteger(iterations) ||
    iterations < 1 ||
    !salt ||
    !/^[a-f\d]{64}$/i.test(expectedHash ?? '')
  ) {
    return false;
  }

  const key = await window.crypto.subtle.importKey(
    'raw',
    new TextEncoder().encode(password),
    'PBKDF2',
    false,
    ['deriveBits'],
  );
  const bits = await window.crypto.subtle.deriveBits(
    { name: 'PBKDF2', hash: 'SHA-256', salt: new TextEncoder().encode(salt), iterations },
    key,
    256,
  );
  const actualHash = Array.from(new Uint8Array(bits), (byte) => byte.toString(16).padStart(2, '0')).join('');
  return actualHash === expectedHash.toLowerCase();
}

export async function authenticate(email: string, password: string): Promise<User> {
  const response = await http.get<StoredAuthUser[]>('/users');
  const normalizedEmail = email.trim().toLowerCase();
  const account = response.data.find((user) => user.email.toLowerCase() === normalizedEmail);
  if (!account) {
    throw new AuthError('unknown-email');
  }
  if (account.status === 'deactivated' || account.deactivatedAt) {
    throw new AuthError('deactivated');
  }
  if (!(await matchesPassword(password, account.password))) {
    throw new AuthError('wrong-password');
  }

  const { password: _password, ...user } = account;
  void _password;
  return user;
}

export async function changePassword(
  userId: string,
  currentPassword: string,
  newPassword: string,
): Promise<void> {
  const response = await http.get<StoredAuthUser>(`/users/${encodeURIComponent(userId)}`);
  if (!(await matchesPassword(currentPassword, response.data.password))) {
    throw new Error('The current password is incorrect.');
  }

  const password = await hashPassword(newPassword);
  await http.patch(`/users/${encodeURIComponent(userId)}`, { password });
}

export async function requestPasswordReset(email: string): Promise<void> {
  const normalizedEmail = email.trim().toLowerCase();
  if (!normalizedEmail) return;

  const response = await http.get<StoredAuthUser[]>('/users');
  const account = response.data.find((user) => user.email.toLowerCase() === normalizedEmail);

  // Never reveal whether the email exists or is active.
  if (!account || account.status === 'deactivated' || account.deactivatedAt) {
    return;
  }

  const token = createRandomToken();
  const expiry = new Date(Date.now() + RESET_TOKEN_TTL_MS).toISOString();

  await http.post<PasswordResetToken>('/passwordResetTokens', {
    token,
    user: account.id,
    expiry,
    used: false,
  });

  await sendPasswordResetEmail({
    to: account.email,
    name: account.name,
    token,
    expiresInMinutes: 30,
  });
}

export async function validateResetToken(
  token: string,
  signal?: AbortSignal,
): Promise<ResetTokenValidationResult> {
  const trimmed = token.trim();
  if (!trimmed) {
    return { valid: false, reason: 'not-found' };
  }

  const response = await http.get<PasswordResetToken[]>('/passwordResetTokens', {
    params: { token: trimmed },
    signal,
  });

  const record = response.data.find((item) => item.token === trimmed);
  if (!record) {
    return { valid: false, reason: 'not-found' };
  }
  if (record.used) {
    return { valid: false, reason: 'used' };
  }
  if (Number.isNaN(new Date(record.expiry).getTime()) || new Date(record.expiry).getTime() <= Date.now()) {
    return { valid: false, reason: 'expired' };
  }

  return { valid: true, record };
}

export async function resetPasswordWithToken(
  token: string,
  newPassword: string,
): Promise<void> {
  const validation = await validateResetToken(token);
  if (!validation.valid) {
    throw new ResetTokenError(validation.reason);
  }

  const { record } = validation;
  const hashedPassword = await hashPassword(newPassword);

  await http.patch(`/users/${encodeURIComponent(record.user)}`, {
    password: hashedPassword,
  });

  await http.patch(`/passwordResetTokens/${encodeURIComponent(record.id)}`, {
    used: true,
  });
}
