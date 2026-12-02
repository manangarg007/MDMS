import { Link } from 'react-router-dom';
import { ThemeToggle } from '../components';

export default function SessionExpiredPage() {
  return (
    <main className="relative flex min-h-screen flex-col items-center justify-center bg-slate-50 px-4 py-10 text-center text-slate-900 dark:bg-slate-950 dark:text-slate-100">
      <div className="absolute right-4 top-4">
        <ThemeToggle />
      </div>
      <p className="text-sm font-semibold uppercase tracking-widest text-amber-700 dark:text-amber-400">
        Session expired
      </p>
      <h1 className="mt-2 text-3xl font-bold tracking-tight">You were signed out</h1>
      <p className="mt-3 max-w-sm text-sm text-slate-500 dark:text-slate-400">
        Your session ended after a period of inactivity. Sign in again to continue.
      </p>
      <Link
        to="/login"
        className="mt-8 rounded-lg bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-indigo-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-slate-950"
      >
        Back to Login
      </Link>
    </main>
  );
}
