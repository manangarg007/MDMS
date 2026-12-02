import http from '../../services/http';
import type { NotificationItem } from '../types';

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
  const response = await http.get<NotificationItem[]>('/notifications', {
    params: {
      userId,
      _sort: '-createdAt',
      ...(limit ? { _limit: limit } : {}),
      ...(unreadOnly ? { read: false } : {}),
    },
    signal,
  });
  return response.data;
}

export async function getUnreadCount(userId: string, signal?: AbortSignal): Promise<number> {
  const notifications = await getNotifications({ userId, unreadOnly: true, signal });
  return notifications.length;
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
