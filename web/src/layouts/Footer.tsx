import { Link } from 'react-router';
import { routes } from '../config/routes';
import { ExternalLink } from '../components/ExternalLink';
import { Logo } from '../components/Logo';
import { sections, site } from '../config/site';
import { useI18n } from '../features/i18n/context';

export function Footer() {
  const { t } = useI18n();
  const link = 'text-soft transition-colors hover:text-fg';

  return (
    <footer className="border-t border-line">
      <div className="mx-auto max-w-6xl px-5 py-14 sm:px-8">
        <div className="grid gap-10 sm:grid-cols-2 lg:grid-cols-[1.4fr_1fr_1fr_1fr]">
          <div>
            <Logo />
            <p className="mt-4 font-display text-xl font-semibold tracking-tight">{t.slogan}</p>
          </div>

          <nav aria-label={t.footer.navLabel} className="contents">
            <div>
              <h2 className="text-sm font-semibold text-fg">{t.footer.product}</h2>
              <ul className="mt-4 space-y-2.5 text-sm">
                <li>
                  <a className={link} href={`/#${sections.features}`}>
                    {t.nav.features}
                  </a>
                </li>
                <li>
                  <a className={link} href={`/#${sections.customization}`}>
                    {t.nav.customization}
                  </a>
                </li>
                <li>
                  <a className={link} href={`/#${sections.download}`}>
                    {t.download.title}
                  </a>
                </li>
              </ul>
            </div>
            <div>
              <h2 className="text-sm font-semibold text-fg">{t.footer.project}</h2>
              <ul className="mt-4 space-y-2.5 text-sm">
                <li>
                  <a className={link} href={`/#${sections.community}`}>
                    {t.nav.community}
                  </a>
                </li>
                <li>
                  <ExternalLink href={site.repositoryUrl} className="text-soft">
                    {t.footer.repository}
                  </ExternalLink>
                </li>
                <li>
                  <ExternalLink href={site.roadmapUrl} className="text-soft">
                    {t.footer.roadmap}
                  </ExternalLink>
                </li>
                <li className="text-muted">
                  {t.footer.docsSoon} · {t.common.comingSoon.toLowerCase()}
                </li>
              </ul>
            </div>
            <div>
              <h2 className="text-sm font-semibold text-fg">{t.legal.label}</h2>
              <ul className="mt-4 space-y-2.5 text-sm">
                <li>
                  <Link className={link} to={routes.privacy}>
                    {t.legal.privacy.title}
                  </Link>
                </li>
                <li>
                  <Link className={link} to={routes.terms}>
                    {t.legal.terms.title}
                  </Link>
                </li>
              </ul>
            </div>
          </nav>
        </div>

        <p className="mt-12 max-w-3xl border-t border-line pt-6 text-sm leading-relaxed text-muted">
          {t.footer.independence}
        </p>
      </div>
    </footer>
  );
}
