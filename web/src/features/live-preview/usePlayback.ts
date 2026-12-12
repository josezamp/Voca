import { useCallback, useEffect, useState } from 'react';
import { useOnScreen } from '../../hooks/useOnScreen';
import { prefersReducedMotion } from '../../hooks/usePrefersReducedMotion';
import { SimClock } from './engine';

/** Resolución con la que React se entera del tiempo. El reloj es continuo. */
const TICK = 0.05;

interface PlaybackOptions {
  duration: number;
  autoPlay?: boolean;
  loop?: boolean;
}

/**
 * Une el reloj simulado con React. Solo pide cuadros de animación mientras la
 * demostración está reproduciendo y a la vista; en pausa o fuera de pantalla no hace nada.
 */
export function usePlayback({ duration, autoPlay = true, loop = true }: PlaybackOptions) {
  const [clock] = useState(() => new SimClock(duration, loop));
  const [playing, setPlaying] = useState(() => autoPlay && !prefersReducedMotion());
  const [time, setTime] = useState(0);
  const { ref, onScreen } = useOnScreen<HTMLDivElement>();
  const running = playing && onScreen;

  useEffect(() => {
    if (!running) return;
    clock.play();
    let frame = requestAnimationFrame(function tick() {
      const now = clock.time;
      setTime((previous) => (Math.abs(now - previous) >= TICK ? now : previous));
      if (clock.ended) {
        setPlaying(false);
        return;
      }
      frame = requestAnimationFrame(tick);
    });
    return () => {
      cancelAnimationFrame(frame);
      clock.pause();
    };
  }, [running, clock]);

  const seek = useCallback(
    (seconds: number) => {
      clock.seek(seconds);
      setTime(clock.time);
    },
    [clock],
  );

  const toggle = useCallback(() => setPlaying((value) => !value), []);

  const restart = useCallback(() => {
    clock.seek(0);
    setTime(0);
    setPlaying(true);
  }, [clock]);

  return { ref, time, duration, playing, toggle, seek, restart };
}
