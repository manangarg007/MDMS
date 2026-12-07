import { useTranslation } from 'react-i18next';
import { languages, type LanguageCode } from '../../i18n';
import { useUserPreferences } from '../preferences/userPreferencesContext';

export function LanguageToggle() {
  const { language, setLanguage, isSaving } = useUserPreferences();
  const { t } = useTranslation();

  return (
    <select
        id="account-language"
        aria-label={t('common.language')}
        value={language}
        disabled={isSaving}
        onChange={(event) => setLanguage(event.target.value as LanguageCode)}
        className="absolute top-4 right-16 h-9 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-2 text-sm text-[var(--text-primary)] shadow-[var(--shadow-sm)]"
      >
        {languages.map((item) => (
          <option key={item.code} value={item.code}>{item.label}</option>
        ))}
      </select>
  );
}
