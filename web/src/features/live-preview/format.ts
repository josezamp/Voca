import type { Locale } from '../../locales';

export function formatTime(seconds: number): string {
  const whole = Math.max(0, Math.floor(seconds));
  return `${Math.floor(whole / 60)}:${String(whole % 60).padStart(2, '0')}`;
}

const numberLocale: Record<Locale, string> = { es: 'es-AR', en: 'en-US' };

/** Mismo formato que la etiqueta de desfase de Voca Desktop: «+0,5 s». */
export function formatDelay(seconds: number, locale: Locale): string {
  const value = new Intl.NumberFormat(numberLocale[locale], {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
    signDisplay: 'exceptZero',
  }).format(seconds);
  return `${value} s`;
}
