import { useTranslation } from 'react-i18next';
import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import {
  ConfirmDialog,
  EmptyState,
  FormField,
  Input,
  PageHeader,
  Toggle,
} from '../../../shared/components';
import type { ZoneSettings } from '../../../shared/types';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import { getZoneSettings, updateZoneSettings } from '../services';
import type { UpdateZoneSettingsInput } from '../types';

interface ZoneSettingsFormValues {
  highConsumptionThreshold: string;
  lowConsumptionThreshold: string;
  lowVoltageThreshold: string;
  highVoltageThreshold: string;
  abnormalFrequencyMinutes: string;
  abnormalFrequencyMinReadings: string;
  abnormalFrequencyMaxReadings: string;
  inactiveMeterDays: string;
  emailNotifications: boolean;
  smsNotifications: boolean;
  tamperAlertsEnabled: boolean;
}

type ZoneSettingsField = keyof ZoneSettingsFormValues;
type ZoneSettingsErrors = Partial<Record<ZoneSettingsField, string>>;

const DEFAULT_SETTINGS_VALUES: ZoneSettingsFormValues = {
  highConsumptionThreshold: '25',
  lowConsumptionThreshold: '1',
  lowVoltageThreshold: '',
  highVoltageThreshold: '',
  abnormalFrequencyMinutes: '15',
  abnormalFrequencyMinReadings: '1',
  abnormalFrequencyMaxReadings: '100',
  inactiveMeterDays: '1',
  emailNotifications: true,
  smsNotifications: false,
  tamperAlertsEnabled: true,
};

function toFormValues(settings: ZoneSettings): ZoneSettingsFormValues {
  return {
    highConsumptionThreshold: String(settings.highConsumptionThreshold),
    lowConsumptionThreshold: String(settings.lowConsumptionThreshold),
    lowVoltageThreshold: settings.lowVoltageThreshold == null ? '' : String(settings.lowVoltageThreshold),
    highVoltageThreshold: settings.highVoltageThreshold == null ? '' : String(settings.highVoltageThreshold),
    abnormalFrequencyMinutes: String(settings.abnormalFrequencyMinutes),
    abnormalFrequencyMinReadings: String(settings.abnormalFrequencyMinReadings),
    abnormalFrequencyMaxReadings: String(settings.abnormalFrequencyMaxReadings),
    inactiveMeterDays: String(settings.inactiveMeterHours / 24),
    emailNotifications: settings.emailNotifications,
    smsNotifications: settings.smsNotifications,
    tamperAlertsEnabled: settings.tamperAlertsEnabled ?? true,
  };
}

