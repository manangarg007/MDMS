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
    <div className="auth-page flex min-h-[100dvh] w-full flex-col overflow-y-auto bg-[var(--bg-app)] text-[var(--text-primary)] lg:h-[100dvh] lg:overflow-hidden">
      <header className="sticky top-0 z-30 flex h-20 w-full shrink-0 items-center justify-between border-b border-[var(--border-subtle)] bg-[var(--bg-surface)] px-6 sm:px-10 lg:px-14">
        <a href="/login" className="flex items-center gap-4 font-bold tracking-tight text-[var(--text-primary)]" aria-label="MDMS home">
          <span className="inline-flex h-12 w-12 items-center justify-center rounded-full bg-[var(--accent)] text-xl font-black text-[var(--text-inverse)]">M</span>
          <span className="text-2xl">MDMS</span>
        </a>
        <ThemeToggle />
      </header>

      <main className="flex flex-1 items-center justify-center px-4 py-8 sm:px-8 lg:min-h-0 lg:overflow-hidden lg:px-12 lg:py-5">
      <div className="auth-shell grid w-full max-w-[1060px] overflow-hidden rounded-[var(--radius-lg)] border border-[var(--border-subtle)] bg-[var(--bg-surface)] p-3 shadow-[var(--shadow-md)] lg:h-full lg:min-h-0 lg:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)]">
        <div className="auth-form-panel flex min-h-0 items-center justify-center overflow-y-auto p-6 sm:p-10">
          <div className="w-full max-w-md space-y-6">{children}</div>
        </div>
        <AuthShowcasePanel />
      </div>
      </main>
    </div>
  );
}
