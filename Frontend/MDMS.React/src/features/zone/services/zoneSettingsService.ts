import {
  getZoneSettings as fetchZoneSettings, saveZoneSettings,
} from '../../../services/api/settingsApi';
import { updateUserProfile } from '../../end-user/services/profileService';
import type { User, ZoneSettings } from '../../../shared/types';
import type { UpdateZoneAdminProfileInput, UpdateZoneSettingsInput } from '../types';

export const getZoneSettings = fetchZoneSettings;

export async function updateZoneSettings(zoneId: string, payload: UpdateZoneSettingsInput): Promise<ZoneSettings> {
  const current = await fetchZoneSettings(zoneId);
  const settings = { ...current, ...payload };
  return saveZoneSettings(zoneId, {
    highConsumptionThreshold: settings.highConsumptionThreshold,
    lowConsumptionThreshold: settings.lowConsumptionThreshold,
    lowVoltageThreshold: settings.lowVoltageThreshold,
    highVoltageThreshold: settings.highVoltageThreshold,
    tamperAlertsEnabled: settings.tamperAlertsEnabled ?? current.tamperAlertsEnabled,
    abnormalFrequencyMinutes: settings.abnormalFrequencyMinutes,
    abnormalFrequencyMinReadings: settings.abnormalFrequencyMinReadings,
    abnormalFrequencyMaxReadings: settings.abnormalFrequencyMaxReadings,
    inactiveMeterHours: settings.inactiveMeterHours,
    emailNotifications: settings.emailNotifications,
    smsNotifications: settings.smsNotifications,
    concurrencyToken: current.concurrencyToken,
  });
}

export function updateZoneAdminProfile(adminId: string, payload: UpdateZoneAdminProfileInput): Promise<User> {
  return updateUserProfile(adminId, payload);
}
