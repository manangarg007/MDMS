import http from '../../../services/http';
import type { User } from '../../../shared/types';

interface StoredAuthUser extends User {
  password: string;
}

export type AuthErrorCode = 'unknown-email' | 'wrong-password' | 'deactivated';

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

async function matchesPassword(password: string, encodedHash: string): Promise<boolean> {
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
