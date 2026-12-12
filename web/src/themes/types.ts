export type ThemeId = 'classic' | 'midnight' | 'lavender' | 'ocean' | 'karaoke' | 'floating';

export interface PreviewTheme {
  id: ThemeId;
  /** Colores representativos para el selector: fondo, verso activo y acento. */
  swatch: [string, string, string];
  /** Variables CSS que se aplican solo al contenedor de la demostración. */
  vars: Record<`--pv-${string}`, string>;
}
