import axios from 'axios';
import { useEffect, useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { FormField, PasswordField, useToast } from '../../../shared/components';
import { Spinner } from '../../../shared/components/loading';
import { matches, passwordRules } from '../../../shared/utils/validators';
import { AuthCardShell } from '../components';
import {
  resetPasswordWithToken,
  setupPasswordWithToken,
  validateResetToken,
  type ResetTokenFailureReason,
} from '../services/authService';

const FAILURE_MESSAGES: Record<
  ResetTokenFailureReason,
  { title: string; description: string }
> = {
  expired: {
    title: 'Reset link expired',
    description:
      'This password reset link has expired (links are valid for 30 minutes). Please request a new one.',
  },
  used: {
    title: 'Reset link already used',
    description:
      'This password reset link has already been used. Each link can only be used once.',
  },
  'not-found': {
    title: 'Invalid reset link',
    description:
      'We could not verify this password reset link. Please request a new reset email.',
  },
};

export default function ResetPasswordPage({ mode = 'reset' }: { mode?: 'reset' | 'setup' }) {
  const setup = mode === 'setup';
  const { token: resetToken = '' } = useParams<{ token: string }>();
  const { hash } = useLocation();
  const token = setup ? hash.slice(1) : resetToken;
  const navigate = useNavigate();
  const { showToast } = useToast();

  const [checkingToken, setCheckingToken] = useState(!setup);
  const [invalidReason, setInvalidReason] = useState<ResetTokenFailureReason | null>(null);
  const [lookupError, setLookupError] = useState<string | null>(null);

  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => {
    if (setup) return;

    const controller = new AbortController();
    let cancelled = false;

    async function checkToken() {
      setCheckingToken(true);
      setInvalidReason(null);
      setLookupError(null);

      try {
        const result = await validateResetToken(token, controller.signal);
        if (!cancelled && !result.valid) {
          setInvalidReason(result.reason);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
        setLookupError(
          err instanceof Error ? err.message : 'Unable to verify reset link.',
        );
      } finally {
        if (!cancelled) {
          setCheckingToken(false);
        }
      }
    }

    void checkToken();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [setup, token]);

  const rules = passwordRules(password);
  const allRulesPassed = rules.every((rule) => rule.passed);
  const matchError =
    confirmPassword.length > 0
      ? matches(password, confirmPassword, 'Passwords do not match.')
      : undefined;
  const isMatchValid = confirmPassword.length > 0 && !matchError;
  const canSubmit = allRulesPassed && isMatchValid && !isSubmitting;

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!canSubmit) {
      return;
    }

    setIsSubmitting(true);
    setSubmitError(null);

    try {
      const submitPassword = setup ? setupPasswordWithToken : resetPasswordWithToken;
      await submitPassword(token, password);
      showToast({
        type: 'success',
        message: setup
          ? 'Account set up. You can now sign in.'
          : 'Password updated. Please sign in with your new password.',
      });
      navigate('/login', { replace: true });
    } catch (err: unknown) {
      const message =
        err instanceof Error ? err.message : 'Unable to update password.';
      setSubmitError(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  if (!setup && checkingToken) {
    return (
      <AuthCardShell>
        <div className="flex flex-col items-center gap-3 py-6 text-center">
          <Spinner size="lg" />
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Verifying your password reset link…
          </p>
        </div>
      </AuthCardShell>
    );
  }

  if (!setup && lookupError) {
    return (
      <AuthCardShell>
        <div className="space-y-2 text-center">
          <h1 className="text-xl font-bold tracking-tight">Verification failed</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">{lookupError}</p>
        </div>
        <Link
          to="/forgot-password"
          className="block w-full rounded-lg bg-indigo-600 px-4 py-2.5 text-center text-sm font-semibold text-white transition hover:bg-indigo-700"
        >
          Request a new link
        </Link>
      </AuthCardShell>
    );
  }

  if ((setup && !token) || (!setup && invalidReason)) {
    const { title, description } = setup
      ? { title: 'Invalid setup link', description: 'Open the link in your setup email or request a new one.' }
      : FAILURE_MESSAGES[invalidReason ?? 'not-found'];
    return (
      <AuthCardShell>
        <div className="space-y-2 text-center">
          <div className="mx-auto flex h-11 w-11 items-center justify-center rounded-full bg-rose-100 text-rose-700 dark:bg-rose-950 dark:text-rose-300">
            <svg className="h-5 w-5" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2} aria-hidden="true">
              <circle cx="12" cy="12" r="9" />
              <path d="M12 8v4M12 16h.01" strokeLinecap="round" />
            </svg>
          </div>
          <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">{description}</p>
        </div>

        <div className="space-y-3">
          <Link
            to="/forgot-password"
            className="block w-full rounded-lg bg-indigo-600 px-4 py-2.5 text-center text-sm font-semibold text-white transition hover:bg-indigo-700"
          >
            {setup ? 'Request a new setup link' : 'Request a new reset link'}
          </Link>
          <Link
            to="/login"
            className="block text-center text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400"
          >
            Back to Login
          </Link>
        </div>
      </AuthCardShell>
    );
  }

  return (
    <AuthCardShell>
      <div className="space-y-1">
        <h1 className="text-2xl font-bold tracking-tight">{setup ? 'Set up your password' : 'Reset Password'}</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400">
          Choose a strong new password for your account.
        </p>
      </div>

      {submitError ? (
        <p
          role="alert"
          className="rounded-lg border border-rose-300 bg-rose-50 px-3 py-2 text-sm text-rose-700 dark:border-rose-800 dark:bg-rose-950/50 dark:text-rose-300"
        >
          {submitError}
          {setup && (
            <Link to="/forgot-password" className="ml-1 font-medium underline">
              Request a new setup link
            </Link>
          )}
        </p>
      ) : null}

      <form onSubmit={(event) => void handleSubmit(event)} noValidate className="space-y-4">
        <FormField id="reset-password" label="New password" required>
          <PasswordField
            id="reset-password"
            autoComplete="new-password"
            placeholder="Create a strong password"
            value={password}
            disabled={isSubmitting}
            onChange={(e) => setPassword(e.target.value)}
          />
        </FormField>

        <ul aria-label="Password requirements" className="space-y-1.5 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs dark:border-slate-800 dark:bg-slate-950/60">
          {rules.map((rule) => (
            <li
              key={rule.label}
              className={`flex items-center gap-2 ${
                rule.passed
                  ? 'text-emerald-700 dark:text-emerald-400'
                  : 'text-slate-500 dark:text-slate-400'
              }`}
            >
              <span aria-hidden="true">{rule.passed ? '✓' : '○'}</span>
              <span>{rule.label}</span>
            </li>
          ))}
        </ul>

        <FormField
          id="reset-confirm"
          label="Confirm password"
          required
          error={matchError}
        >
          <PasswordField
            id="reset-confirm"
            autoComplete="new-password"
            placeholder="Re-enter your new password"
            value={confirmPassword}
            error={matchError}
            disabled={isSubmitting}
            onChange={(e) => setConfirmPassword(e.target.value)}
          />
        </FormField>

        <button
          type="submit"
          disabled={!canSubmit}
          className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-indigo-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 dark:focus-visible:ring-offset-slate-900"
        >
          {isSubmitting ? 'Saving…' : setup ? 'Set password' : 'Update password'}
        </button>
      </form>

      <div className="text-center text-sm">
        <Link
          to="/login"
          className="font-medium text-indigo-600 hover:underline dark:text-indigo-400"
        >
          Back to Login
        </Link>
      </div>
    </AuthCardShell>
  );
}
