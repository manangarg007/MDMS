import { useEffect, useState } from 'react';
import type { FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  ConfirmDialog,
  EmptyState,
  FormField,
  Input,
  PageHeader,
  Toggle,
} from '../../../shared/components';
import { DEMO_ZONE_ID } from '../../../shared/config/demo';
import type { ZoneSettings } from '../../../shared/types';
import { getZoneSettings, updateZoneSettings } from '../services';
import type { UpdateZoneSettingsInput } from '../types';

interface ZoneSettingsFormValues {
  highConsumptionThreshold: string;
  lowConsumptionThreshold: string;
  lowVoltageThreshold: string;
  highVoltageThreshold: string;
  abnormalFrequencyMinutes: string;
  inactiveMeterHours: string;
  emailNotifications: boolean;
  smsNotifications: boolean;
  tamperAlertsEnabled: boolean;
}

type ZoneSettingsField = keyof ZoneSettingsFormValues;
type ZoneSettingsErrors = Partial<Record<ZoneSettingsField, string>>;

const ACTIVE_ZONE_STORAGE_KEY = 'mdms_active_zone_id';
const DEFAULT_SETTINGS_VALUES: ZoneSettingsFormValues = {
  highConsumptionThreshold: '25',
  lowConsumptionThreshold: '1',
  lowVoltageThreshold: '',
  highVoltageThreshold: '',
  abnormalFrequencyMinutes: '15',
  inactiveMeterHours: '24',
  emailNotifications: true,
  smsNotifications: false,
  tamperAlertsEnabled: true,
};

function resolveActiveZoneId(searchParams: URLSearchParams): string {
  const fromQuery = searchParams.get('zoneId')?.trim();
  if (fromQuery) return fromQuery;
  if (typeof window !== 'undefined') {
    const fromStorage = window.localStorage.getItem(ACTIVE_ZONE_STORAGE_KEY)?.trim();
    if (fromStorage) return fromStorage;
  }
  return DEMO_ZONE_ID;
}

function toFormValues(settings: ZoneSettings): ZoneSettingsFormValues {
  return {
    highConsumptionThreshold: String(settings.highConsumptionThreshold),
    lowConsumptionThreshold: String(settings.lowConsumptionThreshold),
    lowVoltageThreshold: settings.lowVoltageThreshold == null ? '' : String(settings.lowVoltageThreshold),
    highVoltageThreshold: settings.highVoltageThreshold == null ? '' : String(settings.highVoltageThreshold),
    abnormalFrequencyMinutes: String(settings.abnormalFrequencyMinutes),
    inactiveMeterHours: String(settings.inactiveMeterHours),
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
  const inactiveHours = Number(values.inactiveMeterHours);
  const lowVoltageText = values.lowVoltageThreshold.trim();
  const highVoltageText = values.highVoltageThreshold.trim();

  if (!Number.isFinite(highConsumption) || highConsumption <= 0) {
    errors.highConsumptionThreshold = 'Enter a threshold greater than zero.';
  }
  if (!Number.isFinite(lowConsumption) || lowConsumption < 0 || lowConsumption > highConsumption) {
    errors.lowConsumptionThreshold = 'Enter a value from zero up to the consumption spike threshold.';
  }
  if (!Number.isInteger(abnormalFrequency) || abnormalFrequency < 1) {
    errors.abnormalFrequencyMinutes = 'Enter at least 1 minute.';
  }
  if (!Number.isFinite(inactiveHours) || inactiveHours < 1) {
    errors.inactiveMeterHours = 'Enter at least 1 hour.';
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
  const [searchParams] = useSearchParams();
  const zoneId = resolveActiveZoneId(searchParams);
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
      inactiveMeterHours: Number(values.inactiveMeterHours),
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
      const updated = await updateZoneSettings(settings.id, payload);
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
        title="Zone Settings & Configuration"
        subtitle={`Configure alert thresholds and notification channels for zone ${zoneId}.`}
        actions={(
          <>
            <button
              type="button"
              onClick={() => setConfirmReset(true)}
              disabled={loading || saving || !settings}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              Reset defaults
            </button>
            <button
              type="submit"
              form="zone-settings-form"
              disabled={loading || saving || !settings}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {saving ? 'Saving…' : 'Save settings'}
            </button>
          </>
        )}
      />

      {loadError ? (
        <EmptyState
          title="Could not load zone settings"
          description={loadError}
          action={{ label: 'Retry', onClick: () => setReloadCount((count) => count + 1) }}
        />
      ) : loading || !values ? (
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-6 text-sm text-[var(--text-secondary)]" role="status">
          Loading settings…
        </div>
      ) : (
        <form id="zone-settings-form" onSubmit={(event) => void handleSubmit(event)} className="space-y-6">
        <form onSubmit={(event) => void handleSubmit(event)} className="space-y-6">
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
                label="Abnormal reading frequency (minutes)"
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
              <FormField
                id="inactive-meter-hours"
                label="Inactive meter alert duration (hours)"
                error={errors.inactiveMeterHours}
                required
              >
                <Input
                  id="inactive-meter-hours"
                  type="number"
                  min="1"
                  step="1"
                  value={values.inactiveMeterHours}
                  error={errors.inactiveMeterHours}
                  onChange={(event) => updateField('inactiveMeterHours', event.target.value)}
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
            <h2 className="text-base font-semibold text-[var(--text-primary)]">Notifications</h2>
            <p className="mt-1 text-sm text-[var(--text-secondary)]">Choose which channels receive zone alerts.</p>
            <div className="mt-5 divide-y divide-[var(--border-subtle)]">
              <Toggle
                checked={values.emailNotifications}
                onChange={(checked) => updateField('emailNotifications', checked)}
                label="Email notifications"
                description="Send alert and threshold notifications to the zone administrator by email."
                disabled={saving}
                className="py-4 first:pt-0"
              />
              <Toggle
                checked={values.smsNotifications}
                onChange={(checked) => updateField('smsNotifications', checked)}
                label="SMS notifications"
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
        title="Reset zone settings?"
        message="Restore the default values in this form? You will still need to save to apply them to the zone."
        confirmLabel="Reset defaults"
      />
          <div className="flex justify-end">
            <button
              type="submit"
              disabled={saving}
              className="rounded-lg bg-[var(--accent)] px-5 py-2.5 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {saving ? 'Saving…' : 'Save settings'}
            </button>
          </div>
        </form>
      )}
    </section>
  );
}
