import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { FormField, Input, PasswordField, useToast } from '../../../shared/components';
import { isEmail, required } from '../../../shared/utils/validators';
import { useAuth } from '../AuthContext';
import { AuthError } from '../services/authService';
import { AuthCardShell } from '../components';
import type { LoginCredentials } from '../types';

interface LoginErrors {
  email?: string;
  password?: string;
}

function validateEmail(value: string): string | undefined {
  return required(value, 'forms.email') ?? isEmail(value);
}

function validatePassword(value: string): string | undefined {
  return required(value, 'forms.password');
}

export default function LoginPage() {
  const { t } = useTranslation();
  const [form, setForm] = useState<LoginCredentials>({
    email: '',
    password: '',
    rememberMe: false,
  });
  const [errors, setErrors] = useState<LoginErrors>({});
  const [authError, setAuthError] = useState('');
  const [isSubmitting, setIsSubmitting] = useState(false);
  const { login } = useAuth();
  const { showToast } = useToast();

  const handleBlur = (field: keyof LoginErrors) => {
    const fieldError =
      field === 'email' ? validateEmail(form.email) : validatePassword(form.password);
    setErrors((prev) => ({ ...prev, [field]: fieldError }));
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();

    const nextErrors: LoginErrors = {
      email: validateEmail(form.email),
      password: validatePassword(form.password),
    };
    setErrors(nextErrors);

    const hasError = Boolean(nextErrors.email || nextErrors.password);
    setAuthError('');
    if (hasError) return;

    setIsSubmitting(true);
    try {
      await login(form.email, form.password, form.rememberMe);
      showToast({ type: 'success', message: t('auth.signedIn') });
    } catch (error) {
      setAuthError(error instanceof AuthError ? error.message : t('auth.signInFailed'));
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <AuthCardShell>
      <div className="space-y-1 text-center">
        <span className="inline-flex h-10 w-10 items-center justify-center rounded-xl bg-indigo-600 text-base font-bold text-white">
          M
        </span>
        <h1 className="pt-2 text-2xl font-bold tracking-tight">{t('auth.signInTitle')}</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400">
          {t('auth.signInDescription')}
        </p>
      </div>

      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        <FormField id="login-email" label={t('auth.email')} required error={errors.email}>
          <Input
            id="login-email"
            type="email"
            autoComplete="email"
            placeholder={t('auth.emailPlaceholder')}
            value={form.email}
            error={errors.email}
            onChange={(e) => {
              const value = e.target.value;
              setForm((prev) => ({ ...prev, email: value }));
              setAuthError('');
              if (errors.email) {
                setErrors((prev) => ({ ...prev, email: validateEmail(value) }));
              }
            }}
            onBlur={() => handleBlur('email')}
          />
        </FormField>

        <FormField id="login-password" label={t('auth.password')} required error={errors.password}>
          <PasswordField
            id="login-password"
            autoComplete="current-password"
            placeholder={t('auth.passwordPlaceholder')}
            value={form.password}
            error={errors.password}
            onChange={(e) => {
              const value = e.target.value;
              setForm((prev) => ({ ...prev, password: value }));
              setAuthError('');
              if (errors.password) {
                setErrors((prev) => ({ ...prev, password: validatePassword(value) }));
              }
            }}
            onBlur={() => handleBlur('password')}
          />
        </FormField>

        <div className="flex items-center justify-between gap-2 text-sm">
          <label
            htmlFor="login-remember"
            className="inline-flex cursor-pointer items-center gap-2 text-slate-600 dark:text-slate-300"
          >
            <input
              id="login-remember"
              type="checkbox"
              checked={form.rememberMe}
              onChange={(e) =>
                setForm((prev) => ({ ...prev, rememberMe: e.target.checked }))
              }
              className="h-4 w-4 rounded border-slate-300 text-indigo-600 focus:ring-indigo-500 dark:border-slate-700 dark:bg-slate-900"
            />
            <span>{t('auth.rememberMe')}</span>
          </label>

          <Link
            to="/forgot-password"
            className="font-medium text-indigo-600 hover:underline dark:text-indigo-400"
          >
            {t('auth.forgotPassword')}
          </Link>
        </div>

        <button
          type="submit"
          disabled={isSubmitting}
          className="w-full rounded-lg bg-indigo-600 px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-indigo-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 focus-visible:ring-offset-2 dark:focus-visible:ring-offset-slate-900"
        >
          {isSubmitting ? t('auth.signingIn') : t('auth.signIn')}
        </button>

        {authError ? (
          <div
            role="alert"
            className="rounded-lg border border-red-200 bg-red-50 px-3.5 py-2.5 text-xs font-medium text-red-900 dark:border-red-800/70 dark:bg-red-950/60 dark:text-red-100"
          >
            {authError}
          </div>
        ) : null}
      </form>
    </AuthCardShell>
  );
}
