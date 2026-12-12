/** Lector de archivos LRC por línea. No depende de React ni del DOM. */

export interface LyricLine {
  /** Segundos desde el inicio de la pista, con la etiqueta [offset] ya aplicada. */
  time: number;
  text: string;
}

export interface ParsedLyrics {
  title?: string;
  artist?: string;
  /** Duración declarada en [length:mm:ss], en segundos. */
  length?: number;
  lines: LyricLine[];
}

const STAMP = /\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]/g;
const TAG = /^\[([a-z]+):(.*)\]$/i;

function parseClock(value: string): number | undefined {
  const [minutes, seconds] = value.trim().split(':');
  const total = Number(minutes) * 60 + Number(seconds);
  return Number.isFinite(total) ? total : undefined;
}

/**
 * Admite varias marcas por verso y las etiquetas [ti], [ar], [length] y [offset].
 * Igual que en Voca Desktop, un [offset] positivo adelanta la letra.
 */
export function parseLrc(source: string): ParsedLyrics {
  const result: ParsedLyrics = { lines: [] };
  let offsetSeconds = 0;

  for (const raw of source.split(/\r?\n/)) {
    const line = raw.trim();
    if (!line) continue;

    const stamps = [...line.matchAll(STAMP)];
    if (stamps.length === 0) {
      const tag = TAG.exec(line);
      if (!tag) continue;
      const [, name, value] = tag;
      switch (name.toLowerCase()) {
        case 'ti':
          result.title = value.trim();
          break;
        case 'ar':
          result.artist = value.trim();
          break;
        case 'length':
          result.length = parseClock(value);
          break;
        case 'offset':
          offsetSeconds = (Number(value) || 0) / 1000;
          break;
      }
      continue;
    }

    const text = line.replace(STAMP, '').trim();
    for (const [, minutes, seconds] of stamps) {
      const time = Number(minutes) * 60 + Number(seconds.replace(':', '.'));
      result.lines.push({ time: Math.max(0, time - offsetSeconds), text });
    }
  }

  result.lines.sort((a, b) => a.time - b.time);
  return result;
}
