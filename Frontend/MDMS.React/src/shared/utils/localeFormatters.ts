import i18n from '../../i18n';
import type { EnterpriseSettings } from '../types';

export interface EnterpriseFormattingConfig {
  currency: string;
  timezone: string;
  defaultLanguage: string;
}

const STORAGE_KEY = 'mdms_enterprise_locale_settings';

const DEFAULT_CONFIG: EnterpriseFormattingConfig = {
  currency: 'INR',
  timezone: 'Asia/Kolkata',
  defaultLanguage: 'en-IN',
};

function readStoredConfig(): EnterpriseFormattingConfig {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_CONFIG;
    const parsed = JSON.parse(raw) as Partial<EnterpriseFormattingConfig>;
    return {
      currency: typeof parsed.currency === 'string' && parsed.currency.trim() ? parsed.currency.trim() : DEFAULT_CONFIG.currency,
      timezone: typeof parsed.timezone === 'string' && parsed.timezone.trim() ? parsed.timezone.trim() : DEFAULT_CONFIG.timezone,
      defaultLanguage: typeof parsed.defaultLanguage === 'string' && parsed.defaultLanguage.trim()
        ? parsed.defaultLanguage.trim()
        : DEFAULT_CONFIG.defaultLanguage,
    };
  } catch {
    return DEFAULT_CONFIG;
  }
}

let activeConfig: EnterpriseFormattingConfig = readStoredConfig();

export function syncEnterpriseFormattingSettings(
  settings: Pick<EnterpriseSettings, 'currency' | 'timezone' | 'defaultLanguage'>,
): void {
  activeConfig = {
    currency: settings.currency?.trim() || DEFAULT_CONFIG.currency,
    timezone: settings.timezone?.trim() || DEFAULT_CONFIG.timezone,
    defaultLanguage: settings.defaultLanguage?.trim() || DEFAULT_CONFIG.defaultLanguage,
  };
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(activeConfig));
  } catch {
    // Keep the in-memory Enterprise formatting config if storage is unavailable.
  }
}

export function getEnterpriseFormattingSettings(): EnterpriseFormattingConfig {
  return activeConfig;
}

export function resolveActiveLocale(): string {
  const userLang = (i18n.resolvedLanguage ?? i18n.language ?? '').toLowerCase();
  if (userLang.startsWith('hi')) return 'hi-IN';
  if (userLang.startsWith('en')) {
    return activeConfig.defaultLanguage.toLowerCase().startsWith('en')
      ? activeConfig.defaultLanguage
      : 'en-IN';
  }
  return activeConfig.defaultLanguage || 'en-IN';
}

export function formatCurrency(
  amount: number,
  options?: Intl.NumberFormatOptions,
): string {
  const locale = resolveActiveLocale();
  const currency = activeConfig.currency || DEFAULT_CONFIG.currency;
  try {
    return new Intl.NumberFormat(locale, {
      style: 'currency',
      currency,
      currencyDisplay: 'symbol',
      maximumFractionDigits: 2,
      ...options,
    }).format(amount);
  } catch {
    return new Intl.NumberFormat(DEFAULT_CONFIG.defaultLanguage, {
      style: 'currency',
      currency: DEFAULT_CONFIG.currency,
      currencyDisplay: 'symbol',
      maximumFractionDigits: 2,
      ...options,
    }).format(amount);
  }
}

export function formatNumber(
  value: number,
  options?: Intl.NumberFormatOptions,
): string {
  const locale = resolveActiveLocale();
  try {
    return new Intl.NumberFormat(locale, options).format(value);
  } catch {
    return new Intl.NumberFormat(DEFAULT_CONFIG.defaultLanguage, options).format(value);
  }
}

export function formatDate(
  value: string | Date,
  options?: Intl.DateTimeFormatOptions,
): string {
  const parsed = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(parsed.getTime())) return String(value);

  const locale = resolveActiveLocale();
  const timeZone = activeConfig.timezone || DEFAULT_CONFIG.timezone;
  const formatOptions: Intl.DateTimeFormatOptions = {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    timeZone,
    ...options,
  };

  try {
    return new Intl.DateTimeFormat(locale, formatOptions).format(parsed);
  } catch {
    return new Intl.DateTimeFormat(DEFAULT_CONFIG.defaultLanguage, {
      ...formatOptions,
      timeZone: DEFAULT_CONFIG.timezone,
    }).format(parsed);
  }
}

export function formatDateTime(
  value: string | Date,
  options?: Intl.DateTimeFormatOptions,
): string {
  const parsed = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(parsed.getTime())) return String(value);

  const locale = resolveActiveLocale();
  const timeZone = activeConfig.timezone || DEFAULT_CONFIG.timezone;
  const formatOptions: Intl.DateTimeFormatOptions = {
    dateStyle: 'medium',
    timeStyle: 'short',
    timeZone,
    ...options,
  };

  try {
    return new Intl.DateTimeFormat(locale, formatOptions).format(parsed);
  } catch {
    return new Intl.DateTimeFormat(DEFAULT_CONFIG.defaultLanguage, {
      ...formatOptions,
      timeZone: DEFAULT_CONFIG.timezone,
    }).format(parsed);
  }
}

export function formatMonth(yearMonth: string): string {
  const [year, month] = yearMonth.split('-').map(Number);
  if (!year || !month) return yearMonth;
  const locale = resolveActiveLocale();
  try {
    return new Intl.DateTimeFormat(locale, {
      month: 'short',
      year: 'numeric',
      timeZone: 'UTC',
    }).format(new Date(Date.UTC(year, month - 1, 1)));
  } catch {
    return new Intl.DateTimeFormat(DEFAULT_CONFIG.defaultLanguage, {
      month: 'short',
      year: 'numeric',
      timeZone: 'UTC',
    }).format(new Date(Date.UTC(year, month - 1, 1)));
  }
}
