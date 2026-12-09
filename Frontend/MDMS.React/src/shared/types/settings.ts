export interface ZoneSettings {
  id: string;
  zoneId: string;
  highConsumptionThreshold: number;
  lowConsumptionThreshold: number;
  lowVoltageThreshold?: number | null;
  highVoltageThreshold?: number | null;
  tamperAlertsEnabled?: boolean;
  abnormalFrequencyMinutes: number;
  abnormalFrequencyMinReadings: number;
  abnormalFrequencyMaxReadings: number;
  inactiveMeterHours: number;
  emailNotifications: boolean;
  smsNotifications: boolean;
  concurrencyToken?: string;
}

export interface EnterpriseSettings {
  id: string;
  dataRetentionDays: number;
  autoLogoutMinutes: number;
  auditLogRetentionDays: number;
  timezone: string;
  defaultLanguage: string;
  currency: string;
  defaultEmailNotifications: boolean;
  defaultSmsNotifications: boolean;
  concurrencyToken?: string;
}
