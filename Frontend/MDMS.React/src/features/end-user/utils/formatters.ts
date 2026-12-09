import {
  formatCurrency,
  formatDate as formatLocaleDate,
  formatDateTime as formatLocaleDateTime,
  formatMonth as formatLocaleMonth,
} from '../../../shared/utils/localeFormatters';

/**
 * Formats an amount using the active Enterprise currency and locale.
 */
export function formatInr(amount: number): string {
  return formatCurrency(amount);
}

/**
 * Formats a `YYYY-MM` billing month like `Nov 2026`.
 */
export function formatMonth(yearMonth: string): string {
  return formatLocaleMonth(yearMonth);
}

/**
 * Formats an ISO date or timestamp using Enterprise timezone and locale.
 */
export function formatDate(isoValue: string): string {
  return formatLocaleDate(isoValue);
}

/**
 * Formats an ISO timestamp using Enterprise timezone and locale.
 */
export function formatDateTime(isoValue: string): string {
  return formatLocaleDateTime(isoValue);
}
