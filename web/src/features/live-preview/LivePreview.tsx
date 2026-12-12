import { Eye, EyeOff, Pause, Play, RotateCcw, Search } from 'lucide-react';
import { useState, type CSSProperties } from 'react';
import { LogoMark } from '../../components/Logo';
import { defaultThemeId, getTheme, type ThemeId } from '../../themes';
import { useI18n } from '../i18n/context';
import { activeLineIndex, clampDelay, lineProgress, lyricPosition } from './engine';
import { formatTime } from './format';
import { LyricsStage } from './LyricsStage';
import { demoSongs } from './songs';
import { SyncAdjust } from './SyncAdjust';
import { ThemeSwatches } from './ThemeSwatches';
import { usePlayback } from './usePlayback';

export interface LivePreviewProps {
  /** Tema controlado desde afuera. Sin esta prop, la demostración maneja el suyo. */
  themeId?: ThemeId;
  onThemeChange?: (id: ThemeId) => void;
  /** Muestra el selector compacto de temas en la barra de la demostración. */
  showThemePicker?: boolean;
  autoPlay?: boolean;
  className?: string;
}

const iconButton =
  'grid size-9 shrink-0 place-items-center rounded-lg text-soft transition-colors hover:bg-raised hover:text-fg';

/**
 * Demostración autónoma de Voca: una réplica de la ventana de letras con un reproductor
 * simulado debajo. No usa audio ni servicios externos. Cada instancia tiene su propio
 * reloj, así que puede usarse varias veces en la misma página.
 */
