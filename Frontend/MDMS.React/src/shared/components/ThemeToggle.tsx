import { useContext } from 'react';
import { useTranslation } from 'react-i18next';
import { useTheme } from '../theme';
import { UserPreferencesContext } from '../preferences/userPreferencesContext';

export interface ThemeToggleProps {
  className?: string;
  showLabel?: boolean;
  size?: 'sm' | 'md';
}

const SIZE_CLASSES: Record<NonNullable<ThemeToggleProps['size']>, string> = {
  sm: 'h-8 w-8 p-0 text-xs',
  md: 'h-10 w-10 p-0 text-xs',
};

export function ThemeToggle({
  className = '',
  size = 'md',
}: ThemeToggleProps) {
  const { isDark, toggleTheme } = useTheme();
  const preferences = useContext(UserPreferencesContext);
  const { t } = useTranslation();
  const ariaLabel = t(isDark ? 'preferences.switchToLight' : 'preferences.switchToDark');

  return (
    <button
      type="button"
      onClick={toggleTheme}
      disabled={preferences?.isSaving}
      aria-label={ariaLabel}
      aria-pressed={isDark}
      title={ariaLabel}
      className={`theme-toggle inline-flex aspect-square items-center justify-center !rounded-full border border-[var(--border-default)] bg-[var(--bg-surface)] font-medium text-[var(--text-primary)] shadow-[var(--shadow-sm)] transition hover:bg-[var(--bg-subtle)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)] ${SIZE_CLASSES[size]} ${className}`}
    >
      {isDark ? (
        <svg
          className="h-4 w-4 text-amber-400"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth={1.75}
          aria-hidden="true"
        >
          <circle cx="12" cy="12" r="4" />
          <path
            d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M4.93 19.07l1.41-1.41M17.66 6.34l1.41-1.41"
            strokeLinecap="round"
          />
        </svg>
      ) : (
        <svg
          className="h-4 w-4 text-[var(--text-secondary)]"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth={1.75}
          aria-hidden="true"
        >
          <path d="M21 12.79A9 9 0 1111.21 3 7 7 0 0021 12.79z" strokeLinejoin="round" />
        </svg>
      )}
    </button>
  );
}