function validateForm(values: ZoneSettingsFormValues): ZoneSettingsErrors {
  const errors: ZoneSettingsErrors = {};
  const highConsumption = Number(values.highConsumptionThreshold);
  const lowConsumption = Number(values.lowConsumptionThreshold);
  const abnormalFrequency = Number(values.abnormalFrequencyMinutes);
  const minimumReadings = Number(values.abnormalFrequencyMinReadings);
  const maximumReadings = Number(values.abnormalFrequencyMaxReadings);
  const inactiveHours = Number(values.inactiveMeterDays) * 24;
  const lowVoltageText = values.lowVoltageThreshold.trim();
  const highVoltageText = values.highVoltageThreshold.trim();

  if (!Number.isFinite(highConsumption) || highConsumption <= 0) {
    errors.highConsumptionThreshold = 'Enter a threshold greater than zero.';
  }
  if (!Number.isFinite(lowConsumption) || lowConsumption < 0 || lowConsumption >= highConsumption) {
    errors.lowConsumptionThreshold = 'Enter a value from zero to below the consumption spike threshold.';
  }
  if (!Number.isInteger(abnormalFrequency) || abnormalFrequency < 1 || abnormalFrequency > 1440) {
    errors.abnormalFrequencyMinutes = 'Enter a window from 1 to 1440 minutes.';
  }
  if (!values.abnormalFrequencyMinReadings.trim() || !Number.isInteger(minimumReadings) ||
    minimumReadings < 0 || minimumReadings > maximumReadings) {
    errors.abnormalFrequencyMinReadings = 'Enter a whole number from zero up to the maximum.';
  }
  if (!Number.isInteger(maximumReadings) || maximumReadings < 1 || maximumReadings > 10000) {
    errors.abnormalFrequencyMaxReadings = 'Enter a whole number from 1 to 10000.';
  }
  if (!Number.isFinite(inactiveHours) || inactiveHours < 1 || inactiveHours > 720) {
    errors.inactiveMeterDays = 'Enter a duration from one hour up to 30 days.';
  }

  if (lowVoltageText || highVoltageText) {
    const lowVoltage = Number(lowVoltageText);
    const highVoltage = Number(highVoltageText);
    if (!lowVoltageText || !Number.isFinite(lowVoltage) || lowVoltage <= 0) {
      errors.lowVoltageThreshold = 'Enter a positive lower voltage limit.';
    }
    if (!highVoltageText || !Number.isFinite(highVoltage) || highVoltage <= 0) {
      errors.highVoltageThreshold = 'Enter a positive upper voltage limit.';
    }
    if (lowVoltageText && highVoltageText && lowVoltage >= highVoltage) {
      errors.highVoltageThreshold = 'Upper voltage limit must be greater than the lower limit.';
    }
  }

  return errors;
}

function numberOrUndefined(value: string): number | undefined {
  const trimmed = value.trim();
  if (!trimmed) return undefined;
  const parsed = Number(trimmed);
  return Number.isFinite(parsed) ? parsed : undefined;
}

