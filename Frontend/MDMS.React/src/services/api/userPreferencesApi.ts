import { getJson, patchJson } from '../http';
import type { LanguageCode } from '../../i18n';
import type { ThemeMode } from '../../shared/types';

export interface UserPreferences {
  readonly language: LanguageCode | null;
  readonly theme: ThemeMode | null;
}

export type UserPreferencesPatch = Partial<{
  language: LanguageCode;
  theme: ThemeMode;
}>;

const preferencesPath = '/api/settings/me/preferences';

export function getUserPreferences(signal?: AbortSignal): Promise<UserPreferences> {
  return getJson(preferencesPath, { signal });
}

export function updateUserPreferences(patch: UserPreferencesPatch, signal?: AbortSignal): Promise<UserPreferences> {
  return patchJson(preferencesPath, patch, { signal });
}
