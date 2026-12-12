import { useId } from 'react';
import { themes, type ThemeId } from '../../themes';
import { useI18n } from '../i18n/context';

interface ThemeSwatchesProps {
  value: ThemeId;
  onChange: (id: ThemeId) => void;
}

/** Selector compacto de temas. Usa radios nativos: flechas y Tab funcionan sin código extra. */
export function ThemeSwatches({ value, onChange }: ThemeSwatchesProps) {
  const { t } = useI18n();
  const name = useId();
  const current = themes.find((theme) => theme.id === value) ?? themes[0];

  return (
    <fieldset className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-2">
      <legend className="sr-only">{t.preview.theme}</legend>
      <div className="flex items-center gap-1.5">
        {themes.map((theme) => {
          const tag = theme.kind === 'app' ? t.themes.appTag : t.themes.conceptTag;
          return (
            <label
              key={theme.id}
              title={t.themes[theme.id].name}
              className="relative grid size-8 cursor-pointer place-items-center rounded-full has-checked:ring-2 has-checked:ring-lilac has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-focus"
            >
              <input
                type="radio"
                name={name}
                className="sr-only"
                checked={theme.id === value}
                onChange={() => onChange(theme.id)}
                aria-label={`${t.themes[theme.id].name} (${tag})`}
              />
              <span
                aria-hidden="true"
                className="size-6 rounded-full border border-white/15"
                style={{
                  background: `linear-gradient(135deg, ${theme.swatch[0]} 50%, ${theme.swatch[2]} 50%)`,
                }}
              />
            </label>
          );
        })}
      </div>
      <p className="text-xs text-muted" aria-hidden="true">
        <span className="font-semibold text-soft">{t.themes[current.id].name}</span>
        {' · '}
        {current.kind === 'app' ? t.themes.appTag : t.themes.conceptTag}
      </p>
    </fieldset>
  );
}
