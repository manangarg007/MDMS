import { createContext, useContext } from 'react';
import type { LanguageCode } from '../../i18n';

export const UserPreferencesContext = createContext<{
  language: LanguageCode;
  setLanguage: (language: LanguageCode) => void;
  isSaving: boolean;
} | null>(null);

export function useUserPreferences() {
  const context = useContext(UserPreferencesContext);
  if (!context) throw new Error('User preferences are unavailable.');
  return context;
}
