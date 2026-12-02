import http from './http';
import type { MailMessage, MailType, UserRole } from '../shared/types';

const DEFAULT_FROM = import.meta.env.VITE_MAIL_FROM || 'noreply@mdms.in';
const DEFAULT_APP_URL = import.meta.env.VITE_APP_URL || 'http://localhost:5173';

export interface SendMailInput {
  to: string;
  subject: string;
  body: string;
  type: MailType;
  resetUrl?: string;
}

export interface SendCredentialsEmailInput {
  to: string;
  name: string;
  role: UserRole;
  zoneName?: string;
  temporaryPassword: string;
}

export interface SendPasswordResetEmailInput {
  to: string;
  name: string;
  token: string;
  expiresInMinutes?: number;
}

const ROLE_LABELS: Record<UserRole, string> = {
  enterprise: 'Enterprise Admin',
  zone: 'Zone Admin',
  'end-user': 'Customer',
};

export async function getMailboxMessages(signal?: AbortSignal): Promise<MailMessage[]> {
  const response = await http.get<MailMessage[]>('/mails', {
    params: { _sort: '-createdAt' },
    signal,
  });
  return response.data;
}

export async function markMailAsRead(mailId: string): Promise<MailMessage> {
  const response = await http.patch<MailMessage>(
    `/mails/${encodeURIComponent(mailId)}`,
    { read: true },
  );
  return response.data;
}

export async function deleteMailboxMessage(mailId: string): Promise<void> {
  await http.delete(`/mails/${encodeURIComponent(mailId)}`);
}

export async function sendMail(input: SendMailInput): Promise<MailMessage> {
  const payload: Omit<MailMessage, 'id'> = {
    to: input.to,
    from: DEFAULT_FROM,
    subject: input.subject,
    body: input.body,
    type: input.type,
    ...(input.resetUrl ? { resetUrl: input.resetUrl } : {}),
    createdAt: new Date().toISOString(),
    read: false,
  };

  const response = await http.post<MailMessage>('/mails', payload);
  return response.data;
}

export async function sendCredentialsEmail(
  input: SendCredentialsEmailInput,
): Promise<MailMessage> {
  const roleLabel = ROLE_LABELS[input.role];
  const zoneLine = input.zoneName ? `Assigned Zone: ${input.zoneName}\n` : '';
  const loginUrl = `${DEFAULT_APP_URL.replace(/\/$/, '')}/login`;

  const body = [
    `Hello ${input.name},`,
    '',
    `Your MDMS ${roleLabel} account has been provisioned.`,
    zoneLine.trimEnd(),
    `Login Email: ${input.to}`,
    `Temporary Password: ${input.temporaryPassword}`,
    `Sign in at: ${loginUrl}`,
    '',
    'For security, please update your password after signing in.',
  ]
    .filter((line, index, all) => !(line === '' && all[index - 1] === ''))
    .join('\n');

  return sendMail({
    to: input.to,
    subject: `Welcome to MDMS — Your ${roleLabel} Credentials`,
    body,
    type: 'credentials',
  });
}

export async function sendPasswordResetEmail(
  input: SendPasswordResetEmailInput,
): Promise<MailMessage> {
  const expiresInMinutes = input.expiresInMinutes ?? 30;
  const resetPath = `/reset-password/${encodeURIComponent(input.token)}`;
  const fullResetUrl = `${DEFAULT_APP_URL.replace(/\/$/, '')}${resetPath}`;

  const body = [
    `Hello ${input.name},`,
    '',
    'We received a request to reset your MDMS account password.',
    `Use the link below within ${expiresInMinutes} minutes to set a new password:`,
    fullResetUrl,
    '',
    'If you did not request this reset, you can safely ignore this email.',
  ].join('\n');

  return sendMail({
    to: input.to,
    subject: 'MDMS Password Reset Request',
    body,
    type: 'password-reset',
    resetUrl: resetPath,
  });
}
