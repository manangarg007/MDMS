import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import en from './locales/en.json';
import hi from './locales/hi.json';

export const languages = [
  { code: 'en', label: 'English' },
  { code: 'hi', label: 'हिन्दी' },
] as const;

const LANGUAGE_STORAGE_KEY = 'mdms_language';

function readLanguage(): 'en' | 'hi' {
  try {
    return globalThis.localStorage.getItem(LANGUAGE_STORAGE_KEY)?.toLowerCase() === 'hi' ? 'hi' : 'en';
  } catch {
    return 'en';
  }
}

i18n.on('languageChanged', (language) => {
  if (typeof document !== 'undefined') document.documentElement.lang = language;
  try {
    globalThis.localStorage.setItem(LANGUAGE_STORAGE_KEY, language);
  } catch {
    // The current language still applies when browser storage is unavailable.
  }
});

export const i18nReady = i18n.use(initReactI18next).init({
  resources: {
    en: { translation: en },
    hi: { translation: hi },
  },
  lng: readLanguage(),
  fallbackLng: 'en',
  supportedLngs: ['en', 'hi'],
  interpolation: { escapeValue: false },
});

export default i18n;
