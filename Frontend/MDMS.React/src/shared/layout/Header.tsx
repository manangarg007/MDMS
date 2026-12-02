import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ThemeToggle } from '../components';
import { getAlertsPathForRole, ROLE_META } from '../routes';
import type { NotificationItem, UserRole } from '../types';
import { useAuth } from '../../features/auth/AuthContext';
import {
  getNotifications,
  getUnreadCount,
  markAllNotificationsRead,
  markNotificationRead,
} from '../services/notificationService';

export interface HeaderProps {
  role: UserRole;
  collapsed: boolean;
  onToggleCollapse: () => void;
  onOpenMobileMenu: () => void;
}

const LANGUAGES = ['EN', 'HI', 'KN'] as const;
type LanguageCode = (typeof LANGUAGES)[number];

const LANGUAGE_STORAGE_KEY = 'mdms_language';

function isLanguageCode(value: string | null): value is LanguageCode {
  return value === 'EN' || value === 'HI' || value === 'KN';
}

function readStoredLanguage(storageKey: string): LanguageCode {
  if (typeof window === 'undefined') {
    return 'EN';
  }
  try {
    const saved = window.localStorage.getItem(storageKey);
    return isLanguageCode(saved) ? saved : 'EN';
  } catch {
    return 'EN';
  }
}

