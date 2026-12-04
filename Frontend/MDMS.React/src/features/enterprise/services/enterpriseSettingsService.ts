import {
  getEnterpriseSettings as fetchEnterpriseSettings, saveEnterpriseSettings,
} from '../../../services/api/settingsApi';
import type { EnterpriseSettings } from '../../../shared/types';
import type { UpdateEnterpriseSettingsInput } from '../types';

export const ENTERPRISE_SETTINGS_UPDATED_EVENT = 'mdms:enterprise-settings-updated';
export const getEnterpriseSettings = fetchEnterpriseSettings;

export async function updateEnterpriseSettings(payload: UpdateEnterpriseSettingsInput): Promise<EnterpriseSettings> {
  const current = { ...await fetchEnterpriseSettings(), ...payload };
  const settings = await saveEnterpriseSettings({
    dataRetentionDays: current.dataRetentionDays,
    autoLogoutMinutes: current.autoLogoutMinutes,
    auditLogRetentionDays: current.auditLogRetentionDays,
    timezone: current.timezone,
    defaultLanguage: current.defaultLanguage,
    currency: current.currency,
    defaultEmailNotifications: current.defaultEmailNotifications,
    defaultSmsNotifications: current.defaultSmsNotifications,
  });
  window.dispatchEvent(new Event(ENTERPRISE_SETTINGS_UPDATED_EVENT));
  return settings;
}
