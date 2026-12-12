import { ArrowDown } from 'lucide-react';
import { ButtonLink } from '../../components/Button';
import { distribution } from '../../config/distribution';
import { sections } from '../../config/site';
import { useI18n } from '../i18n/context';
import { LivePreview } from '../live-preview';

export function Hero() {
  const { t } = useI18n();
  return (
    <section aria-labelledby="hero-title">
      <div className="mx-auto grid max-w-6xl grid-cols-[minmax(0,1fr)] gap-12 px-5 pt-12 pb-20 sm:px-8 sm:pt-16 lg:grid-cols-[minmax(0,5fr)_minmax(0,6fr)] lg:items-center lg:gap-14 lg:pt-20 lg:pb-28">
        <div>
          <p className="text-sm font-semibold tracking-[0.16em] text-accent uppercase">
            {t.hero.eyebrow}
          </p>
          <h1
            id="hero-title"
            className="mt-5 font-display text-[clamp(2.75rem,7vw,4.4rem)] leading-[1.02] font-bold tracking-tight text-balance"
          >
            {t.hero.title}
          </h1>
          <p className="mt-6 max-w-[34rem] text-lg leading-relaxed text-pretty text-soft">
            {t.hero.description}
          </p>
          <div className="mt-9 flex flex-wrap gap-3">
            <ButtonLink href={`#${sections.download}`}>{t.hero.primaryCta}</ButtonLink>
            <ButtonLink href={`#${sections.how}`} variant="secondary">
              {t.hero.secondaryCta}
              <ArrowDown size={16} aria-hidden="true" />
            </ButtonLink>
          </div>
          <p className="mt-8 text-sm text-muted">
            {t.hero.facts} · v{distribution.version}
          </p>
        </div>

        <div>
          <LivePreview showThemePicker />
          <p className="mt-3 px-1 text-sm text-muted">{t.hero.previewHint}</p>
        </div>
      </div>
    </section>
  );
}
