import { Outlet } from 'react-router';
import { useI18n } from '../features/i18n/context';
import { Footer } from './Footer';
import { Header } from './Header';

export function SiteLayout() {
  const { t } = useI18n();
  return (
    <>
      <a
        href="#contenido"
        className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:rounded-lg focus:bg-lilac focus:px-4 focus:py-2 focus:font-semibold focus:text-lilac-ink"
      >
        {t.common.skipToContent}
      </a>
      <Header />
      <main id="contenido">
        <Outlet />
      </main>
      <Footer />
    </>
  );
}
