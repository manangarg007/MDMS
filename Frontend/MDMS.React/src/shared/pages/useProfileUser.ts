import { useCallback, useEffect, useState } from 'react';
import { getUserById } from '../../features/end-user/services/profileService';
import { getStoredRole } from '../routes';
import type { User } from '../types';
import { useAuth } from '../../features/auth/AuthContext';

interface ProfileUserState {
  resolvedKey: string;
  user: User | null;
  error: string | null;
}

export function useProfileUser() {
  const { user: sessionUser } = useAuth();
  const role = sessionUser?.role ?? getStoredRole();
  const userId = sessionUser?.id;
  const [reloadCount, setReloadCount] = useState(0);
  const requestKey = `${userId}-${reloadCount}`;

  const [state, setState] = useState<ProfileUserState>({
    resolvedKey: '',
    user: null,
    error: null,
  });

  const reload = useCallback(() => {
    setReloadCount((prev) => prev + 1);
  }, []);

  useEffect(() => {
    if (!userId) return;
    let active = true;
    const controller = new AbortController();

    getUserById(userId, controller.signal)
      .then((user) => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          user,
          error: null,
        });
      })
      .catch(() => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          user: null,
          error: 'Unable to load profile details.',
        });
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [userId, requestKey]);

  const loading = Boolean(userId && state.resolvedKey !== requestKey);

  return {
    role,
    user: state.resolvedKey === requestKey && state.user ? { ...sessionUser, ...state.user } : null,
    loading,
    error: loading ? null : state.error,
    reload,
  };
}
