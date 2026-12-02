import { useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  FormField,
  Input,
  PageHeader,
  PasswordField,
  Skeleton,
  SkeletonText,
  StatusBadge,
  Tabs,
  ThemeToggle,
  Toggle,
  useToast,
  type TabItem,
} from '../components';
import { ROLE_META } from '../routes';
import type { User, UserRole } from '../types';
import {
  getUserById,
  updateUserProfile,
  updateUserNotificationPreferences,
  type UpdateUserProfileInput,
} from '../../features/end-user/services/profileService';
import { changePassword } from '../../features/auth/services/authService';
import { getZoneSettings, updateZoneSettings } from '../../features/zone/services';
import { getEnterpriseSettings, updateEnterpriseSettings } from '../../features/enterprise/services';
import { DEMO_ZONE_ID } from '../config/demo';
import type { ZoneSettings } from '../types';
import { updateZoneAdminProfile } from '../../features/zone/services';
import {
  getEnterpriseSettings,
  updateEnterpriseSettings,
} from '../../features/enterprise/services/enterpriseSettingsService';
import {
  isEmail,
  isPhone,
  matches,
  minLength,
  passwordRules,
  required,
} from '../utils/validators';
import { useProfileUser } from './useProfileUser';
import { useAuth } from '../../features/auth/AuthProvider';

type ProfileTab = 'profile' | 'security' | 'notifications';

function parseTab(value: string | null): ProfileTab {
  if (value === 'security' || value === 'notifications') {
    return value;
  }
  return 'profile';
}

interface ProfileErrors {
  name?: string;
  email?: string;
  phone?: string;
}

interface ProfileFormSectionProps {
  user: User;
  onSave: (payload: UpdateUserProfileInput) => Promise<User>;
}

