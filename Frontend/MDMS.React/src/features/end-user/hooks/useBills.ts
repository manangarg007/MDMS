import { useCallback, useEffect, useState } from 'react';
import { useAuth } from '../../auth/AuthContext';
import type { Bill, BillStatus } from '../../../shared/types';
import { getBills } from '../services/billService';

export interface UseBillsOptions {
  status?: BillStatus;
  page: number;
  limit?: number;
}

interface BillsState {
  resolvedKey: string;
  bills: Bill[];
  total: number;
  error: string | null;
}

export function useBills({ status, page, limit = 10 }: UseBillsOptions) {
  const { user } = useAuth();
  const userId = user?.id;
  const [reloadCount, setReloadCount] = useState(0);
  const requestKey = `${userId ?? ''}-${status ?? 'all'}-${page}-${limit}-${reloadCount}`;

  const [state, setState] = useState<BillsState>({
    resolvedKey: '',
    bills: [],
    total: 0,
    error: null,
  });

  const reload = useCallback(() => {
    setReloadCount((prev) => prev + 1);
  }, []);

  useEffect(() => {
    if (!userId) return;
    let active = true;

    getBills({
      userId,
      status,
      page,
      limit,
    })
      .then((result) => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          bills: result.items,
          total: result.total,
          error: null,
        });
      })
      .catch(() => {
        if (!active) return;
        setState({
          resolvedKey: requestKey,
          bills: [],
          total: 0,
          error: 'Unable to load your bills.',
        });
      });

    return () => {
      active = false;
    };
  }, [status, page, limit, requestKey, userId]);

  const loading = Boolean(userId && state.resolvedKey !== requestKey);

  return {
    bills: state.resolvedKey === requestKey ? state.bills : [],
    total: state.resolvedKey === requestKey ? state.total : 0,
    loading,
    error: loading ? null : state.error,
    reload,
  };
}
