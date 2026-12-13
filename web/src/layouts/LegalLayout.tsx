import {
  ArrowLeft,
  ArrowRight,
  ChevronDown,
  ChevronRight,
  List,
  FileText,
  ShieldCheck,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { ExternalLink } from '../components/ExternalLink';
import { isDraft, operator, releases, type LegalKind } from '../config/legal';
import { routes } from '../config/routes';
import { useI18n } from '../features/i18n/context';

function Contact() {
  const {
    t: { legal },
  } = useI18n();
  if (!operator.name || !operator.address || !operator.email) return <p>{legal.unconfirmed}</p>;
  return (
    <address className="not-italic">
      <strong>{legal.operator}</strong> · {operator.name}, {operator.address}
      <br />
      {legal.contact} ·{' '}
      <a className="text-lilac underline" href={`mailto:${operator.email}`}>
        {operator.email}
      </a>
    </address>
  );
}

function Contents({ kind }: { kind: LegalKind }) {
  const {
    t: { legal },
  } = useI18n();
  const sections = legal[kind].sections;
  const [active, setActive] = useState('scope');

  useEffect(() => {
    const headings = Object.keys(sections).map((id) => document.getElementById(id)!);
    function update() {
      const atEnd =
        window.scrollY + window.innerHeight >= document.documentElement.scrollHeight - 2;
      const current = headings.filter((node) => node.getBoundingClientRect().top <= 115).pop();
      setActive(atEnd ? headings[headings.length - 1].id : (current?.id ?? headings[0].id));
    }
    update();
    window.addEventListener('scroll', update, { passive: true });
    window.addEventListener('resize', update);
    return () => {
      window.removeEventListener('scroll', update);
      window.removeEventListener('resize', update);
    };
  }, [sections]);

  const list = (
    <ol className="text-sm">
      {Object.entries(sections).map(([id, section], index) => (
        <li key={id}>
          <a
            href={`#${id}`}
            aria-current={active === id ? 'location' : undefined}
            className="flex items-baseline gap-3 border-l-2 border-line px-3 py-2.5 text-soft hover:text-fg aria-[current=location]:border-accent aria-[current=location]:bg-surface aria-[current=location]:text-lilac lg:py-2"
            onClick={(event) => {
              const details = event.currentTarget.closest('details');
              if (details) details.open = false;
            }}
          >
            <span aria-hidden="true" className="font-mono text-xs tabular-nums">
              {String(index + 1).padStart(2, '0')}
            </span>
            {section.title}
          </a>
        </li>
      ))}
    </ol>
  );

  return (
    <nav
      aria-label={legal.contents}
      className="self-start lg:sticky lg:top-24 lg:max-h-[calc(100dvh-7rem)] lg:overflow-auto lg:p-1 print:hidden"
    >
      <div className="hidden lg:block">
        <p className="mb-4 flex items-center gap-2 text-sm font-semibold">
          <List size={17} aria-hidden="true" />
          {legal.contents}
        </p>
        {list}
      </div>
      <details className="group rounded-xl border border-line bg-surface lg:hidden">
        <summary className="flex cursor-pointer list-none items-center gap-3 p-4 font-medium">
          <List size={18} aria-hidden="true" />
          {legal.contents}
          <ChevronDown className="ml-auto group-open:rotate-180" size={18} aria-hidden="true" />
        </summary>
        {list}
      </details>
    </nav>
  );
}

export function LegalLayout({ kind }: { kind: LegalKind }) {
  const { locale, t } = useI18n();
  const { legal } = t;
  const copy = legal[kind];
  const release = releases[kind];
  const other = kind === 'privacy' ? 'terms' : 'privacy';
  const Icon = kind === 'privacy' ? ShieldCheck : FileText;
  const date = (iso: string | null) =>
    iso ? (
      <time dateTime={iso}>
        {new Intl.DateTimeFormat(locale === 'es' ? 'es-AR' : 'en-US', {
          dateStyle: 'long',
          timeZone: 'UTC',
        }).format(new Date(iso))}
      </time>
    ) : (
      legal.pending
    );
  const linkStyle =
    'inline-flex items-center gap-2 text-sm font-medium text-lilac hover:underline underline-offset-4';
  return (
    <article className="legal mx-auto max-w-6xl px-5 pt-9 pb-20 sm:px-8 sm:pt-12">
      <div className="flex flex-wrap items-center justify-between gap-4 print:hidden">
        <nav aria-label={legal.breadcrumb} className="flex items-center gap-2 text-sm text-soft">
          <Link className="hover:text-fg" to={routes.home}>
            {legal.home}
          </Link>
          <ChevronRight size={14} aria-hidden="true" />
          <span className="hidden sm:inline">{legal.label}</span>
          <ChevronRight size={14} aria-hidden="true" className="hidden sm:block" />
          <span aria-current="page" className="text-fg">
            {copy.title}
          </span>
        </nav>
        <Link to={routes[other]} className={linkStyle}>
          {legal[other].title}
          <ArrowRight size={16} aria-hidden="true" />
        </Link>
      </div>
      <header className="mt-10 border-b border-line pb-9 sm:mt-14 sm:pb-12">
        <div className="mb-5 flex flex-wrap items-center gap-3 text-sm font-medium text-lilac">
          <Icon aria-hidden="true" size={21} />
          {legal.version} {release.version}
          {isDraft(kind) && (
            <span className="rounded-md bg-raised px-2.5 py-1 text-xs text-soft">
              {legal.draft}
            </span>
          )}
        </div>
        <h1 className="font-display text-[clamp(2.6rem,6vw,4.75rem)] leading-[1.02] font-bold tracking-[-0.045em] text-balance">
          {copy.title}
        </h1>
        <p className="mt-6 max-w-3xl text-lg leading-relaxed text-pretty text-soft sm:text-xl">
          {copy.intro}
        </p>
        <dl className="mt-7 flex flex-wrap gap-x-8 gap-y-2 text-sm text-muted">
          {[
            [legal.updated, release.updated],
            [legal.published, release.published],
            [legal.effective, release.effective],
          ].map(([label, value]) => (
            <div key={label} className="flex flex-wrap gap-x-2">
              <dt>{label}</dt>
              <dd className="text-soft">{date(value)}</dd>
            </div>
          ))}
        </dl>
      </header>
      <div className="mt-7 grid gap-10 lg:mt-12 lg:grid-cols-[17rem_minmax(0,1fr)] lg:gap-20">
        <Contents key={kind} kind={kind} />
        <div className="mx-auto w-full max-w-[44rem] [overflow-wrap:anywhere]">
          {Object.entries(copy.sections).map(([id, section], index) => (
            <section key={id} className="mb-12">
              <h2
                id={id}
                tabIndex={-1}
                className="mb-5 flex items-baseline gap-3 font-display text-2xl leading-tight font-bold tracking-tight sm:text-3xl"
              >
                <span className="font-mono text-base font-medium text-accent" aria-hidden="true">
                  {String(index + 1).padStart(2, '0')}
                </span>
                {section.title}
              </h2>
              <div className="space-y-4 text-[1.0625rem] leading-[1.78] text-pretty text-soft">
                {section.paragraphs.map((paragraph) => (
                  <p key={paragraph}>{paragraph}</p>
                ))}
                {id === 'rights' && (
                  <ExternalLink
                    href="https://www.argentina.gob.ar/aaip/datospersonales/derechos"
                    className="text-lilac"
                  >
                    {legal.authority}
                  </ExternalLink>
                )}
                {id === 'limited-use' && (
                  <ExternalLink
                    href="https://developer.chrome.com/docs/webstore/program-policies/limited-use"
                    className="text-lilac"
                  >
                    {legal.limitedUse}
                  </ExternalLink>
                )}
                {id === 'contact' && <Contact />}
              </div>
            </section>
          ))}
          <p className="hidden print:block">{release.url}</p>
          <nav
            aria-label={legal.label}
            className="flex flex-wrap justify-between gap-5 border-t border-line pt-8 print:hidden"
          >
            <Link to={routes.home} className={linkStyle}>
              <ArrowLeft size={16} aria-hidden="true" />
              {t.notFound.back}
            </Link>
            <Link to={routes[other]} className={linkStyle}>
              {legal[other].title}
              <ArrowRight size={16} aria-hidden="true" />
            </Link>
          </nav>
        </div>
      </div>
    </article>
  );
}
