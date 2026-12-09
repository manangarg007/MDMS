import { useCallback } from 'react';
import { usePolling } from '../../../shared/hooks/usePolling';
import { useAuth } from '../../auth/AuthContext';
import { getNotifications, getUnreadCount } from '../services/notificationService';

export function useNotifications(unreadOnly: boolean) {
  const { user } = useAuth();
  const userId = user?.id ?? '';
  const load = useCallback(async (signal: AbortSignal) => {
    const notifications = await getNotifications({ userId, unreadOnly, signal });
    const unreadCount = await getUnreadCount(userId, signal);
    return { notifications, unreadCount };
  }, [unreadOnly, userId]);
  const result = usePolling(userId ? load : null, 30_000);

  return {
    notifications: result.data?.notifications ?? [],
    unreadCount: result.data?.unreadCount ?? 0,
    loading: result.loading,
    error: result.data ? null : result.error?.message ?? null,
    reload: result.refresh,
  };
}
