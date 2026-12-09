import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';

export function LastSynced({ at, stale = false }: { at: number | null; stale?: boolean }) {
  const { t, i18n } = useTranslation();
  const [now, setNow] = useState(Date.now);
  useEffect(() => {
    if (at === null) return;
    const timer = window.setInterval(() => setNow(Date.now()), 1_000);
    return () => window.clearInterval(timer);
  }, [at]);

  if (at === null) return null;
  const seconds = Math.max(0, Math.floor((now - at) / 1000));
  const [amount, unit] = seconds < 60
    ? [seconds, 'second'] as const
    : seconds < 3600 ? [Math.floor(seconds / 60), 'minute'] as const : [Math.floor(seconds / 3600), 'hour'] as const;
  const relative = new Intl.RelativeTimeFormat(i18n.language, { style: 'narrow' }).format(-amount, unit);

  return (
    <p className="text-sm text-[var(--text-secondary)]">
      {t('messages.lastSynced')} <time dateTime={new Date(at).toISOString()}>{relative}</time>
      {stale && <span> · {t('messages.staleData')}</span>}
    </p>
  );
}