export function LivePreview({
  themeId,
  onThemeChange,
  showThemePicker = false,
  autoPlay = true,
  className = '',
}: LivePreviewProps) {
  const { t, locale } = useI18n();
  const song = demoSongs[locale];
  const { ref, time, playing, toggle, seek, restart } = usePlayback({
    duration: song.duration,
    autoPlay,
  });
  const [delay, setDelay] = useState(0);
  const [minimal, setMinimal] = useState(false);
  const [ownTheme, setOwnTheme] = useState<ThemeId>(defaultThemeId);

  const theme = getTheme(themeId ?? ownTheme);
  const changeTheme = (id: ThemeId) => {
    setOwnTheme(id);
    onThemeChange?.(id);
  };

  const position = lyricPosition(time, delay);
  const activeIndex = activeLineIndex(song.lines, position);
  const progress =
    theme.highlight === 'wipe'
      ? lineProgress(song.lines, activeIndex, position, song.duration)
      : undefined;
  const changeDelay = (value: number) => setDelay(clampDelay(value));
  const MinimalIcon = minimal ? EyeOff : Eye;
  const minimalLabel = minimal ? t.preview.minimalOff : t.preview.minimalOn;

  return (
    <div
      ref={ref}
      role="group"
      aria-label={t.preview.label}
      className={`overflow-hidden rounded-3xl border border-line bg-surface ${className}`}
      style={theme.vars as CSSProperties}
    >
      {/* Escena: lo que estabas haciendo, con la ventana de Voca flotando encima. */}
      <div className="pv-stage relative px-4 py-7 sm:px-8 sm:py-10">
        <Backdrop />

        <div className="pv-window relative mx-auto max-w-[33rem]" data-minimal={minimal}>
          <div className="pv-panel absolute inset-0" aria-hidden="true" />
          <div className="relative px-4 py-3 sm:px-[1.1rem]">
            <div className="pv-chrome flex h-8 items-center justify-between gap-2">
              <span className="flex items-center gap-2 text-base font-semibold">
                <LogoMark size={24} />
                Voca
              </span>
              <span className="flex items-center gap-1.5">
                <button
                  type="button"
                  aria-label={minimalLabel}
                  title={minimalLabel}
                  aria-pressed={minimal}
                  onClick={() => setMinimal(true)}
                  className="grid h-8 w-8 place-items-center rounded-[7px] transition-opacity hover:opacity-80"
                  style={{ background: 'var(--pv-control)' }}
                >
                  <Eye size={16} aria-hidden="true" />
                </button>
                {/* Réplicas de los botones reales; en la demostración no hacen nada. */}
                <span
                  aria-hidden="true"
                  className="hidden h-8 items-center gap-1.5 rounded-[7px] px-2.5 text-xs font-semibold min-[26rem]:flex"
                  style={{ background: 'var(--pv-accent)', color: 'var(--pv-accent-ink)' }}
                >
                  <Search size={13} strokeWidth={2.4} />
                  {t.preview.findLyrics}
                </span>
                <span
                  aria-hidden="true"
                  className="hidden h-8 items-center rounded-[7px] px-2.5 text-xs font-semibold sm:flex"
                  style={{ background: 'var(--pv-control)' }}
                >
                  {t.preview.linkLrc}
                </span>
              </span>
            </div>

            <p className="pv-chrome mt-2 truncate text-xs" style={{ color: 'var(--pv-meta)' }}>
              {song.title} · {song.artist}
            </p>

            <div className="mt-1 h-40 sm:h-44">
              <LyricsStage
                lines={song.lines}
                activeIndex={activeIndex}
                progress={progress}
                label={t.preview.lyrics}
              />
            </div>

            <div
              className="pv-chrome mt-1 flex items-center justify-between gap-3 border-t pt-2"
              style={{ borderColor: 'var(--pv-divider)' }}
            >
              <span className="flex items-center gap-2 text-xs" style={{ color: 'var(--pv-meta)' }}>
                <span
                  aria-hidden="true"
                  className="size-1.5 rounded-full"
                  style={{ background: playing ? '#94DCBB' : '#A49AAB' }}
                />
                {playing ? t.preview.statusPlaying : t.preview.statusPaused}
              </span>
              <SyncAdjust delay={delay} onChange={changeDelay} tone="window" />
            </div>
          </div>
        </div>
      </div>

      {/* Reproductor simulado: en Voca real, la música suena en el navegador. */}
      <div className="space-y-3 border-t border-line px-4 py-3.5 sm:px-5">
        <div className="flex items-center gap-1.5">
          <button
            type="button"
            onClick={toggle}
            aria-label={playing ? t.preview.pause : t.preview.play}
            title={playing ? t.preview.pause : t.preview.play}
            className="grid size-10 shrink-0 place-items-center rounded-full bg-lilac text-lilac-ink transition-colors hover:bg-[#ddcdfc]"
          >
            {playing ? (
              <Pause size={17} fill="currentColor" aria-hidden="true" />
            ) : (
              <Play size={17} fill="currentColor" className="translate-x-px" aria-hidden="true" />
            )}
          </button>
          <button
            type="button"
            onClick={restart}
            aria-label={t.preview.restart}
            title={t.preview.restart}
            className={iconButton}
          >
            <RotateCcw size={16} aria-hidden="true" />
          </button>
          <span className="w-9 text-right text-xs text-soft tabular-nums">{formatTime(time)}</span>
          <input
            type="range"
            className="pv-range mx-1 min-w-0 flex-1"
            min={0}
            max={song.duration}
            step={0.1}
            value={time}
            onChange={(event) => seek(Number(event.target.value))}
            aria-label={t.preview.seek}
            aria-valuetext={`${formatTime(time)} / ${formatTime(song.duration)}`}
            style={{ '--fill': `${(time / song.duration) * 100}%` } as CSSProperties}
          />
          <span className="w-9 text-xs text-muted tabular-nums">{formatTime(song.duration)}</span>
          <button
            type="button"
            onClick={() => setMinimal((value) => !value)}
            aria-label={minimalLabel}
            title={minimalLabel}
            aria-pressed={minimal}
            className={`${iconButton} ${minimal ? 'bg-raised text-lilac' : ''}`}
          >
            <MinimalIcon size={17} aria-hidden="true" />
          </button>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-2.5">
          {showThemePicker ? (
            <ThemeSwatches value={theme.id} onChange={changeTheme} />
          ) : (
            <p className="text-xs text-muted">
              <span className="font-semibold text-soft">{t.preview.demoTag}</span>
              {' · '}
              {t.preview.simulated}
            </p>
          )}
          {/* En modo solo letra el pie de la ventana se oculta: el ajuste pasa a la barra. */}
          {minimal && <SyncAdjust delay={delay} onChange={changeDelay} />}
        </div>
      </div>
    </div>
  );
}

/** Silueta de una aplicación cualquiera, para que se entienda que la ventana flota encima. */
function Backdrop() {
  const rows = [
    'w-2/5',
    'w-11/12',
    'w-4/5',
    'w-full',
    'w-3/5',
    'w-10/12',
    'w-1/2',
    'w-11/12',
    'w-2/3',
  ];
  return (
    <div aria-hidden="true" className="absolute inset-0 overflow-hidden p-5 opacity-10 sm:p-7">
      <div className="mb-5 flex gap-1.5">
        <span className="size-2.5 rounded-full bg-white" />
        <span className="size-2.5 rounded-full bg-white" />
        <span className="size-2.5 rounded-full bg-white" />
      </div>
      <div className="space-y-4">
        {rows.map((width, index) => (
          <div key={index} className={`h-3 rounded-full bg-white ${width}`} />
        ))}
      </div>
    </div>
  );
}
