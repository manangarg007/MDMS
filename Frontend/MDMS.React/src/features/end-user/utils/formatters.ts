import {
  formatCurrency,
  formatDate,
  formatDateTime,
  formatMonth,
} from '../../../shared/utils/localeFormatting';

/** Formats an amount using the current language and Indian Rupee currency. */
export function formatInr(amount: number): string {
  return formatCurrency(amount, 'INR');
}

/** Formats a `YYYY-MM` billing month in the current language. */
export { formatMonth };

/** Formats an ISO date in the current language and configured display time zone. */
export { formatDate, formatDateTime };
