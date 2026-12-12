/** Cálculos puros de sincronización: qué verso corresponde a cada instante. */
import type { LyricLine } from './lrc';

export const DELAY_STEP = 0.5;
export const DELAY_LIMIT = 5;

/**
 * Posición dentro de la letra para un instante de reproducción.
 * Un desfase negativo adelanta la letra y uno positivo la atrasa, como en Voca Desktop.
 */
export function lyricPosition(playbackTime: number, delaySeconds: number): number {
  return playbackTime - delaySeconds;
}

/** Índice del verso activo, o -1 si todavía no empezó el primero. */
export function activeLineIndex(lines: readonly LyricLine[], position: number): number {
  let low = 0;
  let high = lines.length - 1;
  let found = -1;
  while (low <= high) {
    const middle = (low + high) >> 1;
    if (lines[middle].time <= position) {
      found = middle;
      low = middle + 1;
    } else {
      high = middle - 1;
    }
  }
  return found;
}

/** Avance del verso activo entre 0 y 1. Lo usan los resaltados progresivos. */
export function lineProgress(
  lines: readonly LyricLine[],
  index: number,
  position: number,
  duration: number,
): number {
  if (index < 0 || index >= lines.length) return 0;
  const start = lines[index].time;
  const end = index + 1 < lines.length ? lines[index + 1].time : duration;
  if (end <= start) return 1;
  return Math.min(1, Math.max(0, (position - start) / (end - start)));
}

export function clampDelay(delaySeconds: number): number {
  return Math.min(DELAY_LIMIT, Math.max(-DELAY_LIMIT, delaySeconds));
}
