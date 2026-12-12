import { ArrowRight, Check } from 'lucide-react';
import type { ReactNode } from 'react';
import { LogoMark } from '../../components/Logo';
import { Reveal } from '../../components/Reveal';
import { SectionHeading } from '../../components/SectionHeading';
import { SoonTag } from '../../components/SoonTag';
import { sections } from '../../config/site';
import { themes } from '../../themes';
import { useI18n } from '../i18n/context';
import { formatDelay } from '../live-preview/format';

function Card({
  title,
  body,
  className = '',
  bare = false,
  tag,
  children,
}: {
  title: string;
  body: string;
  className?: string;
  /** Sin superficie: la tarjeta se apoya directo sobre el fondo. */
  bare?: boolean;
  tag?: ReactNode;
  children?: ReactNode;
}) {
  return (
    <li
      className={`flex flex-col rounded-2xl p-6 sm:p-7 ${
        bare ? 'border border-dashed border-line' : 'bg-surface'
      } ${className}`}
    >
      {children && (
        <div aria-hidden="true" className="mb-6 flex flex-1 flex-col justify-center">
          {children}
        </div>
      )}
      <div className={children ? '' : 'my-auto'}>
        <div className="flex flex-wrap items-center gap-2.5">
          <h3 className="text-lg font-semibold tracking-tight">{title}</h3>
          {tag}
        </div>
        <p className="mt-2 leading-relaxed text-pretty text-muted">{body}</p>
      </div>
    </li>
  );
}

export function Features() {
  const { t, locale } = useI18n();
  const f = t.features;
  const step = formatDelay(0.5, locale);

  return (
    <section
      id={sections.features}
      aria-labelledby="features-title"
      className="mx-auto max-w-6xl px-5 py-20 sm:px-8 sm:py-28"
    >
      <Reveal>
        <SectionHeading id="features-title" title={f.title}>
          {f.intro}
        </SectionHeading>
      </Reveal>

      <Reveal className="mt-12">
        <ul className="grid gap-4 md:grid-cols-2 lg:grid-cols-6">
          <Card
            title={f.synced.title}
            body={f.synced.body}
            className="md:col-span-2 lg:col-span-4 lg:row-span-2"
          >
            <div className="font-display leading-tight font-semibold">
              {f.synced.sample.map((line, index) => (
                <p
                  key={line}
                  className={
                    index === 1
                      ? 'py-2 text-[clamp(1.75rem,4.5vw,3rem)] text-fg'
                      : `py-1 text-[clamp(1.1rem,2.6vw,1.6rem)] ${
                          index === 2 ? 'text-soft/80' : 'text-muted/45'
                        }`
                  }
                >
                  {line}
                </p>
              ))}
            </div>
          </Card>

          <Card title={f.floating.title} body={f.floating.body} className="lg:col-span-2">
            <div className="relative h-28 rounded-xl bg-ink p-4">
              <div className="space-y-2.5 opacity-15">
                <div className="h-2 w-3/5 rounded-full bg-white" />
                <div className="h-2 w-11/12 rounded-full bg-white" />
                <div className="h-2 w-4/5 rounded-full bg-white" />
                <div className="h-2 w-2/3 rounded-full bg-white" />
              </div>
              <div className="absolute right-3 bottom-3 w-3/5 rounded-lg border border-[#514C63] bg-[#1D1B29] p-2.5 shadow-lg shadow-black/40">
                <LogoMark size={14} />
                <div className="mt-2 h-2 w-4/5 rounded-full bg-[#FAF8FF]" />
                <div className="mt-1.5 h-1.5 w-3/5 rounded-full bg-[#BEB7CA]/60" />
              </div>
            </div>
          </Card>

          <Card title={f.minimal.title} body={f.minimal.body} className="lg:col-span-2" bare>
            <div className="font-display font-semibold">
              <p className="text-xl leading-snug text-fg">{f.minimal.sample[0]}</p>
              <p className="mt-1 text-sm text-soft/80">{f.minimal.sample[1]}</p>
            </div>
          </Card>

          <Card title={f.search.title} body={f.search.body} className="lg:col-span-3">
            <ul className="space-y-1.5 text-sm">
              {f.search.versions.map((version) => (
                <li
                  key={version.album}
                  className={`flex items-center gap-3 rounded-lg px-3 py-2 ${
                    version.match ? 'bg-raised' : ''
                  }`}
                >
                  <span className={`truncate ${version.match ? 'text-fg' : 'text-muted'}`}>
                    {version.album}
                  </span>
                  {version.match && (
                    <span className="flex shrink-0 items-center gap-1 text-xs font-semibold text-lilac">
                      <Check size={13} strokeWidth={3} />
                      {f.search.matchLabel}
                    </span>
                  )}
                  <span className="ml-auto shrink-0 text-muted tabular-nums">{version.length}</span>
                </li>
              ))}
            </ul>
          </Card>

          <Card title={f.sync.title} body={f.sync.body} className="lg:col-span-3">
            <div className="inline-flex items-center self-start rounded-lg bg-[#2D2939] text-sm font-semibold text-[#EEEAF6] tabular-nums">
              <span className="px-3.5 py-2">−{step.slice(1)}</span>
              <span className="border-x border-[#484253] px-3.5 py-2 text-[#D7C6FA]">
                {formatDelay(1, locale)}
              </span>
              <span className="px-3.5 py-2">{step}</span>
            </div>
          </Card>

          <Card title={f.lrc.title} body={f.lrc.body} className="lg:col-span-2">
            <pre className="rounded-xl bg-ink p-4 font-mono text-xs leading-relaxed whitespace-pre-wrap text-muted">
              <span className="text-accent">[00:16.00]</span>
              {f.synced.sample[1]}
              {'\n'}
              <span className="text-accent">[00:19.40]</span>
              {f.synced.sample[2]}
            </pre>
          </Card>

          <Card title={f.player.title} body={f.player.body} className="lg:col-span-2" />

          <Card
            title={f.themes.title}
            body={f.themes.body}
            className="lg:col-span-2"
            bare
            tag={<SoonTag />}
          >
            <div className="flex gap-2">
              {themes.map((theme) => (
                <span
                  key={theme.id}
                  className="size-7 rounded-full border border-white/15"
                  style={{
                    background: `linear-gradient(135deg, ${theme.swatch[0]} 50%, ${theme.swatch[2]} 50%)`,
                  }}
                />
              ))}
            </div>
          </Card>
        </ul>
      </Reveal>

      <p className="mt-6">
        <a
          href={`#${sections.customization}`}
          className="inline-flex items-center gap-1.5 text-sm font-semibold text-accent hover:text-lilac"
        >
          {f.themes.link}
          <ArrowRight size={15} aria-hidden="true" />
        </a>
      </p>
    </section>
  );
}
