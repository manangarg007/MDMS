import { backendHttp } from './http';
import type { PagedResultDto } from './api/contracts';
import type { MailMessage } from '../shared/types';

const DEFAULT_FROM = import.meta.env.VITE_MAIL_FROM || 'noreply@mdms.in';

interface BackendMailMessageDto {
  id: string;
  toEmail: string;
  subject: string;
  body: string;
  type: string;
  resetUrl?: string | null;
  sentAtUtc: string;
  isRead: boolean;
}

function mapMailMessage(dto: BackendMailMessageDto): MailMessage {
  return {
    id: dto.id,
    to: dto.toEmail,
    from: DEFAULT_FROM,
    subject: dto.subject,
    body: dto.body,
    type: dto.type === 'password-reset' ? 'password-reset' : 'credentials',
    resetUrl: dto.resetUrl ?? undefined,
    createdAt: dto.sentAtUtc,
    read: dto.isRead,
  };
}

export async function getMailboxMessages(signal?: AbortSignal): Promise<MailMessage[]> {
  const response = await backendHttp.get<PagedResultDto<BackendMailMessageDto>>('/api/mails', {
    params: { page: 1, pageSize: 100 },
    signal,
  });
  return response.data.items.map(mapMailMessage);
}

export async function markMailAsRead(mailId: string): Promise<MailMessage> {
  const response = await backendHttp.patch<BackendMailMessageDto>(
    `/api/mails/${encodeURIComponent(mailId)}/read`,
  );
  return mapMailMessage(response.data);
}

export async function deleteMailboxMessage(mailId: string): Promise<void> {
  await backendHttp.delete(`/api/mails/${encodeURIComponent(mailId)}`);
}
