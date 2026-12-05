import { useLayoutEffect } from 'react';
import { Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../../features/auth/AuthContext';
import {
  ENTERPRISE_SETTINGS_UPDATED_EVENT,
  getEnterpriseSettings,
} from '../../features/enterprise/services/enterpriseSettingsService';
import { readIdleTimeout, readLastActivity, writeIdleTimeout, writeLastActivity } from '../../services/authSession';
import { subscribeToSessionFailures } from '../../services/http';

const FALLBACK_TIMEOUT_MINUTES = 30;
const ACTIVITY_EVENTS = ['pointerdown', 'keydown', 'mousemove', 'touchstart', 'scroll'] as const;

function currentPath(): string | undefined {
  const { pathname, search, hash } = window.location;
  if (/^\/(setup-password|reset-password)(\/|$)/i.test(pathname)) return undefined;
  return `${pathname}${search}${hash}`;
}

export function SessionTimeout() {
  const { logout, user, expiresAt } = useAuth();
  const userId = user?.id;
  const isEnterpriseAdmin = user?.role === 'enterprise';
  const navigate = useNavigate();

  useLayoutEffect(() => subscribeToSessionFailures((failure) => {
    const pathname = window.location.pathname;
    if (failure === 403) {
      if (pathname !== '/access-denied' && pathname !== '/login' && pathname !== '/session-expired') {
        void navigate('/access-denied', { replace: true });
      }
      return;
    }

    const from = currentPath();
    logout();
    if (pathname === '/login' || pathname === '/session-expired') return;
    void navigate(failure === 'expired' ? '/session-expired' : '/login', {
      replace: true,
      state: { from },
    });
  }), [logout, navigate]);

  useLayoutEffect(() => {
    if (!userId) return;

    const controller = new AbortController();
    let timeoutId: number | undefined;
    let timeoutMs = isEnterpriseAdmin
      ? readIdleTimeout() ?? FALLBACK_TIMEOUT_MINUTES * 60_000
      : FALLBACK_TIMEOUT_MINUTES * 60_000;
    let lastActivity = Math.min(readLastActivity() ?? Date.now(), Date.now());
    let lastSavedActivity = 0;
    let active = true;
    let hasExpired = false;

    function expireSession() {
      if (hasExpired) return;
      hasExpired = true;
      const from = currentPath();
      logout();
      void navigate('/session-expired', { replace: true, state: { from } });
    }

    function deadline(): number {
      return Math.min(expiresAt ?? 0, lastActivity + timeoutMs);
    }

    function checkDeadline() {
      if (hasExpired) return;
      if (timeoutId !== undefined) window.clearTimeout(timeoutId);
      const remaining = deadline() - Date.now();
      if (remaining <= 0) {
        expireSession();
        return;
      }
      timeoutId = window.setTimeout(checkDeadline, Math.min(remaining, 2_147_483_647));
    }

    function saveActivity() {
      if (hasExpired) return;
      writeLastActivity(lastActivity);
      lastSavedActivity = lastActivity;
    }

    function recordActivity() {
      const now = Date.now();
      if (hasExpired || now >= deadline()) {
        checkDeadline();
        return;
      }
      lastActivity = now;
      if (now - lastSavedActivity >= 1000) saveActivity();
      checkDeadline();
    }

    function refreshTimeout() {
      if (!isEnterpriseAdmin) return;
      void getEnterpriseSettings(controller.signal)
        .then((settings) => {
          if (!active || hasExpired) return;
          const minutes = Number(settings.autoLogoutMinutes);
          timeoutMs = Number.isFinite(minutes) && minutes > 0
            ? minutes * 60_000
            : FALLBACK_TIMEOUT_MINUTES * 60_000;
          writeIdleTimeout(timeoutMs);
          checkDeadline();
        })
        .catch(() => {
          // Retain the fallback policy if the shared settings record is unavailable.
        });
    }

    for (const eventName of ACTIVITY_EVENTS) {
      window.addEventListener(eventName, recordActivity, { passive: true });
    }
    window.addEventListener(ENTERPRISE_SETTINGS_UPDATED_EVENT, refreshTimeout);
    window.addEventListener('focus', checkDeadline);
    window.addEventListener('pageshow', checkDeadline);
    window.addEventListener('pagehide', saveActivity);
    document.addEventListener('visibilitychange', checkDeadline);
    checkDeadline();
    if (!hasExpired) {
      saveActivity();
      if (isEnterpriseAdmin) refreshTimeout();
    }

    return () => {
      active = false;
      controller.abort();
      if (timeoutId !== undefined) window.clearTimeout(timeoutId);
      for (const eventName of ACTIVITY_EVENTS) {
        window.removeEventListener(eventName, recordActivity);
      }
      window.removeEventListener(ENTERPRISE_SETTINGS_UPDATED_EVENT, refreshTimeout);
      window.removeEventListener('focus', checkDeadline);
      window.removeEventListener('pageshow', checkDeadline);
      window.removeEventListener('pagehide', saveActivity);
      document.removeEventListener('visibilitychange', checkDeadline);
    };
  }, [expiresAt, isEnterpriseAdmin, logout, navigate, userId]);

  return <Outlet />;
}
