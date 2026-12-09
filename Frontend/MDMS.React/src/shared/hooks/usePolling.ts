import { useCallback, useEffect, useRef, useState } from 'react';
import { useLocation } from 'react-router-dom';

type Fetcher<T> = (signal: AbortSignal) => Promise<T>;

interface PollResult<T> {
  data: T | null;
  error: Error | null;
  lastSyncedAt: number | null;
}

export function usePolling<T>(fetcher: Fetcher<T> | null, intervalMs = 10_000, scope: string | Fetcher<T> | null = fetcher) {
  const { key: navigationKey } = useLocation();
  const [state, setState] = useState<(PollResult<T> & { scope: typeof scope }) | null>(null);
  const inFlight = useRef<Promise<void> | null>(null);
  const refreshRequest = useRef<(() => void) | null>(null);
  const refresh = useCallback(() => refreshRequest.current?.(), []);

  useEffect(() => {
    if (!fetcher) return;
    const load = fetcher;

    let disposed = false;
    let timer: number | undefined;
    let controller: AbortController | undefined;
    let resume = false;
    let settled = false;

    function clearTimer() {
      window.clearTimeout(timer);
      timer = undefined;
    }

    function request() {
      clearTimer();
      if (disposed || document.hidden) return;
      if (controller) {
        resume ||= controller.signal.aborted;
        return;
      }
      if (inFlight.current) {
        void inFlight.current.then(request);
        return;
      }

      const current = new AbortController();
      controller = current;
      const startedAt = performance.now();
      const pending = Promise.resolve().then(async () => {
        if (current.signal.aborted) return;
        try {
          const data = await load(current.signal);
          if (!current.signal.aborted) {
            setState({ scope, data, error: null, lastSyncedAt: Date.now() });
          }
        } catch (cause: unknown) {
          if (!current.signal.aborted) {
            const error = cause instanceof Error ? cause : new Error('Unable to refresh data.');
            setState((previous) => ({
              scope,
              error,
              data: previous?.scope === scope ? previous.data : null,
              lastSyncedAt: previous?.scope === scope ? previous.lastSyncedAt : null,
            }));
          }
        }
      }).finally(() => {
        settled ||= !current.signal.aborted;
        controller = undefined;
        inFlight.current = null;
        if (disposed || document.hidden) return;
        if (resume) {
          resume = false;
          request();
        } else if (intervalMs > 0) {
          timer = window.setTimeout(request, Math.max(0, intervalMs - (performance.now() - startedAt)));
        }
      });
      inFlight.current = pending;
    }

    function onVisibilityChange() {
      if (document.hidden) {
        clearTimer();
        controller?.abort();
      } else if (intervalMs > 0 || !settled) {
        request();
      }
    }

    refreshRequest.current = request;
    document.addEventListener('visibilitychange', onVisibilityChange);
    queueMicrotask(request);
    return () => {
      disposed = true;
      clearTimer();
      controller?.abort();
      refreshRequest.current = null;
      document.removeEventListener('visibilitychange', onVisibilityChange);
    };
  }, [fetcher, intervalMs, navigationKey, scope]);

  const current = fetcher && state?.scope === scope ? state : null;
  return {
    data: current?.data ?? null,
    error: current?.error ?? null,
    loading: fetcher !== null && current === null,
    lastSyncedAt: current?.lastSyncedAt ?? null,
    refresh,
  };
}
