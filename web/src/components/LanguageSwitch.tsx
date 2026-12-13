import { useI18n } from '../features/i18n/context';
import { locales } from '../locales';

export function LanguageSwitch() {
  const { locale, setLocale, t } = useI18n();
  return (
    <div
      role="group"
      aria-label={t.nav.language}
      className="inline-flex rounded-lg border border-line p-0.5 text-xs font-semibold"
    >
      {locales.map((code) => {
        const selected = code === locale;
        return (
          <button
            key={code}
            type="button"
            lang={code}
            aria-pressed={selected}
            aria-label={`${code.toUpperCase()} · ${t.nav.languages[code]}`}
            onClick={() => setLocale(code)}
            className={`min-h-8 min-w-9 rounded-md px-2 uppercase transition-colors ${
              selected ? 'bg-raised text-fg' : 'text-muted hover:text-fg'
            }`}
          >
            {code}
          </button>
        );
      })}
    </div>
  );
}
