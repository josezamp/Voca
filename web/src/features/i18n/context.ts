import { createContext, useContext } from 'react';
import type { Dictionary, Locale } from '../../locales';

export interface I18nValue {
  locale: Locale;
  t: Dictionary;
  setLocale: (locale: Locale) => void;
}

export const I18nContext = createContext<I18nValue | null>(null);

export function useI18n(): I18nValue {
  const value = useContext(I18nContext);
  if (!value) throw new Error('useI18n debe usarse dentro de <I18nProvider>.');
  return value;
}
