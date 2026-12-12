/**
 * Temas de la demostración. Cada tema es un conjunto de variables CSS con prefijo --pv-
 * que se aplica únicamente al contenedor de Live Preview: la landing no cambia.
 *
 * Son los seis temas de la aplicación, con los valores de desktop/Appearance.cs
 * (AppearanceThemes). Igual que en la app, un tema cambia el fondo, el color del verso
 * activo y de los demás, el tamaño, el grosor y la alineación; el encabezado, el pie y
 * los botones conservan los colores de desktop/LyricsWindow.xaml. Si cambia un tema en
 * la app, actualizar acá los mismos valores.
 *
 * Para agregar un tema: sumar su id a ThemeId, definirlo acá y agregar su nombre y
 * descripción en locales (themes.<id>).
 */
import type { PreviewTheme, ThemeId } from './types';

/** La fuente predeterminada de la app. Donde no está instalada (fuera de Windows) se usa la de la landing. */
const sans = '"Segoe UI", "Inter Variable", system-ui, sans-serif';

/** La app dibuja el fondo al 98 % de opacidad. */
const solid = (hex: string) => `${hex}FA`;

interface AppTheme {
  id: ThemeId;
  /** Fondo de la ventana, ya como valor CSS. */
  window: string;
  active: string;
  inactive: string;
  /** Tamaño del verso en la app, en px (14 a 40). */
  size?: number;
  weight?: number;
  centered?: boolean;
  swatch: PreviewTheme['swatch'];
  extra?: PreviewTheme['vars'];
}

/** En la demostración, el tamaño predeterminado de la app (21 px) equivale a 1.5rem. */
const BASE_SIZE = 21;

function theme({
  id,
  window,
  active,
  inactive,
  size = BASE_SIZE,
  weight = 600,
  centered = false,
  swatch,
  extra,
}: AppTheme): PreviewTheme {
  return {
    id,
    swatch,
    vars: {
      '--pv-stage': '#101016',
      '--pv-window': window,
      '--pv-border': '#514C63',
      '--pv-radius': '16px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.45)',
      '--pv-lyric-shadow': 'none',
      // Encabezado, pie y botones: iguales en todos los temas, como en la app.
      '--pv-ink': '#FAF8FF',
      '--pv-meta': '#C4B8D7',
      '--pv-accent': '#CDB8FA',
      '--pv-accent-ink': '#261D37',
      '--pv-control': '#2D2939',
      '--pv-divider': '#373343',
      // Versos.
      '--pv-text': active,
      '--pv-dim': inactive,
      '--pv-font': sans,
      '--pv-weight': String(weight),
      '--pv-size': `${Number(((size / BASE_SIZE) * 1.5).toFixed(3))}rem`,
      '--pv-align': centered ? 'center' : 'left',
      '--pv-origin': centered ? 'center' : 'left center',
      ...(centered ? { '--pv-line-shift': 'calc((100% - 100% / 0.7) / 2)' } : {}),
      ...extra,
    },
  };
}

export const themes: readonly PreviewTheme[] = [
  theme({
    id: 'classic',
    // Voca Classic es el único con degradado.
    window: 'linear-gradient(135deg, #242231FB 0%, #16151FF9 100%)',
    active: '#FAF8FF',
    inactive: '#BEB7CA',
    swatch: ['#242231', '#FAF8FF', '#CDB8FA'],
  }),
  theme({
    id: 'midnight',
    window: solid('#101014'),
    active: '#FFFFFF',
    inactive: '#8B8B98',
    swatch: ['#101014', '#FFFFFF', '#8B8B98'],
  }),
  theme({
    id: 'lavender',
    window: solid('#292039'),
    active: '#D8B4FE',
    inactive: '#A396BC',
    swatch: ['#292039', '#D8B4FE', '#D8B4FE'],
  }),
  theme({
    id: 'ocean',
    window: solid('#10232E'),
    active: '#7DD3FC',
    inactive: '#7198AB',
    swatch: ['#10232E', '#7DD3FC', '#7DD3FC'],
  }),
  theme({
    id: 'karaoke',
    window: solid('#111111'),
    active: '#FDE047',
    inactive: '#BDBDBD',
    size: 28,
    weight: 700,
    centered: true,
    swatch: ['#111111', '#FDE047', '#FDE047'],
  }),
  theme({
    id: 'floating',
    // Sin fondo. La app deja una franja al 86 % detrás del encabezado y del pie para que
    // los controles se lean, baja el borde al 35 % y sombrea los versos.
    window:
      'linear-gradient(#111111DB 0 4.5rem, transparent 4.5rem calc(100% - 3.1rem), #111111DB calc(100% - 3.1rem))',
    active: '#FFFFFF',
    inactive: '#C8C8D0',
    swatch: ['#3A3A4A', '#FFFFFF', '#C8C8D0'],
    extra: {
      '--pv-border': '#514C6359',
      '--pv-shadow': 'none',
      '--pv-lyric-shadow': '0 0 8px rgb(0 0 0 / 0.95)',
    },
  }),
];

export const defaultThemeId: ThemeId = 'classic';

export function getTheme(id: ThemeId): PreviewTheme {
  return themes.find((theme) => theme.id === id) ?? themes[0];
}

export type { PreviewTheme, ThemeId } from './types';