export function Header({
  role,
  collapsed,
  onToggleCollapse,
  onOpenMobileMenu,
}: HeaderProps) {
  const { user, logout } = useAuth();
  const languageStorageKey = `${LANGUAGE_STORAGE_KEY}_${user?.id ?? 'anonymous'}`;
  const [language, setLanguage] = useState<LanguageCode>(() => readStoredLanguage(languageStorageKey));
  const [profileMenuOpen, setProfileMenuOpen] = useState(false);
  const [notificationsOpen, setNotificationsOpen] = useState(false);
  const [notifications, setNotifications] = useState<NotificationItem[]>([]);
  const [unreadCount, setUnreadCount] = useState(0);
  const [notificationsLoading, setNotificationsLoading] = useState(true);
  const [notificationsError, setNotificationsError] = useState<string | null>(null);
  const [updatingNotifications, setUpdatingNotifications] = useState(false);
  const navigate = useNavigate();
  const menuRef = useRef<HTMLDivElement>(null);
  const notificationsRef = useRef<HTMLDivElement>(null);

  const meta = ROLE_META[role];
  const alertsPath = getAlertsPathForRole(role);

  const refreshNotifications = useCallback(async (signal?: AbortSignal) => {
    if (!user?.id) return;

    try {
      const [latest, count] = await Promise.all([
        getNotifications({ userId: user.id, limit: 5, signal }),
        getUnreadCount(user.id, signal),
      ]);
      if (signal?.aborted) return;
      setNotifications(latest);
      setUnreadCount(count);
      setNotificationsError(null);
    } catch {
      if (signal?.aborted) return;
      setNotificationsError('Unable to load notifications.');
    } finally {
      if (!signal?.aborted) setNotificationsLoading(false);
    }
  }, [user]);

  const visibleNotifications = user?.id ? notifications : [];
  const visibleUnreadCount = user?.id ? unreadCount : 0;
  const visibleNotificationsLoading = Boolean(user?.id) && notificationsLoading;
  const visibleNotificationsError = user?.id ? notificationsError : null;

  useEffect(() => {
    if (!user?.id) return undefined;
    const controller = new AbortController();
    const initialRefreshId = window.setTimeout(() => {
      void refreshNotifications(controller.signal);
    }, 0);
    const intervalId = window.setInterval(() => void refreshNotifications(), 30_000);
    return () => {
      controller.abort();
      window.clearTimeout(initialRefreshId);
      window.clearInterval(intervalId);
    };
  }, [refreshNotifications, user?.id]);
  useEffect(() => {
    try {
      window.localStorage.setItem(languageStorageKey, language);
    } catch {
      // Ignore storage write errors
    }
  }, [language, languageStorageKey]);

  useEffect(() => {
    function handleOutsideClick(event: MouseEvent) {
      if (menuRef.current && !menuRef.current.contains(event.target as Node)) {
        setProfileMenuOpen(false);
      }
      if (notificationsRef.current && !notificationsRef.current.contains(event.target as Node)) {
        setNotificationsOpen(false);
      }
    }
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setProfileMenuOpen(false);
        setNotificationsOpen(false);
      }
    }
    document.addEventListener('mousedown', handleOutsideClick);
    document.addEventListener('keydown', handleKeyDown);
    return () => {
      document.removeEventListener('mousedown', handleOutsideClick);
      document.removeEventListener('keydown', handleKeyDown);
    };
  }, []);

  return (
    <header className="sticky top-0 z-20 flex h-16 items-center justify-between border-b border-[var(--border-subtle)] bg-[var(--bg-surface)]/95 px-4 backdrop-blur-xs sm:px-6 print:hidden">
      <div className="flex items-center gap-3">
        <button
          type="button"
          onClick={onOpenMobileMenu}
          className="rounded-lg p-2 text-[var(--text-secondary)] transition hover:bg-[var(--bg-subtle)] hover:text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)] lg:hidden"
          aria-label="Open sidebar"
        >
          <svg className="h-5 w-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.75} aria-hidden="true">
            <path d="M4 6h16M4 12h16M4 18h16" strokeLinecap="round" />
          </svg>
        </button>

        <button
          type="button"
          onClick={onToggleCollapse}
          aria-expanded={!collapsed}
          className="hidden rounded-lg p-2 text-[var(--text-secondary)] transition hover:bg-[var(--bg-subtle)] hover:text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)] lg:inline-flex"
          aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        >
          <svg className="h-5 w-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.75} aria-hidden="true">
            <path d="M4 6h16M4 12h10M4 18h16" strokeLinecap="round" />
          </svg>
        </button>

        <div className="flex items-center gap-2">
          <span className="text-base font-semibold tracking-tight text-[var(--text-primary)]">
            MDMS
          </span>
          <span className="hidden rounded-full bg-[var(--bg-subtle)] px-2.5 py-0.5 text-xs font-medium text-[var(--text-secondary)] sm:inline-block">
            {meta.badgeText}
          </span>
        </div>
      </div>

      <div className="flex items-center gap-2 sm:gap-3">
        <div className="relative" ref={notificationsRef}>
          <button
            type="button"
            aria-label={`Notifications (${visibleUnreadCount} unread)`}
            aria-expanded={notificationsOpen}
            aria-haspopup="dialog"
            title="View alerts & notifications"
            onClick={() => {
              const nextOpen = !notificationsOpen;
              setNotificationsOpen(nextOpen);
              if (nextOpen) void refreshNotifications();
            }}
            className="relative rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] p-2 text-[var(--text-secondary)] shadow-[var(--shadow-sm)] transition hover:bg-[var(--bg-subtle)] hover:text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
          >
            <svg className="h-4 w-4" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.75} aria-hidden="true">
              <path d="M18 8a6 6 0 10-12 0c0 7-3 9-3 9h18s-3-2-3-9" strokeLinejoin="round" />
              <path d="M13.73 21a2 2 0 01-3.46 0" strokeLinecap="round" />
            </svg>
            {visibleUnreadCount > 0 ? (
              <span className="absolute -top-1 -right-1 flex h-4 min-w-4 items-center justify-center rounded-full bg-[var(--status-danger)] px-1 text-[10px] font-bold text-white">
                {visibleUnreadCount}
              </span>
            ) : null}
          </button>
          {notificationsOpen ? (
            <section
              role="dialog"
              aria-label="Recent notifications"
              className="absolute right-0 z-30 mt-2 w-[min(24rem,calc(100vw-2rem))] overflow-hidden rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-elevated)] shadow-[var(--shadow-md)]"
            >
              <div className="flex items-center justify-between gap-3 border-b border-[var(--border-subtle)] px-4 py-3">
                <div>
                  <h2 className="text-sm font-semibold text-[var(--text-primary)]">Notifications</h2>
                  <p className="text-xs text-[var(--text-muted)]">{visibleUnreadCount} unread</p>
                </div>
                <button
                  type="button"
                  disabled={visibleUnreadCount === 0 || updatingNotifications}
                  onClick={async () => {
                    if (!user?.id) return;
                    setUpdatingNotifications(true);
                    try {
                      await markAllNotificationsRead(user.id);
                      await refreshNotifications();
                    } catch {
                      setNotificationsError('Unable to update notifications.');
                    } finally {
                      setUpdatingNotifications(false);
                    }
                  }}
                  className="text-xs font-medium text-[var(--accent-text)] hover:underline disabled:cursor-not-allowed disabled:opacity-50"
                >
                  Mark all as read
                </button>
              </div>
              {visibleNotificationsLoading ? (
                <p role="status" className="px-4 py-6 text-center text-sm text-[var(--text-secondary)]">Loading notifications…</p>
              ) : visibleNotificationsError ? (
                <p role="alert" className="px-4 py-6 text-center text-sm text-[var(--status-danger-text)]">{visibleNotificationsError}</p>
              ) : visibleNotifications.length === 0 ? (
                <p className="px-4 py-6 text-center text-sm text-[var(--text-secondary)]">You’re all caught up.</p>
              ) : (
                <ul className="max-h-80 divide-y divide-[var(--border-subtle)] overflow-y-auto">
                  {visibleNotifications.map((item) => (
                    <li key={item.id} className={`px-4 py-3 ${item.read ? '' : 'bg-[var(--accent-soft)]/40'}`}>
                      <div className="flex items-start gap-3">
                        <span className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${item.read ? 'bg-transparent' : 'bg-[var(--accent)]'}`} aria-hidden="true" />
                        <div className="min-w-0 flex-1">
                          <p className="text-sm font-medium text-[var(--text-primary)]">{item.title}</p>
                          <p className="mt-0.5 text-xs text-[var(--text-secondary)]">{item.message}</p>
                          {!item.read ? (
                            <button
                              type="button"
                              disabled={updatingNotifications}
                              onClick={async () => {
                                setUpdatingNotifications(true);
                                try {
                                  await markNotificationRead(item.id);
                                  await refreshNotifications();
                                } catch {
                                  setNotificationsError('Unable to update notification.');
                                } finally {
                                  setUpdatingNotifications(false);
                                }
                              }}
                              className="mt-2 text-xs font-medium text-[var(--accent-text)] hover:underline disabled:opacity-50"
                            >
                              Mark as read
                            </button>
                          ) : null}
                        </div>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
              <Link
                to={alertsPath}
                onClick={() => setNotificationsOpen(false)}
                className="block border-t border-[var(--border-subtle)] px-4 py-3 text-center text-xs font-semibold text-[var(--accent-text)] hover:bg-[var(--bg-subtle)]"
              >
                View all alerts and notifications
              </Link>
            </section>
          ) : null}
        </div>

        <ThemeToggle />

        <label className="sr-only" htmlFor="mdms-language-select">
          Select language
        </label>
        <select
          id="mdms-language-select"
          value={language}
          onChange={(event) => {
            const next = event.target.value;
            if (isLanguageCode(next)) {
              setLanguage(next);
            }
          }}
          className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-2 py-1.5 text-xs font-medium text-[var(--text-primary)] shadow-[var(--shadow-sm)] outline-none transition hover:bg-[var(--bg-subtle)] focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
          title="Language selector (UI preview)"
        >
          {LANGUAGES.map((lang) => (
            <option key={lang} value={lang}>
              {lang}
            </option>
          ))}
        </select>

        <div className="relative" ref={menuRef}>
          <button
            type="button"
            onClick={() => setProfileMenuOpen((open) => !open)}
            aria-expanded={profileMenuOpen}
            aria-haspopup="menu"
            className="flex items-center gap-2 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-2.5 py-1.5 text-xs font-medium text-[var(--text-primary)] shadow-[var(--shadow-sm)] transition hover:bg-[var(--bg-subtle)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
          >
            <span className="flex h-6 w-6 items-center justify-center rounded-full bg-[var(--accent)] text-[11px] font-semibold text-white">
              {meta.label.charAt(0)}
            </span>
            <span className="hidden md:inline">{meta.label}</span>
            <svg className="h-3.5 w-3.5 text-[var(--text-muted)]" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} aria-hidden="true">
              <path d="M6 9l6 6 6-6" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </button>

          {profileMenuOpen ? (
            <div
              role="menu"
              className="absolute right-0 mt-2 w-56 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-elevated)] p-1.5 shadow-[var(--shadow-md)]"
            >
              <div className="border-b border-[var(--border-subtle)] px-3 py-2">
                <p className="text-xs font-semibold text-[var(--text-primary)]">
                  {meta.label}
                </p>
                <p className="text-[11px] text-[var(--text-muted)]">
                  {meta.badgeText}
                </p>
              </div>
              <Link
                to="/profile"
                role="menuitem"
                onClick={() => setProfileMenuOpen(false)}
                className="mt-1 block rounded-lg px-3 py-2 text-xs font-medium text-[var(--text-secondary)] transition hover:bg-[var(--bg-subtle)] hover:text-[var(--text-primary)]"
              >
                Profile and Settings
              </Link>
              <div className="my-1 border-t border-[var(--border-subtle)]" />
              <div className="my-1 border-t border-[var(--border-subtle)]" />
              <button
                type="button"
                role="menuitem"
                onClick={() => {
                  setProfileMenuOpen(false);
                  logout();
                  navigate('/login', { replace: true });
                }}
                className="block w-full rounded-lg px-3 py-2 text-left text-xs font-medium text-[var(--status-danger-text)] transition hover:bg-[var(--status-danger-soft)]"
              >
                Logout
              </button>
            </div>
          ) : null}
        </div>
      </div>
    </header>
  );
}
