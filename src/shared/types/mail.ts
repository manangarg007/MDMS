export type MailType = 'credentials' | 'password-reset';

export interface MailMessage {
  id: string;
  to: string;
  from: string;
  subject: string;
  body: string;
  type: MailType;
  resetUrl?: string;
  createdAt: string;
  read: boolean;
}

export interface PasswordResetToken {
  id: string;
  token: string;
  user: string;
  expiry: string;
  used: boolean;
}
