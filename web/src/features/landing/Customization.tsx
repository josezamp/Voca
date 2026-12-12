import { useId, useState } from 'react';
import { Reveal } from '../../components/Reveal';
import { SectionHeading } from '../../components/SectionHeading';
import { sections } from '../../config/site';
import { defaultThemeId, themes, type ThemeId } from '../../themes';
import { useI18n } from '../i18n/context';
import { LivePreview } from '../live-preview';

export function Customization() {
  const { t } = useI18n();
  const [themeId, setThemeId] = useState<ThemeId>(defaultThemeId);
  const name = useId();

  return (
    <section
      id={sections.customization}
      aria-labelledby="customization-title"
      className="mx-auto max-w-6xl px-5 py-20 sm:px-8 sm:py-28"
    >
      <div className="grid grid-cols-[minmax(0,1fr)] gap-12 lg:grid-cols-[minmax(0,5fr)_minmax(0,6fr)] lg:gap-14">
        <Reveal>
          <SectionHeading id="customization-title" title={t.customization.title}>
            {t.customization.body}
          </SectionHeading>

          <fieldset className="mt-9">
            <legend className="sr-only">{t.customization.pickerLabel}</legend>
            <div className="grid gap-2.5 sm:grid-cols-2">
              {themes.map((theme) => {
                const copy = t.themes[theme.id];
                return (
                  <label
                    key={theme.id}
                    className="flex cursor-pointer items-start gap-3 rounded-xl border border-line p-3.5 transition-colors hover:border-[#454558] has-checked:border-lilac has-checked:bg-surface has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-focus"
                  >
                    <input
                      type="radio"
                      name={name}
                      className="sr-only"
                      checked={theme.id === themeId}
                      onChange={() => setThemeId(theme.id)}
                    />
                    <span
                      aria-hidden="true"
                      className="mt-0.5 size-8 shrink-0 rounded-full border border-white/15"
                      style={{
                        background: `linear-gradient(135deg, ${theme.swatch[0]} 50%, ${theme.swatch[2]} 50%)`,
                      }}
                    />
                    <span className="min-w-0">
                      <span className="flex flex-wrap items-center gap-x-2">
                        <span className="font-semibold">{copy.name}</span>
                        <span
                          className={`text-xs font-medium ${
                            theme.kind === 'app' ? 'text-[#94DCBB]' : 'text-muted'
                          }`}
                        >
                          {theme.kind === 'app' ? t.themes.appTag : t.themes.conceptTag}
                        </span>
                      </span>
                      <span className="mt-0.5 block text-sm leading-snug text-muted">
                        {copy.description}
                      </span>
                    </span>
                  </label>
                );
              })}
            </div>
          </fieldset>

          <p className="mt-6 text-sm leading-relaxed text-muted">{t.customization.note}</p>
        </Reveal>

        <Reveal className="lg:sticky lg:top-24 lg:self-start">
          <LivePreview themeId={themeId} />
        </Reveal>
      </div>
    </section>
  );
}
