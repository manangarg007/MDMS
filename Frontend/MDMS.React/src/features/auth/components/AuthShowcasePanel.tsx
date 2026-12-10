import { useEffect, useState } from 'react';

const QUOTES = [
  'Zone-level meter visibility lets our field teams spot outages and reading anomalies before billing cycles close.',
  'Automated bill generation and tariff tracking keep every customer statement transparent, auditable, and on schedule.',
  'Role-scoped access ensures zone engineers act fast on local meters while enterprise leadership oversees the entire network.',
];

export function AuthShowcasePanel() {
  const [active, setActive] = useState(0);

  useEffect(() => {
    const timer = window.setInterval(() => setActive((value) => (value + 1) % QUOTES.length), 5000);
    return () => window.clearInterval(timer);
  }, []);

  return (
    <aside className="relative hidden min-h-0 flex-col justify-between gap-4 overflow-hidden rounded-[var(--radius-md)] bg-[linear-gradient(155deg,var(--accent),var(--accent-hover))] p-6 text-[var(--text-inverse)] xl:flex 2xl:p-8" aria-label="MDMS operational highlights">
      <svg className="pointer-events-none absolute right-[-12px] top-[44%] h-[180px] w-[240px] opacity-15" viewBox="0 0 240 180" fill="none" aria-hidden="true">
        <path d="M120 170L45 35M120 170L85 20M120 170L120 10M120 170L155 20M120 170L195 35M120 170L15 75M120 170L225 75" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" />
      </svg>
      <div className="relative z-10">
        <h2 className="max-w-[14ch] text-[clamp(1.4rem,2.2vw,1.9rem)] font-bold leading-tight tracking-tight">Built for Reliable Meter Operations.</h2>
        <span className="mt-2 block text-4xl font-extrabold leading-none opacity-90" aria-hidden="true">“</span>
        <div className="min-h-[84px]" aria-live="polite">
          <blockquote className="max-w-md text-[0.94rem] leading-relaxed opacity-95">“{QUOTES[active]}”</blockquote>
        </div>
        <div className="mt-3 flex gap-2">
          <button type="button" onClick={() => setActive((active - 1 + QUOTES.length) % QUOTES.length)} className="inline-flex h-9 w-9 items-center justify-center !rounded-[var(--radius-sm)] bg-[var(--bg-surface)] text-base text-[var(--text-primary)]" aria-label="Previous quote">←</button>
          <button type="button" onClick={() => setActive((active + 1) % QUOTES.length)} className="inline-flex h-9 w-9 items-center justify-center !rounded-[var(--radius-sm)] bg-[var(--text-primary)] text-base text-[var(--bg-surface)]" aria-label="Next quote">→</button>
        </div>
      </div>
      <div className="relative z-10 rounded-[var(--radius-md)] border border-[var(--text-inverse)] bg-[var(--bg-surface)] p-4 text-[var(--text-primary)] shadow-[var(--shadow-md)]">
        <div className="absolute right-6 top-[-20px] flex h-10 w-10 items-center justify-center !rounded-full border-4 border-[var(--text-inverse)] bg-[var(--accent)] text-lg" aria-hidden="true">✦</div>
        <h3 className="mb-1.5 pr-12 text-base font-bold">Monitor meters, zones &amp; billing in one place</h3>
        <p className="mb-2.5 text-sm text-[var(--text-secondary)]">Real-time meter telemetry, bulk command tracking, and role-based access across every distribution zone.</p>
        <div className="flex flex-wrap gap-2">
          {['Live Telemetry', 'Zone Scoped', 'Audit Ready'].map((pill) => <span key={pill} className="rounded-[var(--radius-pill)] bg-[var(--accent-soft)] px-2.5 py-1 text-xs font-bold text-[var(--accent-text)]">{pill}</span>)}
        </div>
      </div>
    </aside>
  );
}
