import { ArrowRight } from 'lucide-react';
import { Reveal } from '../../components/Reveal';
import { SectionHeading } from '../../components/SectionHeading';
import { sections } from '../../config/site';
import { useI18n } from '../i18n/context';

export function HowItWorks() {
  const { t } = useI18n();
  return (
    <section
      id={sections.how}
      aria-labelledby="how-title"
      className="border-y border-line bg-surface/40"
    >
      <div className="mx-auto max-w-6xl px-5 py-20 sm:px-8 sm:py-24">
        <Reveal>
          <SectionHeading id="how-title" title={t.how.title} />
        </Reveal>
        <Reveal className="mt-12">
          <ol className="grid gap-10 md:grid-cols-3 md:gap-8">
            {t.how.steps.map((step, index) => (
              <li key={step.title} className="border-t border-line pt-6">
                <span
                  aria-hidden="true"
                  className="font-display text-5xl leading-none font-bold text-accent"
                >
                  {index + 1}
                </span>
                <h3 className="mt-5 text-xl font-semibold tracking-tight">{step.title}</h3>
                <p className="mt-2 leading-relaxed text-pretty text-muted">{step.body}</p>
              </li>
            ))}
          </ol>
        </Reveal>
        <p className="mt-10">
          <a
            href={`#${sections.download}`}
            className="inline-flex items-center gap-1.5 text-sm font-semibold text-accent hover:text-lilac"
          >
            {t.how.more}
            <ArrowRight size={15} aria-hidden="true" />
          </a>
        </p>
      </div>
    </section>
  );
}
