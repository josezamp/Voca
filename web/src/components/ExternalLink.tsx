import { ArrowUpRight } from 'lucide-react';
import type { ReactNode } from 'react';
import { useI18n } from '../features/i18n/context';

export function ExternalLink({
  href,
  children,
  className = '',
}: {
  href: string;
  children: ReactNode;
  className?: string;
}) {
  const { t } = useI18n();
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      className={`inline-flex items-center gap-1 underline decoration-line decoration-1 underline-offset-4 transition-colors hover:text-fg hover:decoration-accent ${className}`}
    >
      {children}
      <ArrowUpRight size={15} aria-hidden="true" />
      <span className="sr-only">({t.common.opensInNewTab})</span>
    </a>
  );
}
