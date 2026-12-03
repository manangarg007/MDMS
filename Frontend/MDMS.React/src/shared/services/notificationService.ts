import http, { backendHttp } from '../../services/http';
import type { PagedResultDto } from '../../services/api/contracts';
import type { NotificationItem, NotificationType } from '../types';

interface BackendNotificationDto {
  id: string;
  code: string;
  userId: string;
  type: string;
  title: string;
  message: string;
  isRead: boolean;
  createdAtUtc: string;
  readAtUtc?: string | null;
}

function mapNotificationType(type: string): NotificationType {
  switch (type) {
    case 'BillGenerated':
    case 'bill_generated':
      return 'bill_generated';
    case 'PaymentDue':
    case 'payment_due':
      return 'payment_due';
    case 'PaymentReceived':
    case 'payment_received':
      return 'payment_received';
    case 'HighConsumption':
    case 'high_consumption':
      return 'high_consumption';
    default:
      return 'maintenance';
  }
}

function mapNotification(dto: BackendNotificationDto): NotificationItem {
  return {
    id: dto.id,
    userId: dto.userId,
    type: mapNotificationType(dto.type),
    title: dto.title,
    message: dto.message,
    createdAt: dto.createdAtUtc,
    read: dto.isRead,
  };
}

export interface GetNotificationsParams {
  userId: string;
  unreadOnly?: boolean;
  limit?: number;
  signal?: AbortSignal;
}

export async function getNotifications({
  userId,
  unreadOnly = false,
  limit,
  signal,
}: GetNotificationsParams): Promise<NotificationItem[]> {
  const response = await backendHttp.get<PagedResultDto<BackendNotificationDto>>(
    '/api/notifications',
    {
      params: {
        userId,
        unreadOnly: unreadOnly ? true : undefined,
        page: 1,
        pageSize: limit ?? 20,
      },
      signal,
    },
  );
  return response.data.items.map(mapNotification);
}

export async function getUnreadCount(userId: string, signal?: AbortSignal): Promise<number> {
  const response = await backendHttp.get<PagedResultDto<BackendNotificationDto>>(
    '/api/notifications',
    {
      params: {
        userId,
        unreadOnly: true,
        page: 1,
        pageSize: 1,
      },
      signal,
    },
  );
  return response.data.totalCount;
}

export async function markNotificationRead(id: string): Promise<NotificationItem> {
  const response = await http.patch<NotificationItem>(
    `/notifications/${encodeURIComponent(id)}`,
    { read: true },
  );
  return response.data;
}

export async function markAllNotificationsRead(userId: string): Promise<void> {
  const unread = await getNotifications({ userId, unreadOnly: true });
  await Promise.all(unread.map(({ id }) => markNotificationRead(id)));
}
