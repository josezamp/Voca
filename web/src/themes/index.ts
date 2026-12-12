/**
 * Temas de la demostración. Cada tema es un conjunto de variables CSS con prefijo --pv-
 * que se aplica únicamente al contenedor de Live Preview: la landing no cambia.
 *
 * Para agregar un tema: sumar su id a ThemeId, definirlo acá y agregar su nombre y
 * descripción en locales (themes.<id>). 'classic' replica los colores de
 * desktop/LyricsWindow.xaml. Los demás llevan el nombre de un tema real de la app
 * (desktop/Appearance.cs), pero su paleta y su resaltado son una ilustración de la web.
 */
import type { PreviewTheme, ThemeId } from './types';

const sans = '"Inter Variable", "Segoe UI", system-ui, sans-serif';
const display = '"Bricolage Grotesque Variable", "Inter Variable", system-ui, sans-serif';

export const themes: readonly PreviewTheme[] = [
  {
    id: 'classic',
    kind: 'app',
    swatch: ['#1D1B29', '#FAF8FF', '#CDB8FA'],
    highlight: 'solid',
    vars: {
      '--pv-stage': '#101016',
      '--pv-window': 'linear-gradient(135deg, #242231 0%, #16151F 100%)',
      '--pv-border': '#514C63',
      '--pv-radius': '16px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.45)',
      '--pv-blur': 'none',
      '--pv-text': '#FAF8FF',
      '--pv-dim': '#BEB7CA',
      '--pv-meta': '#C4B8D7',
      '--pv-accent': '#CDB8FA',
      '--pv-accent-ink': '#261D37',
      '--pv-control': '#2D2939',
      '--pv-divider': '#373343',
      '--pv-font': sans,
      '--pv-weight': '600',
      '--pv-size': '1.5rem',
      '--pv-align': 'left',
      '--pv-origin': 'left center',
    },
  },
  {
    id: 'midnight',
    kind: 'concept',
    swatch: ['#0A0D1A', '#E8EDFF', '#8EA6FF'],
    highlight: 'solid',
    vars: {
      '--pv-stage': '#06070D',
      '--pv-window': '#0A0D1A',
      '--pv-border': '#232A45',
      '--pv-radius': '12px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.6)',
      '--pv-blur': 'none',
      '--pv-text': '#E8EDFF',
      '--pv-dim': '#8B96BC',
      '--pv-meta': '#8B96BC',
      '--pv-accent': '#8EA6FF',
      '--pv-accent-ink': '#0A1030',
      '--pv-control': '#141A30',
      '--pv-divider': '#1C2238',
      '--pv-font': sans,
      '--pv-weight': '500',
      '--pv-size': '1.5rem',
      '--pv-align': 'left',
      '--pv-origin': 'left center',
    },
  },
  {
    id: 'lavender',
    kind: 'concept',
    swatch: ['#EFE9FF', '#2A1F4D', '#6D43D9'],
    highlight: 'solid',
    vars: {
      '--pv-stage': '#1A1626',
      '--pv-window': '#EFE9FF',
      '--pv-border': '#D3C5FA',
      '--pv-radius': '20px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.4)',
      '--pv-blur': 'none',
      '--pv-text': '#2A1F4D',
      '--pv-dim': '#6A5C94',
      '--pv-meta': '#6A5C94',
      '--pv-accent': '#6D43D9',
      '--pv-accent-ink': '#FFFFFF',
      '--pv-control': '#E0D6FB',
      '--pv-divider': '#D9CEF7',
      '--pv-font': display,
      '--pv-weight': '650',
      '--pv-size': '1.6rem',
      '--pv-align': 'left',
      '--pv-origin': 'left center',
    },
  },
  {
    id: 'ocean',
    kind: 'concept',
    swatch: ['#0B2A33', '#E6FBF7', '#5EE0C8'],
    highlight: 'solid',
    vars: {
      '--pv-stage': '#07131A',
      '--pv-window': 'linear-gradient(160deg, #0D303A 0%, #0A1D2B 100%)',
      '--pv-border': '#1F4A55',
      '--pv-radius': '18px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.5)',
      '--pv-blur': 'none',
      '--pv-text': '#E6FBF7',
      '--pv-dim': '#8DBDBF',
      '--pv-meta': '#8DBDBF',
      '--pv-accent': '#5EE0C8',
      '--pv-accent-ink': '#05302B',
      '--pv-control': '#123943',
      '--pv-divider': '#1A4049',
      '--pv-font': sans,
      '--pv-weight': '600',
      '--pv-size': '1.5rem',
      '--pv-align': 'left',
      '--pv-origin': 'left center',
    },
  },
  {
    id: 'karaoke',
    kind: 'concept',
    swatch: ['#160A1E', '#FFD84D', '#FF6FAE'],
    highlight: 'wipe',
    vars: {
      '--pv-stage': '#0C0611',
      '--pv-window': '#160A1E',
      '--pv-border': '#40224F',
      '--pv-radius': '14px',
      '--pv-shadow': '0 18px 40px rgb(0 0 0 / 0.55)',
      '--pv-blur': 'none',
      '--pv-text': '#FFD84D',
      '--pv-unsung': '#F5F0FA',
      '--pv-dim': '#A893B8',
      '--pv-meta': '#A893B8',
      '--pv-accent': '#FF6FAE',
      '--pv-accent-ink': '#3A0A20',
      '--pv-control': '#2A1436',
      '--pv-divider': '#321A40',
      '--pv-font': display,
      '--pv-weight': '800',
      '--pv-size': '1.75rem',
      '--pv-align': 'center',
      '--pv-origin': 'center',
      '--pv-line-shift': 'calc((100% - 100% / 0.7) / 2)',
    },
  },
  {
    id: 'floating',
    kind: 'concept',
    swatch: ['#3A3A4A', '#FFFFFF', '#E4DAFF'],
    highlight: 'solid',
    vars: {
      '--pv-stage': '#15131F',
      '--pv-window': 'rgb(30 30 42 / 0.55)',
      '--pv-border': 'rgb(255 255 255 / 0.14)',
      '--pv-radius': '28px',
      '--pv-shadow': '0 24px 48px rgb(0 0 0 / 0.35)',
      '--pv-blur': 'blur(14px)',
      '--pv-text': '#FFFFFF',
      '--pv-dim': 'rgb(255 255 255 / 0.72)',
      '--pv-meta': 'rgb(255 255 255 / 0.72)',
      '--pv-accent': '#E4DAFF',
      '--pv-accent-ink': '#221A36',
      '--pv-control': 'rgb(255 255 255 / 0.1)',
      '--pv-divider': 'rgb(255 255 255 / 0.12)',
      '--pv-font': display,
      '--pv-weight': '600',
      '--pv-size': '1.6rem',
      '--pv-align': 'center',
      '--pv-origin': 'center',
      '--pv-line-shift': 'calc((100% - 100% / 0.7) / 2)',
    },
  },
];

export const defaultThemeId: ThemeId = 'classic';

export function getTheme(id: ThemeId): PreviewTheme {
  return themes.find((theme) => theme.id === id) ?? themes[0];
}

export type { PreviewTheme, ThemeId } from './types';
