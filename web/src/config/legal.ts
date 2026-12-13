import { routes } from './routes';
import { site } from './site';

export type LegalKind = 'privacy' | 'terms';

interface Release {
  approved: boolean;
  version: string;
  updated: string;
  published: string | null;
  effective: string | null;
  url: string;
}

// Solo datos verificados por el responsable. El contacto también recibe reclamos de autoría.
export const operator: { name: string | null; address: string | null; email: string | null } = {
  name: null,
  address: null,
  email: null,
};

export const releases: Record<LegalKind, Release> = {
  privacy: {
    approved: false,
    version: '1.0.0',
    updated: '2026-12-12',
    published: null,
    effective: null,
    url: site.origin + routes.privacy,
  },
  terms: {
    approved: false,
    version: '1.0.0',
    updated: '2026-12-12',
    published: null,
    effective: null,
    url: site.origin + routes.terms,
  },
};

export function isDraft(kind: LegalKind) {
  const release = releases[kind];
  return !(
    release.approved &&
    release.published &&
    release.effective &&
    operator.name &&
    operator.address &&
    operator.email
  );
}
