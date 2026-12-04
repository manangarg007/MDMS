import { useCallback, useEffect, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { NotificationItem } from '../../../shared/types';
import { getNotifications, getUnreadCount } from '../services/notificationService';

interface NotificationsState {
  resolvedKey: string;
  notifications: NotificationItem[];
  unreadCount: number;
  error: string | null;
}

export function useNotifications(unreadOnly: boolean) {
  const { user } = useAuth();
  const userId = user?.id;
  const [reloadCount, setReloadCount] = useState(0);
  const requestKey = `${userId ?? ''}-${unreadOnly ? 'unread' : 'all'}-${reloadCount}`;

  const [state, setState] = useState<NotificationsState>({
    resolvedKey: '',
    notifications: [],
    unreadCount: 0,
    error: null,
  });

  const reload = useCallback(() => {
    setReloadCount((prev) => prev + 1);
  }, []);

  useEffect(() => {
    if (!userId) return;
    let active = true;
    const controller = new AbortController();

    Promise.all([
      getNotifications({ userId, unreadOnly, signal: controller.signal }),
      getUnreadCount(userId, controller.signal),
    ])
      .then(([notifications, unreadCount]) => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          notifications,
          unreadCount,
          error: null,
        });
      })
      .catch(() => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          notifications: [],
          unreadCount: 0,
          error: 'Unable to load notifications.',
        });
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [unreadOnly, requestKey, userId]);

  const loading = Boolean(userId && state.resolvedKey !== requestKey);

  return {
    notifications: state.resolvedKey === requestKey ? state.notifications : [],
    unreadCount: state.resolvedKey === requestKey ? state.unreadCount : 0,
    loading,
    error: loading ? null : state.error,
    reload,
  };
}
