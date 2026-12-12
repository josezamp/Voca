import { Award, FileMusic, Share2, Star, Timer, UserPlus } from 'lucide-react';
import { ExternalLink } from '../../components/ExternalLink';
import { Reveal } from '../../components/Reveal';
import { SectionHeading } from '../../components/SectionHeading';
import { SoonTag } from '../../components/SoonTag';
import { sections, site } from '../../config/site';
import { useI18n } from '../i18n/context';

// Mismo orden que community.items en los diccionarios.
const icons = [UserPlus, Share2, FileMusic, Timer, Star, Award];

export function Community() {
  const { t } = useI18n();
  const c = t.community;
  return (
    <section
      id={sections.community}
      aria-labelledby="community-title"
      className="border-y border-line bg-surface/40"
    >
      <div className="mx-auto max-w-6xl px-5 py-20 sm:px-8 sm:py-28">
        <Reveal>
          <SectionHeading id="community-title" title={c.title} aside={<SoonTag className="mb-5" />}>
            {c.body}
          </SectionHeading>
        </Reveal>

        <Reveal className="mt-12">
          <ul
            aria-label={c.listLabel}
            className="grid gap-x-10 gap-y-8 sm:grid-cols-2 lg:grid-cols-3"
          >
            {c.items.map((item, index) => {
              const Icon = icons[index];
              return (
                <li key={item.title} className="flex gap-4">
                  <Icon size={22} className="mt-0.5 shrink-0 text-accent" aria-hidden="true" />
                  <div>
                    <h3 className="font-semibold">{item.title}</h3>
                    <p className="mt-1 text-sm leading-relaxed text-muted">{item.body}</p>
                  </div>
                </li>
              );
            })}
          </ul>
        </Reveal>

        <p className="mt-12 max-w-2xl leading-relaxed text-soft">
          {c.status}{' '}
          <ExternalLink href={site.roadmapUrl} className="font-semibold text-accent">
            {c.roadmap}
          </ExternalLink>
        </p>
      </div>
    </section>
  );
}
