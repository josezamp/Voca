/**
 * Canción de demostración. Título, artista y letra son ficticios y se escribieron
 * para esta web: no reproducen ninguna obra existente.
 */
import type { Locale } from '../../../locales';
import { parseLrc, type LyricLine } from '../engine';
import en from './demo.en.lrc?raw';
import es from './demo.es.lrc?raw';

export interface DemoSong {
  title: string;
  artist: string;
  duration: number;
  lines: LyricLine[];
}

function load(source: string): DemoSong {
  const parsed = parseLrc(source);
  const last = parsed.lines.at(-1)?.time ?? 0;
  return {
    title: parsed.title ?? '',
    artist: parsed.artist ?? '',
    duration: parsed.length ?? last + 5,
    lines: parsed.lines,
  };
}

export const demoSongs: Record<Locale, DemoSong> = { es: load(es), en: load(en) };
