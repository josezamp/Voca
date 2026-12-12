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

export function clampDelay(delaySeconds: number): number {
  return Math.min(DELAY_LIMIT, Math.max(-DELAY_LIMIT, delaySeconds));
}
