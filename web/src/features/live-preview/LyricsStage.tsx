import { memo, useLayoutEffect, useRef, type CSSProperties } from 'react';
import type { LyricLine } from './engine';

interface LyricsStageProps {
  lines: readonly LyricLine[];
  /** -1 antes del primer verso. */
  activeIndex: number;
  /** Avance del verso activo (0 a 1). Solo se pasa con resaltado progresivo. */
  progress?: number;
  label: string;
}

function lineState(index: number, activeIndex: number) {
  if (index === activeIndex) return 'active';
  if (index === activeIndex + 1) return 'next';
  return index < activeIndex ? 'past' : 'later';
}

/**
 * Rollo de versos tipo teleprompter. Solo se vuelve a dibujar cuando cambia el verso
 * activo (o su avance, en temas con resaltado progresivo), no en cada cuadro.
 */
export const LyricsStage = memo(function LyricsStage({
  lines,
  activeIndex,
  progress,
  label,
}: LyricsStageProps) {
  const boxRef = useRef<HTMLDivElement>(null);
  const listRef = useRef<HTMLOListElement>(null);
  const focusIndex = Math.max(activeIndex, 0);

  // Centra el verso en foco. Se recalcula si cambian el tamaño, la tipografía o la letra.
  useLayoutEffect(() => {
    const box = boxRef.current;
    const list = listRef.current;
    if (!box || !list) return;
    const place = () => {
      const line = list.children[focusIndex] as HTMLElement | undefined;
      if (!line) return;
      const shift = box.clientHeight / 2 - line.offsetTop - line.offsetHeight / 2;
      list.style.transform = `translate3d(0, ${Math.round(shift)}px, 0)`;
    };
    place();
    const observer = new ResizeObserver(place);
    observer.observe(box);
    observer.observe(list);
    return () => observer.disconnect();
  }, [focusIndex, lines]);

  return (
    <div ref={boxRef} className="pv-fade relative h-full overflow-hidden">
      <ol ref={listRef} aria-label={label} className="pv-lyrics absolute inset-x-0 top-0">
        {lines.map((line, index) => {
          const state = lineState(index, activeIndex);
          const wipe = state === 'active' && progress !== undefined;
          return (
            <li
              key={line.time}
              className="pv-line"
              data-state={state}
              aria-current={state === 'active' ? 'true' : undefined}
            >
              <span
                className={wipe ? 'pv-wipe' : undefined}
                style={wipe ? ({ '--pv-progress': progress } as CSSProperties) : undefined}
              >
                {line.text}
              </span>
            </li>
          );
        })}
      </ol>
    </div>
  );
});
