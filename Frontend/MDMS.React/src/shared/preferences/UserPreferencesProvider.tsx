import { useCallback, useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import i18n from '../../i18n';
import {
  getUserPreferences,
  updateUserPreferences,
  type UserPreferences,
  type UserPreferencesPatch,
} from '../../services/api/userPreferencesApi';
import { useToast } from '../components/toast/useToast';
import { THEME_STORAGE_KEY, ThemeProvider } from '../theme';
import { UserPreferencesContext } from './userPreferencesContext';

const LANGUAGE_STORAGE_KEY = 'mdms_language';

function readCache(account: string): UserPreferences {
  try {
    const language = window.localStorage.getItem(`${LANGUAGE_STORAGE_KEY}_${account}`)?.toLowerCase();
    const theme = window.localStorage.getItem(`${THEME_STORAGE_KEY}_${account}`);
    return {
      language: language === 'en' || language === 'hi' ? language : null,
      theme: theme === 'light' || theme === 'dark' ? theme : null,
    };
  } catch {
    return { language: null, theme: null };
  }
}

function writeCache(account: string, preferences: UserPreferences): void {
  try {
    for (const [name, value] of [
      [LANGUAGE_STORAGE_KEY, preferences.language],
      [THEME_STORAGE_KEY, preferences.theme],
    ]) {
      const key = `${name}_${account}`;
      if (value === null) window.localStorage.removeItem(key);
      else window.localStorage.setItem(key, value);
    }
  } catch {
    // Saved account preferences remain available from the API.
  }
}

export function UserPreferencesProvider({ userId, children }: { userId?: string; children: ReactNode }) {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const account = userId ?? 'anonymous';
  const [preferences, setPreferences] = useState(() => readCache(account));
  const [ready, setReady] = useState(!userId);
  const [isSaving, setIsSaving] = useState(false);
  const readRequest = useRef<AbortController | null>(null);
  const saveRequest = useRef<AbortController | null>(null);
  const language = preferences.language ?? 'en';
  const theme = preferences.theme ?? (globalThis.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');

  const applyPreferences = useCallback((next: UserPreferences) => {
    setPreferences(next);
    writeCache(account, next);
  }, [account]);

  useLayoutEffect(() => {
    if (i18n.resolvedLanguage !== language) void i18n.changeLanguage(language);
  }, [language]);

  useEffect(() => {
    if (!userId) return;

    async function refresh() {
      if (saveRequest.current) return;
      readRequest.current?.abort();
      const controller = new AbortController();
      readRequest.current = controller;
      try {
        const next = await getUserPreferences(controller.signal);
        if (!controller.signal.aborted) applyPreferences(next);
      } catch {
        // The cached or default values keep the app usable during a connection failure.
      } finally {
        if (!controller.signal.aborted) setReady(true);
      }
    }

    void refresh();
    window.addEventListener('focus', refresh);
    return () => {
      readRequest.current?.abort();
      saveRequest.current?.abort();
      saveRequest.current = null;
      window.removeEventListener('focus', refresh);
    };
  }, [applyPreferences, userId]);

  async function save(patch: UserPreferencesPatch) {
    if (!userId) {
      applyPreferences({ ...preferences, ...patch });
      return;
    }
    if (saveRequest.current) return;

    readRequest.current?.abort();
    const controller = new AbortController();
    saveRequest.current = controller;
    setIsSaving(true);
    try {
      const next = await updateUserPreferences(patch, controller.signal);
      if (!controller.signal.aborted) applyPreferences(next);
    } catch {
      if (!controller.signal.aborted) {
        showToast({ type: 'error', message: i18n.t('preferences.saveFailed') });
      }
    } finally {
      if (saveRequest.current === controller) {
        saveRequest.current = null;
        setIsSaving(false);
      }
    }
  }

  return (
    <UserPreferencesContext.Provider value={{ language, setLanguage: (next) => void save({ language: next }), isSaving }}>
      <ThemeProvider preference={{ theme, setTheme: (next) => void save({ theme: next }) }}>
        {ready ? children : <p className="p-6" role="status">{t('preferences.loading')}</p>}
      </ThemeProvider>
    </UserPreferencesContext.Provider>
  );
}
