import i18n from '../../i18n';

const DISPLAY_TIME_ZONE = 'Asia/Kolkata';

export function getDisplayLocale(): string {
  return i18n.resolvedLanguage?.startsWith('hi') ? 'hi-IN' : 'en-IN';
}

export function formatNumber(
  value: number,
  options: Intl.NumberFormatOptions = {},
): string {
  return new Intl.NumberFormat(getDisplayLocale(), options).format(value);
}

export function formatQuantity(
  value: number,
  unit: string,
  options: Intl.NumberFormatOptions = {},
): string {
  return `${formatNumber(value, options)} ${unit}`;
}

export function formatCurrency(value: number, currency = 'INR'): string {
  return formatNumber(value, {
    style: 'currency',
    currency,
    currencyDisplay: 'symbol',
    maximumFractionDigits: 2,
  });
}

export function formatDate(value: string | Date, options: Intl.DateTimeFormatOptions = {}): string {
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) return String(value);

  return new Intl.DateTimeFormat(getDisplayLocale(), {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    timeZone: DISPLAY_TIME_ZONE,
    ...options,
  }).format(date);
}

export function formatDateTime(value: string | Date): string {
  return formatDate(value, {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  });
}

export function formatMonth(value: string): string {
  const [year, month] = value.split('-').map(Number);
  if (!year || !month || month < 1 || month > 12) return value;

  return new Intl.DateTimeFormat(getDisplayLocale(), {
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(new Date(Date.UTC(year, month - 1, 1)));
}

export function formatRelativeTime(value: string, now = Date.now()): string {
  const timestamp = new Date(value).getTime();
  if (!Number.isFinite(timestamp)) return value;

  const differenceMinutes = Math.round((timestamp - now) / 60_000);
  const absoluteMinutes = Math.abs(differenceMinutes);
  const relative = new Intl.RelativeTimeFormat(getDisplayLocale(), { numeric: 'auto', style: 'short' });
  if (absoluteMinutes < 60) return relative.format(differenceMinutes, 'minute');
  const differenceHours = Math.round(differenceMinutes / 60);
  if (Math.abs(differenceHours) < 24) return relative.format(differenceHours, 'hour');
  const differenceDays = Math.round(differenceHours / 24);
  return relative.format(differenceDays, 'day');
}
