import { useEffect } from 'react';
import { Outlet, useNavigate } from 'react-router-dom';
import { useAuth } from '../../features/auth/AuthProvider';
import {
  ENTERPRISE_SETTINGS_UPDATED_EVENT,
  getEnterpriseSettings,
} from '../../features/enterprise/services/enterpriseSettingsService';

const FALLBACK_TIMEOUT_MINUTES = 30;
const ACTIVITY_EVENTS = ['pointerdown', 'keydown', 'mousemove', 'touchstart', 'scroll'] as const;

export function SessionTimeout() {
  const { logout, user } = useAuth();
  const navigate = useNavigate();

  useEffect(() => {
    if (!user) return;

    const controller = new AbortController();
    let timeoutId: number | undefined;
    let timeoutMs = FALLBACK_TIMEOUT_MINUTES * 60_000;
    let active = true;
    let hasExpired = false;

    function expireSession() {
      if (hasExpired) return;
      hasExpired = true;
      logout();
      navigate('/session-expired', { replace: true });
    }

    function resetTimer() {
      if (hasExpired) return;
      if (timeoutId !== undefined) window.clearTimeout(timeoutId);
      timeoutId = window.setTimeout(expireSession, timeoutMs);
    }

    function refreshTimeout() {
      void getEnterpriseSettings(controller.signal)
        .then((settings) => {
          if (!active || hasExpired) return;
          const minutes = Number(settings.autoLogoutMinutes);
          timeoutMs = Number.isFinite(minutes) && minutes > 0
            ? minutes * 60_000
            : FALLBACK_TIMEOUT_MINUTES * 60_000;
          resetTimer();
        })
        .catch(() => {
          // Retain the fallback policy if the shared settings record is unavailable.
        });
    }

    for (const eventName of ACTIVITY_EVENTS) {
      window.addEventListener(eventName, resetTimer, { passive: true });
    }
    window.addEventListener(ENTERPRISE_SETTINGS_UPDATED_EVENT, refreshTimeout);
    resetTimer();
    refreshTimeout();

    return () => {
      active = false;
      controller.abort();
      if (timeoutId !== undefined) window.clearTimeout(timeoutId);
      for (const eventName of ACTIVITY_EVENTS) {
        window.removeEventListener(eventName, resetTimer);
      }
      window.removeEventListener(ENTERPRISE_SETTINGS_UPDATED_EVENT, refreshTimeout);
    };
  }, [logout, navigate, user?.id]);

  return <Outlet />;
}
