import i18n from '../../i18n';

export interface PasswordRuleResult {
  label: string;
  passed: boolean;
}

/**
 * Checks that a string is not empty or whitespace-only.
 */
export function required(value: string, fieldName = 'validation.field'): string | undefined {
  if (value.trim().length === 0) {
    return i18n.t('validation.required', { field: i18n.t(fieldName, { defaultValue: fieldName }) });
  }
  return undefined;
}

/**
 * Validates basic email format. Returns undefined for empty strings so it can
 * be composed with `required(value) ?? isEmail(value)`.
 */
export function isEmail(value: string): string | undefined {
  const trimmed = value.trim();
  if (trimmed.length === 0) {
    return undefined;
  }
  const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
  return emailRegex.test(trimmed) ? undefined : i18n.t('validation.invalidEmail');
}

/** Alias with a descriptive name for form schemas. */
export function emailFormat(value: string): string | undefined {
  return isEmail(value);
}

/** Checks that a numeric value falls within the inclusive range. */
export function numberRange(
  value: number | string,
  min: number,
  max: number,
  fieldName = 'validation.number',
): string | undefined {
  const numericValue = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(numericValue)) return i18n.t('validation.numberRequired', { field: i18n.t(fieldName, { defaultValue: fieldName }) });
  if (numericValue < min || numericValue > max) {
    return i18n.t('validation.numberRange', { field: i18n.t(fieldName, { defaultValue: fieldName }), min, max });
  }
  return undefined;
}

/**
 * Checks that a string has at least `min` characters (after trimming).
 */
export function minLength(
  value: string,
  min: number,
  fieldName = 'validation.field',
): string | undefined {
  if (value.trim().length < min) {
    return i18n.t('validation.minLength', { field: i18n.t(fieldName, { defaultValue: fieldName }), min });
  }
  return undefined;
}

/**
 * Validates a 10-digit Indian mobile number (optionally prefixed with +91).
 */
export function isPhone(value: string): string | undefined {
  const normalized = value.replace(/[\s-]/g, '');
  if (normalized.length === 0) {
    return undefined;
  }
  const indianMobileRegex = /^(?:\+91)?[6-9]\d{9}$/;
  return indianMobileRegex.test(normalized)
    ? undefined
    : i18n.t('validation.invalidPhone');
}

/**
 * Evaluates password strength rules so the UI can render a live checklist.
 */
export function passwordRules(value: string): PasswordRuleResult[] {
  return [
    { label: i18n.t('validation.password.minLength'), passed: value.length >= 8 },
    { label: i18n.t('validation.password.uppercase'), passed: /[A-Z]/.test(value) },
    { label: i18n.t('validation.password.lowercase'), passed: /[a-z]/.test(value) },
    { label: i18n.t('validation.password.digit'), passed: /\d/.test(value) },
    { label: i18n.t('validation.password.specialCharacter'), passed: /[^A-Za-z0-9]/.test(value) },
  ];
}

/**
 * Checks that two strings match (for password confirmation, etc.).
 */
export function matches(
  a: string,
  b: string,
  message = i18n.t('validation.valuesDoNotMatch'),
): string | undefined {
  return a === b ? undefined : message;
}
