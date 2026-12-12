import { Link } from 'react-router';
import { routes } from '../config/routes';
import { useI18n } from '../features/i18n/context';

export function NotFoundPage() {
  const { t } = useI18n();
  return (
    <section className="mx-auto max-w-2xl px-5 py-32 sm:px-8">
      <h1 className="font-display text-4xl font-bold tracking-tight">{t.notFound.title}</h1>
      <p className="mt-4 text-lg text-muted">{t.notFound.body}</p>
      <Link
        to={routes.home}
        className="mt-8 inline-flex min-h-11 items-center rounded-xl bg-lilac px-5 font-semibold text-lilac-ink hover:bg-[#ddcdfc]"
      >
        {t.notFound.back}
      </Link>
    </section>
  );
}
