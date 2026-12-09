export function getRadiusToken(token: 'sm' | 'md' | 'lg' | 'pill'): number {
  const fallback = token === 'sm' ? 8 : token === 'md' ? 12 : token === 'lg' ? 16 : 999;
  if (typeof document === 'undefined') return fallback;
  const value = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue(`--radius-${token}`));
  return Number.isFinite(value) ? value : fallback;
}
