import type { Dictionary } from '../locales';
import { releases, isDraft } from './legal';
import { routes } from './routes';
import { site } from './site';

export function pageMetadata(pathname: string, t: Dictionary) {
  const path = pathname.toLowerCase().replace(/\/$/, '') || routes.home;
  if (path === routes.privacy || path === routes.terms) {
    const kind = path === routes.privacy ? 'privacy' : 'terms';
    const { title, description } = t.legal[kind];
    return {
      title: title + ' · Voca',
      description,
      url: releases[kind].url,
      noindex: isDraft(kind),
    };
  }
  return { ...t.meta, url: site.origin + routes.home, noindex: path !== routes.home };
}
