import { useTranslation } from 'react-i18next';
import axios from 'axios';
import { useCallback, useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import {
  ConfirmDialog,
  EmptyState,
  FormField,
  Input,
  PageHeader,
  Select,
  Toggle,
  useToast,
} from '../../../shared/components';
import { Skeleton, SkeletonCard } from '../../../shared/components/loading';
import type { EnterpriseSettings } from '../../../shared/types';
import { getEnterpriseSettings, updateEnterpriseSettings } from '../services';
import type { UpdateEnterpriseSettingsInput } from '../types';

interface EnterpriseSettingsFormValues {
  dataRetentionDays: string;
  autoLogoutMinutes: string;
  auditLogRetentionDays: string;
  timezone: string;
  defaultLanguage: string;
  currency: string;
  defaultEmailNotifications: boolean;
  defaultSmsNotifications: boolean;
}

type SettingsField = keyof EnterpriseSettingsFormValues;
type SettingsErrors = Partial<Record<SettingsField, string>>;

const DEFAULT_SETTINGS_VALUES: EnterpriseSettingsFormValues = {
  dataRetentionDays: '365',
  autoLogoutMinutes: '30',
  auditLogRetentionDays: '730',
  timezone: 'Asia/Kolkata',
  defaultLanguage: 'en',
  currency: 'INR',
  defaultEmailNotifications: true,
  defaultSmsNotifications: false,
};

const TIMEZONE_OPTIONS = [
  { label: 'Asia/Kolkata (IST)', value: 'Asia/Kolkata' },
  { label: 'UTC', value: 'UTC' },
  { label: 'Asia/Dubai (GST)', value: 'Asia/Dubai' },
  { label: 'Europe/London (GMT/BST)', value: 'Europe/London' },
  { label: 'America/New_York (EST/EDT)', value: 'America/New_York' },
];

const LANGUAGE_OPTIONS = [
  { label: 'English (en)', value: 'en' },
  { label: 'Hindi (hi)', value: 'hi' },
  { label: 'Kannada (kn)', value: 'kn' },
];

const CURRENCY_OPTIONS = [
  { label: 'Indian Rupee (INR)', value: 'INR' },
  { label: 'US Dollar (USD)', value: 'USD' },
  { label: 'Euro (EUR)', value: 'EUR' },
  { label: 'British Pound (GBP)', value: 'GBP' },
];

function toFormValues(settings: EnterpriseSettings): EnterpriseSettingsFormValues {
  return {
    dataRetentionDays: String(settings.dataRetentionDays),
    autoLogoutMinutes: String(settings.autoLogoutMinutes),
    auditLogRetentionDays: String(settings.auditLogRetentionDays),
    timezone: settings.timezone,
    defaultLanguage: settings.defaultLanguage,
    currency: settings.currency,
    defaultEmailNotifications: settings.defaultEmailNotifications,
    defaultSmsNotifications: settings.defaultSmsNotifications,
  };
}

function validateForm(values: EnterpriseSettingsFormValues): SettingsErrors {
  const errors: SettingsErrors = {};
  const dataRetention = Number(values.dataRetentionDays);
  const autoLogout = Number(values.autoLogoutMinutes);
  const auditRetention = Number(values.auditLogRetentionDays);

  if (!Number.isInteger(dataRetention) || dataRetention < 30 || dataRetention > 3650) {
    errors.dataRetentionDays = 'Enter a whole number between 30 and 3,650 days.';
  }
  if (!Number.isInteger(autoLogout) || autoLogout < 5 || autoLogout > 480) {
    errors.autoLogoutMinutes = 'Enter a whole number between 5 and 480 minutes.';
  }
  if (!Number.isInteger(auditRetention) || auditRetention < 30 || auditRetention > 3650) {
    errors.auditLogRetentionDays = 'Enter a whole number between 30 and 3,650 days.';
  } else if (
    Number.isInteger(dataRetention) &&
    auditRetention < dataRetention
  ) {
    errors.auditLogRetentionDays =
      'Audit log retention should be at least equal to data retention.';
  }

  if (!values.timezone.trim()) {
    errors.timezone = 'Select a default timezone.';
  }
  if (!values.defaultLanguage.trim()) {
    errors.defaultLanguage = 'Select a default language.';
  }
  if (!values.currency.trim()) {
    errors.currency = 'Select a default currency.';
  }

  return errors;
}

function SettingsSkeleton() {
  return (
    <div className="space-y-6" aria-label="Loading enterprise settings">
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-2 h-7 w-56" />
        <Skeleton className="h-4 w-80" />
      </div>
      <div className="grid gap-6 lg:grid-cols-2">
        <SkeletonCard />
        <SkeletonCard />
      </div>
    </div>
  );
}

export default function EnterpriseSettingsPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();

  const [settings, setSettings] = useState<EnterpriseSettings | null>(null);
  const [values, setValues] = useState<EnterpriseSettingsFormValues | null>(null);
  const [errors, setErrors] = useState<SettingsErrors>({});
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  const [isSaving, setIsSaving] = useState(false);
  const [isResetOpen, setIsResetOpen] = useState(false);

  const handleRetry = useCallback(() => {
    setReloadCount((current) => current + 1);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadSettings() {
      setLoading(true);
      setLoadError(null);

      try {
        const record = await getEnterpriseSettings(controller.signal);
        if (!cancelled) {
          setSettings(record);
          setValues(toFormValues(record));
          setErrors({});
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
        const message =
          err instanceof Error ? err.message : 'Unable to load enterprise settings.';
        setLoadError(message);
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadSettings();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [reloadCount]);

  function updateField<K extends SettingsField>(
    field: K,
    nextValue: EnterpriseSettingsFormValues[K],
  ) {
    setValues((current) => (current ? { ...current, [field]: nextValue } : current));
    setErrors((current) => {
      if (!current[field]) return current;
      const next = { ...current };
      delete next[field];
      return next;
    });
  }

  async function savePayload(formValues: EnterpriseSettingsFormValues, successMessage: string) {
    const validationErrors = validateForm(formValues);
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors);
      showToast({ type: 'error', message: 'Please fix the highlighted fields.' });
      return;
    }

    setIsSaving(true);
    const payload: UpdateEnterpriseSettingsInput = {
      dataRetentionDays: Number(formValues.dataRetentionDays),
      autoLogoutMinutes: Number(formValues.autoLogoutMinutes),
      auditLogRetentionDays: Number(formValues.auditLogRetentionDays),
      timezone: formValues.timezone,
      defaultLanguage: formValues.defaultLanguage,
      currency: formValues.currency,
      defaultEmailNotifications: formValues.defaultEmailNotifications,
      defaultSmsNotifications: formValues.defaultSmsNotifications,
    };

    try {
      const updated = await updateEnterpriseSettings(payload);
      setSettings(updated);
      setValues(toFormValues(updated));
      setErrors({});
      showToast({ type: 'success', message: successMessage });
    } catch (err: unknown) {
      const message =
        err instanceof Error ? err.message : 'Unable to save enterprise settings.';
      showToast({ type: 'error', message });
    } finally {
      setIsSaving(false);
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!values) return;
    void savePayload(values, 'Global enterprise settings saved.');
  }

  async function handleConfirmReset() {
    setIsResetOpen(false);
    await savePayload(DEFAULT_SETTINGS_VALUES, 'Global settings reset to defaults.');
  }

  if (loading && !values) {
    return <SettingsSkeleton />;
  }

  if (loadError || !settings || !values) {
    return (
      <section className="space-y-6">
        <PageHeader
          title={t('pageTitles.globalSettings')}
          subtitle="Organization-wide retention, security, localization, and notification defaults."
          actions={
            <button
              type="button"
              onClick={handleRetry}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              {t('actions.retry')}
            </button>
          }
        />
        <EmptyState
          title={t('messages.globalSettingsFailed')}
          description={loadError ?? 'No enterprise settings record was returned.'}
          action={{ label: 'Try Again', onClick: handleRetry }}
        />
      </section>
    );
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.globalSettings')}
        subtitle="Configure organization-wide retention policies, session security, localization, and notification defaults."
        actions={
          <button
            type="button"
            onClick={() => setIsResetOpen(true)}
            disabled={isSaving}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-subtle)] disabled:opacity-50"
          >
            {t('common.resetToDefaults')}
          </button>
        }
      />

      <form onSubmit={handleSubmit} className="space-y-6">
        <div className="grid gap-6 lg:grid-cols-2">
          <section className="space-y-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <div>
              <h2 className="text-base font-semibold text-[var(--text-primary)]">
                Retention &amp; Security Policies
              </h2>
              <p className="text-sm text-[var(--text-secondary)]">
                Define telemetry retention windows and idle session timeouts.
              </p>
            </div>

            <FormField
              id="ent-data-retention"
              label="Telemetry Data Retention (days)"
              required
              error={errors.dataRetentionDays}
              hint="Allowed range: 30 to 3,650 days."
            >
              <Input
                id="ent-data-retention"
                type="number"
                min={30}
                max={3650}
                value={values.dataRetentionDays}
                onChange={(event) => updateField('dataRetentionDays', event.target.value)}
                error={Boolean(errors.dataRetentionDays)}
              />
            </FormField>

            <FormField
              id="ent-audit-retention"
              label="Audit Log Retention (days)"
              required
              error={errors.auditLogRetentionDays}
              hint="Must be at least equal to telemetry data retention."
            >
              <Input
                id="ent-audit-retention"
                type="number"
                min={30}
                max={3650}
                value={values.auditLogRetentionDays}
                onChange={(event) => updateField('auditLogRetentionDays', event.target.value)}
                error={Boolean(errors.auditLogRetentionDays)}
              />
            </FormField>

            <FormField
              id="ent-auto-logout"
              label="Auto-Logout Timeout (minutes)"
              required
              error={errors.autoLogoutMinutes}
              hint="Allowed range: 5 to 480 minutes."
            >
              <Input
                id="ent-auto-logout"
                type="number"
                min={5}
                max={480}
                value={values.autoLogoutMinutes}
                onChange={(event) => updateField('autoLogoutMinutes', event.target.value)}
                error={Boolean(errors.autoLogoutMinutes)}
              />
            </FormField>
          </section>

          <section className="space-y-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <div>
              <h2 className="text-base font-semibold text-[var(--text-primary)]">
                Localization &amp; Notification Defaults
              </h2>
              <p className="text-sm text-[var(--text-secondary)]">
                Set organization-wide timezone, language, currency, and alert channels.
              </p>
            </div>

            <FormField
              id="ent-timezone"
              label="Default Timezone"
              required
              error={errors.timezone}
            >
              <Select
                id="ent-timezone"
                value={values.timezone}
                options={TIMEZONE_OPTIONS}
                onChange={(event) => updateField('timezone', event.target.value)}
                error={Boolean(errors.timezone)}
              />
            </FormField>

            <FormField
              id="ent-language"
              label={t('forms.defaultLanguage')}
              required
              error={errors.defaultLanguage}
            >
              <Select
                id="ent-language"
                value={values.defaultLanguage}
                options={LANGUAGE_OPTIONS}
                onChange={(event) => updateField('defaultLanguage', event.target.value)}
                error={Boolean(errors.defaultLanguage)}
              />
            </FormField>

            <FormField
              id="ent-currency"
              label="Billing Currency"
              required
              error={errors.currency}
            >
              <Select
                id="ent-currency"
                value={values.currency}
                options={CURRENCY_OPTIONS}
                onChange={(event) => updateField('currency', event.target.value)}
                error={Boolean(errors.currency)}
              />
            </FormField>

            <div className="space-y-3 pt-2">
              <Toggle
                label="Default Email Notifications"
                description="Enable email alerts by default for new zones and users."
                checked={values.defaultEmailNotifications}
                onChange={(checked) => updateField('defaultEmailNotifications', checked)}
              />
              <Toggle
                label="Default SMS Notifications"
                description="Enable SMS alerts by default for critical incidents."
                checked={values.defaultSmsNotifications}
                onChange={(checked) => updateField('defaultSmsNotifications', checked)}
              />
            </div>
          </section>
        </div>

        <div className="flex justify-end gap-3">
          <button
            type="button"
            onClick={() => {
              setValues(toFormValues(settings));
              setErrors({});
            }}
            disabled={isSaving}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
          >
            {t('common.discardChanges')}
          </button>
          <button
            type="submit"
            disabled={isSaving}
            className="rounded-lg bg-[var(--accent)] px-5 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
          >
            {isSaving ? t('buttons.saving') : t('actions.saveSettings')}
          </button>
        </div>
      </form>

      <ConfirmDialog
        isOpen={isResetOpen}
        onClose={() => {
          if (!isSaving) setIsResetOpen(false);
        }}
        onConfirm={() => void handleConfirmReset()}
        title={t('actions.resetGlobal')}
        message="Reset all enterprise retention, localization, and notification settings to their factory defaults?"
        confirmLabel={t('actions.resetDefaults')}
        tone="danger"
        isLoading={isSaving}
      />
    </section>
  );
}