export default function ZoneSettingsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const zoneId = user?.zoneId ?? '';
  const zoneName = useZoneDisplayName(zoneId, user?.zoneName);
  const [settings, setSettings] = useState<ZoneSettings | null>(null);
  const [values, setValues] = useState<ZoneSettingsFormValues | null>(null);
  const [errors, setErrors] = useState<ZoneSettingsErrors>({});
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [reloadCount, setReloadCount] = useState(0);
  const [confirmReset, setConfirmReset] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadSettings() {
      setLoading(true);
      setLoadError(null);
      try {
        const result = await getZoneSettings(zoneId, controller.signal);
        if (!cancelled) {
          setSettings(result);
          setValues(toFormValues(result));
        }
      } catch (error: unknown) {
        if (cancelled || controller.signal.aborted) return;
        setLoadError(error instanceof Error ? error.message : 'Unable to load zone settings.');
      } finally {
        if (!cancelled) setLoading(false);
      }
    }

    void loadSettings();
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [reloadCount, zoneId]);

  function updateField<K extends ZoneSettingsField>(key: K, value: ZoneSettingsFormValues[K]) {
    setValues((current) => current ? { ...current, [key]: value } : current);
    setSaved(false);
    setSaveError(null);
  }

  function resetFormToDefaults() {
    setValues({ ...DEFAULT_SETTINGS_VALUES });
    setErrors({});
    setSaveError(null);
    setSaved(false);
    setConfirmReset(false);
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!settings || !values) return;

    const nextErrors = validateForm(values);
    setErrors(nextErrors);
    if (Object.values(nextErrors).some(Boolean)) return;

    const lowVoltageThreshold = numberOrUndefined(values.lowVoltageThreshold);
    const highVoltageThreshold = numberOrUndefined(values.highVoltageThreshold);
    const payload: UpdateZoneSettingsInput = {
      highConsumptionThreshold: Number(values.highConsumptionThreshold),
      lowConsumptionThreshold: Number(values.lowConsumptionThreshold),
      abnormalFrequencyMinutes: Number(values.abnormalFrequencyMinutes),
      abnormalFrequencyMinReadings: Number(values.abnormalFrequencyMinReadings),
      abnormalFrequencyMaxReadings: Number(values.abnormalFrequencyMaxReadings),
      inactiveMeterHours: Math.round(Number(values.inactiveMeterDays) * 24),
      emailNotifications: values.emailNotifications,
      smsNotifications: values.smsNotifications,
      tamperAlertsEnabled: values.tamperAlertsEnabled,
      lowVoltageThreshold: lowVoltageThreshold ?? null,
      highVoltageThreshold: highVoltageThreshold ?? null,
    };

    setSaving(true);
    setSaveError(null);
    setSaved(false);
    try {
      const updated = await updateZoneSettings(settings.zoneId, payload);
      setSettings(updated);
      setValues(toFormValues(updated));
      setSaved(true);
    } catch (error: unknown) {
      setSaveError(error instanceof Error ? error.message : 'Unable to save zone settings.');
    } finally {
      setSaving(false);
    }
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.zoneSettings')}
        subtitle={`Configure alert thresholds and notification channels for ${zoneName ?? 'your zone'}.`}
        actions={(
          <>
            <button
              type="button"
              onClick={() => setConfirmReset(true)}
              disabled={loading || saving || !settings}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {t('actions.resetDefaults')}
            </button>
            <button
              type="submit"
              form="zone-settings-form"
              disabled={loading || saving || !settings}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {saving ? t('buttons.saving') : t('actions.saveSettings')}
            </button>
          </>
        )}
      />

      {loadError ? (
        <EmptyState
          title={t('messages.zoneSettingsFailed')}
          description={loadError}
          action={{ label: 'Retry', onClick: () => setReloadCount((count) => count + 1) }}
        />
      ) : loading || !values ? (
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-6 text-sm text-[var(--text-secondary)]" role="status">
          Loading settings…
        </div>
      ) : (
        <form id="zone-settings-form" onSubmit={(event) => void handleSubmit(event)} className="space-y-6">
          <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)] sm:p-6">
            <h2 className="text-base font-semibold text-[var(--text-primary)]">Consumption and meter rules</h2>
            <p className="mt-1 text-sm text-[var(--text-secondary)]">Set thresholds used to flag unusual usage and meter activity.</p>
            <div className="mt-5 grid gap-5 sm:grid-cols-2">
              <FormField
                id="high-consumption-threshold"
                label="Consumption spike threshold (%)"
                hint="Flag usage increases above this percentage."
                error={errors.highConsumptionThreshold}
                required
              >
                <Input
                  id="high-consumption-threshold"
                  type="number"
                  min="1"
                  step="0.1"
                  value={values.highConsumptionThreshold}
                  error={errors.highConsumptionThreshold}
                  onChange={(event) => updateField('highConsumptionThreshold', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField
                id="low-consumption-threshold"
                label="Low consumption threshold (%)"
                hint="Keep this at or below the spike threshold."
                error={errors.lowConsumptionThreshold}
                required
              >
                <Input
                  id="low-consumption-threshold"
                  type="number"
                  min="0"
                  step="0.1"
                  value={values.lowConsumptionThreshold}
                  error={errors.lowConsumptionThreshold}
                  onChange={(event) => updateField('lowConsumptionThreshold', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField
                id="low-voltage-threshold"
                label="Low voltage alert limit (V)"
                hint="Optional; leave blank to disable voltage limit checks."
                error={errors.lowVoltageThreshold}
              >
                <Input
                  id="low-voltage-threshold"
                  type="number"
                  min="1"
                  step="1"
                  value={values.lowVoltageThreshold}
                  error={errors.lowVoltageThreshold}
                  onChange={(event) => updateField('lowVoltageThreshold', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField
                id="high-voltage-threshold"
                label="High voltage alert limit (V)"
                hint="Must be greater than the low voltage limit."
                error={errors.highVoltageThreshold}
              >
                <Input
                  id="high-voltage-threshold"
                  type="number"
                  min="1"
                  step="1"
                  value={values.highVoltageThreshold}
                  error={errors.highVoltageThreshold}
                  onChange={(event) => updateField('highVoltageThreshold', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField
                id="abnormal-frequency-minutes"
                label="Reading frequency window (minutes)"
                error={errors.abnormalFrequencyMinutes}
                required
              >
                <Input
                  id="abnormal-frequency-minutes"
                  type="number"
                  min="1"
                  step="1"
                  value={values.abnormalFrequencyMinutes}
                  error={errors.abnormalFrequencyMinutes}
                  onChange={(event) => updateField('abnormalFrequencyMinutes', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField id="minimum-window-readings" label="Minimum readings per window" error={errors.abnormalFrequencyMinReadings} required>
                <Input
                  id="minimum-window-readings"
                  type="number"
                  min="0"
                  step="1"
                  value={values.abnormalFrequencyMinReadings}
                  error={errors.abnormalFrequencyMinReadings}
                  onChange={(event) => updateField('abnormalFrequencyMinReadings', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField id="maximum-window-readings" label="Maximum readings per window" error={errors.abnormalFrequencyMaxReadings} required>
                <Input
                  id="maximum-window-readings"
                  type="number"
                  min="1"
                  max="10000"
                  step="1"
                  value={values.abnormalFrequencyMaxReadings}
                  error={errors.abnormalFrequencyMaxReadings}
                  onChange={(event) => updateField('abnormalFrequencyMaxReadings', event.target.value)}
                  disabled={saving}
                />
              </FormField>
              <FormField
                id="inactive-meter-days"
                label="Inactive meter alert duration (days)"
                error={errors.inactiveMeterDays}
                required
              >
                <Input
                  id="inactive-meter-days"
                  type="number"
                  min="0"
                  max="30"
                  step="any"
                  value={values.inactiveMeterDays}
                  error={errors.inactiveMeterDays}
                  onChange={(event) => updateField('inactiveMeterDays', event.target.value)}
                  disabled={saving}
                />
              </FormField>
            </div>
            <div className="mt-5 border-t border-[var(--border-subtle)] pt-5">
              <Toggle
                checked={values.tamperAlertsEnabled}
                onChange={(checked) => updateField('tamperAlertsEnabled', checked)}
                label="Tamper alerts"
                description="Create an alert when tampering is detected for a meter in this zone."
                disabled={saving}
              />
            </div>
          </section>

          <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)] sm:p-6">
            <h2 className="text-base font-semibold text-[var(--text-primary)]">{t('navigation.notifications')}</h2>
            <p className="mt-1 text-sm text-[var(--text-secondary)]">Choose which channels receive zone alerts.</p>
            <div className="mt-5 divide-y divide-[var(--border-subtle)]">
              <Toggle
                checked={values.emailNotifications}
                onChange={(checked) => updateField('emailNotifications', checked)}
                label={t('forms.emailNotifications')}
                description="Send alert and threshold notifications to the zone administrator by email."
                disabled={saving}
                className="py-4 first:pt-0"
              />
              <Toggle
                checked={values.smsNotifications}
                onChange={(checked) => updateField('smsNotifications', checked)}
                label={t('forms.smsNotifications')}
                description="Send urgent zone notifications by text message."
                disabled={saving}
                className="py-4 last:pb-0"
              />
            </div>
          </section>

          {saveError ? (
            <p role="alert" className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]">
              {saveError}
            </p>
          ) : null}
          {saved ? (
            <p role="status" className="rounded-lg border border-[var(--status-success)] bg-[var(--status-success-soft)] px-4 py-3 text-sm text-[var(--status-success-text)]">
              Zone settings saved.
            </p>
          ) : null}

        </form>
      )}

      <ConfirmDialog
        isOpen={confirmReset}
        onClose={() => setConfirmReset(false)}
        onConfirm={resetFormToDefaults}
        title={t('actions.resetZone')}
        message="Restore the default values in this form? You will still need to save to apply them to the zone."
        confirmLabel={t('actions.resetDefaults')}
      />
    </section>
  );
}
