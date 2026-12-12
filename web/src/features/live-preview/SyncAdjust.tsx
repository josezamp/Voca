import { useI18n } from '../i18n/context';
import { DELAY_LIMIT, DELAY_STEP } from './engine';
import { formatDelay } from './format';

interface SyncAdjustProps {
  delay: number;
  onChange: (delay: number) => void;
  /** 'window': con los colores del tema, dentro de la ventana. 'bar': con los de la landing. */
  tone?: 'window' | 'bar';
}

/** Control −0,5 s | desfase | +0,5 s, como el del pie de la ventana de Voca. */
export function SyncAdjust({ delay, onChange, tone = 'bar' }: SyncAdjustProps) {
  const { t, locale } = useI18n();
  const inWindow = tone === 'window';
  const button =
    'min-h-8 px-2.5 text-xs font-semibold tabular-nums transition-opacity hover:opacity-75 disabled:opacity-35';
  const step = formatDelay(DELAY_STEP, locale).replace('+', '');

  return (
    <div
      role="group"
      aria-label={t.preview.delay}
      className={`inline-flex items-center rounded-lg ${inWindow ? '' : 'bg-raised text-fg'}`}
      style={inWindow ? { background: 'var(--pv-control)', color: 'var(--pv-text)' } : undefined}
    >
      <button
        type="button"
        className={button}
        aria-label={t.preview.earlier}
        title={t.preview.earlier}
        disabled={delay <= -DELAY_LIMIT}
        onClick={() => onChange(delay - DELAY_STEP)}
      >
        −{step}
      </button>
      <output
        aria-live="polite"
        className={`min-w-14 border-x px-1.5 text-center text-xs tabular-nums ${
          inWindow ? '' : 'border-line text-lilac'
        }`}
        style={
          inWindow ? { borderColor: 'var(--pv-divider)', color: 'var(--pv-accent)' } : undefined
        }
      >
        {formatDelay(delay, locale)}
      </output>
      <button
        type="button"
        className={button}
        aria-label={t.preview.later}
        title={t.preview.later}
        disabled={delay >= DELAY_LIMIT}
        onClick={() => onChange(delay + DELAY_STEP)}
      >
        +{step}
      </button>
    </div>
  );
}