function ProfileFormSection({ user, onSave }: ProfileFormSectionProps) {
  const { showToast } = useToast();
  const [name, setName] = useState(user.name);
  const [email, setEmail] = useState(user.email);
  const [phone, setPhone] = useState(user.phone ?? '');
  const [errors, setErrors] = useState<ProfileErrors>({});
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const validateField = (field: keyof ProfileErrors, value: string): string | undefined => {
    if (field === 'name') return required(value, 'Name') ?? minLength(value, 2, 'Name');
    if (field === 'email') return required(value, 'Email') ?? isEmail(value);
    return isPhone(value);
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const nextErrors: ProfileErrors = {
      name: validateField('name', name),
      email: validateField('email', email),
      phone: validateField('phone', phone),
    };
    setErrors(nextErrors);

    if (nextErrors.name || nextErrors.email || nextErrors.phone) {
      return;
    }

    setSaving(true);
    setSaveError(null);
    const payload: UpdateUserProfileInput = {
      name: name.trim(),
      email: email.trim(),
      phone: phone.trim() || undefined,
    };
    try {
      const updatedUser = await onSave(payload);
      setName(updatedUser.name);
      setEmail(updatedUser.email);
      setPhone(updatedUser.phone ?? '');
      showToast({ type: 'success', message: 'Profile details saved.' });
    } catch (error: unknown) {
      setSaveError(error instanceof Error ? error.message : 'Unable to save profile details.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <form
      onSubmit={handleSubmit}
      noValidate
      className="max-w-xl space-y-4 rounded-xl border border-slate-200 bg-white p-6 dark:border-slate-800 dark:bg-slate-900"
    >
      <FormField id="profile-name" label="Full name" required error={errors.name}>
        <Input
          id="profile-name"
          value={name}
          error={errors.name}
          onChange={(e) => {
            const val = e.target.value;
            setName(val);
            if (errors.name) setErrors((p) => ({ ...p, name: validateField('name', val) }));
          }}
          onBlur={() => setErrors((p) => ({ ...p, name: validateField('name', name) }))}
          disabled={saving}
        />
      </FormField>

      <FormField id="profile-email" label="Email address" required error={errors.email}>
        <Input
          id="profile-email"
          type="email"
          value={email}
          error={errors.email}
          onChange={(e) => {
            const val = e.target.value;
            setEmail(val);
            if (errors.email) setErrors((p) => ({ ...p, email: validateField('email', val) }));
          }}
          onBlur={() => setErrors((p) => ({ ...p, email: validateField('email', email) }))}
          disabled={saving}
        />
      </FormField>

      <FormField
        id="profile-phone"
        label="Mobile number"
        hint="10-digit Indian mobile (e.g. +919845012345)"
        error={errors.phone}
      >
        <Input
          id="profile-phone"
          type="tel"
          value={phone}
          error={errors.phone}
          onChange={(e) => {
            const val = e.target.value;
            setPhone(val);
            if (errors.phone) setErrors((p) => ({ ...p, phone: validateField('phone', val) }));
          }}
          onBlur={() => setErrors((p) => ({ ...p, phone: validateField('phone', phone) }))}
          disabled={saving}
        />
      </FormField>

      {saveError ? (
        <p role="alert" className="text-sm text-red-600 dark:text-red-400">{saveError}</p>
      ) : null}

      <div className="pt-2">
        <button
          type="submit"
          disabled={saving}
          className="rounded-lg bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-indigo-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 dark:focus-visible:ring-offset-slate-900"
        >
          {saving ? 'Saving…' : 'Save changes'}
        </button>
      </div>
    </form>
  );
}

function SecurityFormSection({ userId }: { userId: string }) {
  const { showToast } = useToast();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [currentError, setCurrentError] = useState<string | undefined>();
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const rules = passwordRules(newPassword);
  const allRulesPassed = rules.every((rule) => rule.passed);
  const matchError =
    confirmPassword.length > 0
      ? matches(newPassword, confirmPassword, 'Passwords do not match.')
      : undefined;

  const canSubmit =
    currentPassword.trim().length > 0 &&
    allRulesPassed &&
    confirmPassword.length > 0 &&
    !matchError;

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const curErr = required(currentPassword, 'Current password');
    setCurrentError(curErr);

    if (curErr || !canSubmit) {
      return;
    }

    setSubmitError(null);
    setSaving(true);
    try {
      await changePassword(userId, currentPassword, newPassword);
      showToast({ type: 'success', message: 'Password updated.' });
      setCurrentPassword('');
      setNewPassword('');
      setConfirmPassword('');
    } catch (error: unknown) {
      setSubmitError(error instanceof Error ? error.message : 'Unable to update password.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <form
      onSubmit={(event) => void handleSubmit(event)}
      noValidate
      className="max-w-xl space-y-4 rounded-xl border border-slate-200 bg-white p-6 dark:border-slate-800 dark:bg-slate-900"
    >
      <FormField
        id="security-current"
        label="Current password"
        required
        error={currentError}
      >
        <PasswordField
          id="security-current"
          autoComplete="current-password"
          value={currentPassword}
          error={currentError}
          disabled={saving}
          onChange={(e) => {
            const val = e.target.value;
            setCurrentPassword(val);
            if (currentError) setCurrentError(required(val, 'Current password'));
          }}
          onBlur={() => setCurrentError(required(currentPassword, 'Current password'))}
        />
      </FormField>

      <FormField id="security-new" label="New password" required>
        <PasswordField
          id="security-new"
          autoComplete="new-password"
          value={newPassword}
          disabled={saving}
          onChange={(e) => setNewPassword(e.target.value)}
        />
      </FormField>

      <ul
        aria-label="Password requirements"
        className="space-y-1.5 rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs dark:border-slate-800 dark:bg-slate-950/60"
      >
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
        id="security-confirm"
        label="Confirm new password"
        required
        error={matchError}
      >
        <PasswordField
          id="security-confirm"
          autoComplete="new-password"
          value={confirmPassword}
          error={matchError}
          disabled={saving}
          onChange={(e) => setConfirmPassword(e.target.value)}
        />
      </FormField>

      {submitError ? <p role="alert" className="text-sm text-red-600 dark:text-red-400">{submitError}</p> : null}

      <div className="pt-2">
        <button
          type="submit"
          disabled={!canSubmit || saving}
          className="rounded-lg bg-indigo-600 px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition hover:bg-indigo-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500 focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-50 dark:focus-visible:ring-offset-slate-900"
        >
          {saving ? 'Updating…' : 'Update password'}
        </button>
      </div>
    </form>
  );
}

function ZoneNotificationsFormSection({ zoneId }: { zoneId: string }) {
  const { showToast } = useToast();
  const [settings, setSettings] = useState<ZoneSettings | null>(null);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;

    getZoneSettings(zoneId, controller.signal)
      .then((result) => {
        if (active) setSettings(result);
      })
      .catch((loadError: unknown) => {
        if (!active || controller.signal.aborted) return;
        setError(loadError instanceof Error ? loadError.message : 'Unable to load notification preferences.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [zoneId]);

  async function updateNotification(
    key: 'emailNotifications' | 'smsNotifications',
    checked: boolean,
  ) {
    if (!settings) return;
    setSaving(true);
    setError(null);
    try {
      const payload = key === 'emailNotifications'
        ? { emailNotifications: checked }
        : { smsNotifications: checked };
      const updated = await updateZoneSettings(settings.id, payload);
      setSettings(updated);
      showToast({ type: 'success', message: 'Notification preference saved.' });
    } catch (saveError: unknown) {
      setError(saveError instanceof Error ? saveError.message : 'Unable to save notification preference.');
    } finally {
      setSaving(false);
    }
  }

  if (loading) {
    return <p role="status" className="text-sm text-[var(--text-secondary)]">Loading notification preferences…</p>;
  }

  if (!settings) {
    return <p role="alert" className="text-sm text-[var(--status-danger-text)]">{error ?? 'Notification preferences are unavailable.'}</p>;
  }

  return (
    <section className="max-w-xl space-y-5 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-6">
      <div>
        <h2 className="text-base font-semibold text-[var(--text-primary)]">Zone notification preferences</h2>
        <p className="mt-1 text-sm text-[var(--text-secondary)]">These channels follow the zone settings for {zoneId}.</p>
      </div>
      <div className="flex items-center justify-between gap-4 border-b border-[var(--border-subtle)] pb-5">
        <div>
          <h3 className="text-sm font-medium text-[var(--text-primary)]">Appearance</h3>
          <p className="text-xs text-[var(--text-secondary)]">Theme preference is saved in this browser.</p>
        </div>
        <ThemeToggle />
      </div>
      <Toggle
        checked={settings.emailNotifications}
        onChange={(checked) => void updateNotification('emailNotifications', checked)}
        label="Email notifications"
        description="Receive zone alert and threshold notifications by email."
        disabled={saving}
      />
      <div className="border-t border-[var(--border-subtle)] pt-5">
        <Toggle
          checked={settings.smsNotifications}
          onChange={(checked) => void updateNotification('smsNotifications', checked)}
          label="SMS notifications"
          description="Receive urgent zone notifications by text message."
          disabled={saving}
        />
      </div>
      {error ? <p role="alert" className="text-sm text-[var(--status-danger-text)]">{error}</p> : null}
    </section>
  );
}

function NotificationsFormSection({ role, userId }: { role: UserRole; userId?: string }) {
function NotificationsFormSection({ user, onUserUpdated }: { user: User; onUserUpdated: (user: User) => void }) {
  const { showToast } = useToast();
  const [emailEnabled, setEmailEnabled] = useState(true);
  const [smsEnabled, setSmsEnabled] = useState(false);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    let active = true;
    setLoading(true);
    setError(null);

    const loadPreferences = role === 'enterprise'
      ? getEnterpriseSettings(controller.signal).then((settings) => {
          if (!active) return;
          setEmailEnabled(settings.defaultEmailNotifications);
          setSmsEnabled(settings.defaultSmsNotifications);
        })
      : userId
        ? getUserById(userId, controller.signal).then((user) => {
            if (!active) return;
            setEmailEnabled(user.notificationPreferences?.email ?? true);
            setSmsEnabled(user.notificationPreferences?.sms ?? false);
          })
        : Promise.reject(new Error('Profile preferences are unavailable.'));

    loadPreferences
      .catch((loadError: unknown) => {
        if (!active || controller.signal.aborted) return;
        setError(loadError instanceof Error ? loadError.message : 'Unable to load notification preferences.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [role, userId]);

  const handleToggle = async (channel: 'Email' | 'SMS', next: boolean) => {
    const nextEmail = channel === 'Email' ? next : emailEnabled;
    const nextSms = channel === 'SMS' ? next : smsEnabled;
    setSaving(true);
    setError(null);
    try {
      if (role === 'enterprise') {
        const updated = await updateEnterpriseSettings({
          defaultEmailNotifications: nextEmail,
          defaultSmsNotifications: nextSms,
        });
        setEmailEnabled(updated.defaultEmailNotifications);
        setSmsEnabled(updated.defaultSmsNotifications);
      } else if (userId) {
        const updated = await updateUserProfile(userId, {
          notificationPreferences: { email: nextEmail, sms: nextSms },
        });
        setEmailEnabled(updated.notificationPreferences?.email ?? nextEmail);
        setSmsEnabled(updated.notificationPreferences?.sms ?? nextSms);
      } else {
        throw new Error('Profile preferences are unavailable.');
      }
      showToast({ type: 'success', message: `${channel} notification preference saved.` });
    } catch (saveError: unknown) {
      setError(saveError instanceof Error ? saveError.message : 'Unable to save notification preference.');
    } finally {
      setSaving(false);
    }
  };

  if (loading) {
    return <p role="status" className="text-sm text-[var(--text-secondary)]">Loading notification preferences…</p>;
  }
  const [emailEnabled, setEmailEnabled] = useState(user.emailNotifications ?? true);
  const [smsEnabled, setSmsEnabled] = useState(user.smsNotifications ?? false);
  const [saving, setSaving] = useState(false);
  const [loading, setLoading] = useState(user.role === 'enterprise');
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (user.role !== 'enterprise') return;
    const controller = new AbortController();
    setLoading(true);
    getEnterpriseSettings(controller.signal)
      .then((settings) => {
        setEmailEnabled(settings.defaultEmailNotifications);
        setSmsEnabled(settings.defaultSmsNotifications);
      })
      .catch((loadError: unknown) => {
        if (!controller.signal.aborted) {
          setError(loadError instanceof Error ? loadError.message : 'Unable to load notification preferences.');
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [user.id, user.role]);

  const handleToggle = async (channel: 'Email' | 'SMS', next: boolean) => {
    const previous = channel === 'Email' ? emailEnabled : smsEnabled;
    if (channel === 'Email') setEmailEnabled(next);
    else setSmsEnabled(next);
    setSaving(true);
    setError(null);
    try {
      if (user.role === 'enterprise') {
        const updated = await updateEnterpriseSettings(channel === 'Email'
          ? { defaultEmailNotifications: next }
          : { defaultSmsNotifications: next });
        setEmailEnabled(updated.defaultEmailNotifications);
        setSmsEnabled(updated.defaultSmsNotifications);
      } else {
        const updatedUser = await updateUserNotificationPreferences(user.id, channel === 'Email'
          ? { emailNotifications: next }
          : { smsNotifications: next });
        onUserUpdated(updatedUser);
      }
      showToast({ type: 'success', message: `${channel} notification preference saved.` });
    } catch (saveError: unknown) {
      if (channel === 'Email') setEmailEnabled(previous);
      else setSmsEnabled(previous);
      setError(saveError instanceof Error ? saveError.message : 'Unable to save notification preference.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="max-w-xl space-y-5 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-6">
      <div>
        <h2 className="text-sm font-medium text-[var(--text-primary)]">Notification preferences</h2>
        <p className="mt-1 text-xs text-[var(--text-secondary)]">
          {role === 'enterprise' ? 'Set default notification channels for the organization.' : 'Choose how you receive account updates.'}
        </p>
      </div>
      <div className="flex items-center justify-between gap-4">
        <div>
          <h3 className="text-sm font-medium text-[var(--text-primary)]">Appearance</h3>
          <p className="text-xs text-[var(--text-secondary)]">Theme preference is saved in this browser.</p>
        </div>
        <ThemeToggle />
      </div>
      <Toggle
        checked={emailEnabled}
        onChange={(checked) => void handleToggle('Email', checked)}
        onChange={(checked) => void handleToggle('Email', checked)}
        label="Email notifications"
        description={role === 'enterprise' ? 'Enable email notifications by default across the organization.' : 'Receive bill statements, payment receipts, and maintenance updates.'}
        disabled={saving}
        description="Receive monthly bill statements, payment receipts, and maintenance updates."
        disabled={saving || loading}
      />

      <div className="border-t border-[var(--border-subtle)] pt-5">
        <Toggle
          checked={smsEnabled}
          onChange={(checked) => void handleToggle('SMS', checked)}
          onChange={(checked) => void handleToggle('SMS', checked)}
          label="SMS notifications"
          description={role === 'enterprise' ? 'Enable SMS notifications by default across the organization.' : 'Receive urgent payment due reminders and high consumption alerts by SMS.'}
          disabled={saving}
          description="Receive urgent payment due reminders and high consumption alerts via SMS."
          disabled={saving || loading}
        />
      </div>
      {error ? <p role="alert" className="text-sm text-[var(--status-danger-text)]">{error}</p> : null}
      {error ? <p role="alert" className="text-sm text-red-600 dark:text-red-400">{error}</p> : null}
    </div>
  );
}

function profileInitials(name: string): string {
  return name
    .trim()
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join('') || '?';
}

function ProfileOverviewCard({ user }: { user: User }) {
  return (
    <section className="flex flex-col gap-5 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)] sm:flex-row sm:items-center">
      <div
        aria-hidden="true"
        className="flex h-16 w-16 shrink-0 items-center justify-center rounded-full bg-[var(--accent-soft)] text-xl font-semibold text-[var(--accent-text)]"
      >
        {profileInitials(user.name)}
      </div>
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <h2 className="text-lg font-semibold text-[var(--text-primary)]">{user.name}</h2>
          <StatusBadge status={user.role} label={ROLE_META[user.role].label} />
          <StatusBadge
            status={user.status === 'deactivated' ? 'inactive' : user.status}
            label={user.status === 'deactivated' ? 'Inactive' : 'Active'}
          />
        </div>
        <dl className="mt-3 grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
          <div className="min-w-0">
            <dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Email</dt>
            <dd className="mt-0.5 truncate text-[var(--text-secondary)]">{user.email}</dd>
          </div>
          <div>
            <dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Assigned zone</dt>
            <dd className="mt-0.5 text-[var(--text-secondary)]">{user.zoneName ?? user.zoneId ?? 'Not assigned'}</dd>
          </div>
          {user.phone ? (
            <div>
              <dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Phone</dt>
              <dd className="mt-0.5 text-[var(--text-secondary)]">{user.phone}</dd>
            </div>
          ) : null}
        </dl>
      </div>
    </section>
  );
}

export default function ProfilePage() {
  const [searchParams, setSearchParams] = useSearchParams();
  const activeTab = parseTab(searchParams.get('tab'));
  const { role, user, loading, error, reload } = useProfileUser();
  const { updateUser } = useAuth();

  async function saveProfile(userId: string, payload: UpdateUserProfileInput): Promise<User> {
    const updatedUser = role === 'zone'
      ? await updateZoneAdminProfile(userId, payload)
      : await updateUserProfile(userId, payload);
    updateUser(updatedUser);
    reload();
    return updatedUser;
  }

  const tabs: TabItem[] = [
    { id: 'profile', label: 'Profile' },
    { id: 'security', label: 'Security' },
    { id: 'notifications', label: 'Notifications' },
  ];

  const handleTabChange = (tabId: string) => {
    setSearchParams({ tab: tabId }, { replace: true });
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title="Profile & Settings"
        subtitle={`Signed in as ${ROLE_META[role].label}${user ? ` (${user.id})` : ''}.`}
      />

      {user ? <ProfileOverviewCard user={user} /> : null}

      <Tabs
        id="profile-tabs"
        tabs={tabs}
        activeTabId={activeTab}
        onChange={handleTabChange}
        ariaLabel="Profile sections"
      />

      {activeTab === 'profile' ? (
        loading ? (
          <div className="max-w-xl space-y-4 rounded-xl border border-slate-200 bg-white p-6 dark:border-slate-800 dark:bg-slate-900">
            <Skeleton className="h-4 w-24" />
            <Skeleton className="h-10 w-full" />
            <SkeletonText lines={3} />
          </div>
        ) : error || !user ? (
          <div
            role="alert"
            className="flex max-w-xl flex-col items-start justify-between gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-800 sm:flex-row sm:items-center dark:border-red-800/60 dark:bg-red-950/40 dark:text-red-200"
          >
            <p>{error ?? 'Unable to load profile.'}</p>
            <button
              type="button"
              onClick={reload}
              className="shrink-0 rounded-lg bg-red-600 px-3.5 py-1.5 text-xs font-semibold text-white transition hover:bg-red-700"
            >
              Try again
            </button>
          </div>
        ) : (
          <ProfileFormSection
            key={user.id}
            user={user}
            onSave={(payload) => saveProfile(user.id, payload)}
          />
        )
      ) : activeTab === 'security' ? (
        user ? <SecurityFormSection userId={user.id} /> : <p role="status">Loading profile…</p>
      ) : role === 'zone' ? (
        user ? (
          <ZoneNotificationsFormSection zoneId={user.zoneId ?? DEMO_ZONE_ID} />
        ) : loading ? (
          <p role="status" className="text-sm text-slate-500 dark:text-slate-400">Loading zone profile…</p>
        ) : (
          <p role="alert" className="text-sm text-red-600 dark:text-red-400">{error ?? 'Zone profile is unavailable.'}</p>
        )
      ) : (
        <NotificationsFormSection role={role} userId={user?.id} />
        user ? (
          <NotificationsFormSection user={user} onUserUpdated={updateUser} />
        ) : (
          <p role="status">Loading profile…</p>
        )
      )}
    </div>
  );
}
