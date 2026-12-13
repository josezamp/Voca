import { useEffect, useLayoutEffect } from 'react';
import { Outlet, useLocation } from 'react-router';
import { pageMetadata } from '../config/metadata';
import { useI18n } from '../features/i18n/context';
import { Footer } from './Footer';
import { Header } from './Header';

export function SiteLayout() {
  const { t, locale } = useI18n();
  const { pathname } = useLocation();

  useEffect(() => {
    const { title, description, url, noindex } = pageMetadata(pathname, t);
    document.title = title;
    document.querySelector('link[rel="canonical"]')?.setAttribute('href', url);
    const setMeta = (selector: string, value: string) =>
      document.querySelector(selector)?.setAttribute('content', value);
    setMeta('meta[name="description"]', description);
    setMeta('meta[name="robots"]', noindex ? 'noindex,follow' : 'index,follow');
    setMeta('meta[property="og:title"]', title);
    setMeta('meta[property="og:description"]', description);
    setMeta('meta[property="og:url"]', url);
    setMeta('meta[property="og:locale"]', locale === 'es' ? 'es_AR' : 'en_US');
    setMeta('meta[property="og:locale:alternate"]', locale === 'es' ? 'en_US' : 'es_AR');
  }, [pathname, locale, t]);

  useLayoutEffect(() => {
    const target = document.getElementById(window.location.hash.slice(1));
    if (target) target.scrollIntoView({ behavior: 'instant' });
    else window.scrollTo({ top: 0, behavior: 'instant' });
    if (target || document.activeElement !== document.body) {
      (target ?? document.getElementById('contenido'))?.focus({ preventScroll: true });
    }
  }, [pathname]);
  return (
    <>
      <a
        href="#contenido"
        className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:rounded-lg focus:bg-lilac focus:px-4 focus:py-2 focus:font-semibold focus:text-lilac-ink"
      >
        {t.common.skipToContent}
      </a>
      <Header />
      <main id="contenido" tabIndex={-1} className="focus:outline-none">
        <Outlet />
      </main>
      <Footer />
    </>
  );
}
