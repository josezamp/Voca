export type ThemeId = 'classic' | 'midnight' | 'lavender' | 'ocean' | 'karaoke' | 'floating';

export interface PreviewTheme {
  id: ThemeId;
  /**
   * 'app': aspecto que Voca Desktop tiene hoy.
   * 'concept': exploración visual exclusiva de la web; no existe en la aplicación.
   */
  kind: 'app' | 'concept';
  /** Colores representativos para el selector: fondo, texto y acento. */
  swatch: [string, string, string];
  /** 'solid': verso activo de un color. 'wipe': el verso se llena a medida que avanza. */
  highlight: 'solid' | 'wipe';
  /** Variables CSS que se aplican solo al contenedor de la demostración. */
  vars: Record<`--pv-${string}`, string>;
}
