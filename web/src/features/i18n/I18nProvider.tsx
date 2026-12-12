import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { site } from '../../config/site';
import { defaultLocale, dictionaries, isLocale, type Locale } from '../../locales';
import { I18nContext, type I18nValue } from './context';

function readStoredLocale(): Locale {
  try {
    const stored = window.localStorage.getItem(site.localeStorageKey);
    return isLocale(stored) ? stored : defaultLocale;
  } catch {
    return defaultLocale;
  }
}

export function I18nProvider({ children }: { children: ReactNode }) {
  const [locale, setLocale] = useState<Locale>(readStoredLocale);
  const t = dictionaries[locale];

  useEffect(() => {
    document.documentElement.lang = locale;
    document.title = t.meta.title;
    document.querySelector('meta[name="description"]')?.setAttribute('content', t.meta.description);
    try {
      window.localStorage.setItem(site.localeStorageKey, locale);
    } catch {
      // Sin almacenamiento disponible, la preferencia dura lo que dura la visita.
    }
  }, [locale, t]);

  const value = useMemo<I18nValue>(() => ({ locale, t, setLocale }), [locale, t]);
  return <I18nContext value={value}>{children}</I18nContext>;
}
