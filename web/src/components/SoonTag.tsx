import { useI18n } from '../features/i18n/context';

/** Marca una funcionalidad que todavía no existe en Voca. */
export function SoonTag({ className = '' }: { className?: string }) {
  const { t } = useI18n();
  return (
    <span
      className={`inline-flex items-center rounded-md border border-accent/40 px-2 py-0.5 text-xs font-semibold tracking-wide text-accent ${className}`}
    >
      {t.common.comingSoon}
    </span>
  );
}
