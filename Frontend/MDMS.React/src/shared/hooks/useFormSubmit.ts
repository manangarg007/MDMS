import { useTranslation } from 'react-i18next';
import { useCallback, useRef, useState } from 'react';
import { useToast } from '../components/toast/useToast';

export interface UseFormSubmitOptions {
  successMessage: string;
  errorMessage?: string;
}

export interface UseFormSubmitResult<TArgs extends unknown[]> {
  isSaving: boolean;
  /** Pass this to the form's onSubmit and disable its submit button with isSaving. */
  submit: (...args: TArgs) => Promise<boolean>;
}

/** Wrap an async form action with saving state and success/error toasts. */
export function useFormSubmit<TArgs extends unknown[]>(
  action: (...args: TArgs) => Promise<unknown>,
  options: UseFormSubmitOptions,
): UseFormSubmitResult<TArgs> {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const [isSaving, setIsSaving] = useState(false);
  const savingRef = useRef(false);

  const submit = useCallback(async (...args: TArgs): Promise<boolean> => {
    if (savingRef.current) return false;
    savingRef.current = true;
    setIsSaving(true);
    try {
      await action(...args);
      showToast({ type: 'success', message: t(options.successMessage, { defaultValue: options.successMessage }) });
      return true;
    } catch (error: unknown) {
      const detail = error instanceof Error ? error.message : '';
      showToast({ type: 'error', message: detail || (options.errorMessage ? t(options.errorMessage, { defaultValue: options.errorMessage }) : t('toast.saveFailed')) });
      return false;
    } finally {
      savingRef.current = false;
      setIsSaving(false);
    }
  }, [action, options.errorMessage, options.successMessage, showToast, t]);

  return { isSaving, submit };
}
