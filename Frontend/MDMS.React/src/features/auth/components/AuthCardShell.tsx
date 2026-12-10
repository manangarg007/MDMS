import type { ReactNode } from 'react';
import { ThemeToggle } from '../../../shared/components';
import { AuthShowcasePanel } from './AuthShowcasePanel';

export interface AuthCardShellProps {
  children: ReactNode;
}

/**
 * Centered card layout shared by all authentication pages, with a top-right ThemeToggle.
 */
export function AuthCardShell({ children }: AuthCardShellProps) {
  return (
    <div className="auth-page flex min-h-[100dvh] w-full flex-col overflow-y-auto bg-[var(--bg-app)] text-[var(--text-primary)] xl:h-[100dvh] xl:overflow-hidden">
      <header className="sticky top-0 z-30 flex h-16 w-full shrink-0 items-center justify-between border-b border-[var(--border-subtle)] bg-[var(--bg-surface)]/95 px-5 backdrop-blur-xs sm:px-8 xl:px-12">
        <a href="/login" className="flex items-center gap-3 font-bold tracking-tight text-[var(--text-primary)]" aria-label="MDMS home">
          <span className="inline-flex h-10 w-10 items-center justify-center rounded-full bg-[var(--accent)] text-lg font-black text-[var(--text-inverse)]">M</span>
          <span className="text-xl">MDMS</span>
        </a>
        <ThemeToggle />
      </header>

      <main className="flex flex-1 items-center justify-center px-4 py-5 sm:px-8 sm:py-6 xl:min-h-0 xl:overflow-hidden xl:px-12 xl:py-5">
        <div className="auth-shell grid w-full max-w-[460px] overflow-hidden rounded-[var(--radius-lg)] border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-2 shadow-[var(--shadow-md)] xl:h-full xl:min-h-0 xl:max-w-[1060px] xl:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)] xl:p-3">
          <div className="auth-form-panel flex min-h-0 items-center justify-center overflow-y-auto p-5 sm:p-7 xl:p-8">
            <div className="w-full max-w-md space-y-5">{children}</div>
          </div>
          <AuthShowcasePanel />
        </div>
      </main>
    </div>
  );
}
