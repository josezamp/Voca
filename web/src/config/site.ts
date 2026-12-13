/** Datos generales del sitio. Solo destinos reales: sin enlaces de relleno. */
export const site = {
  name: 'Voca',
  origin: 'https://voca.lacasadelplan.com.ar',
  /** Repositorio público del proyecto. */
  repositoryUrl: 'https://github.com/josezamp/Voca',
  roadmapUrl: 'https://github.com/josezamp/Voca/blob/main/ROADMAP.md',
  lrclibUrl: 'https://lrclib.net',
  /** Clave de localStorage para el idioma elegido. */
  localeStorageKey: 'voca.locale',
} as const;

/** Secciones de la landing a las que apunta la navegación. */
export const sections = {
  features: 'funciones',
  how: 'como-funciona',
  customization: 'personalizacion',
  community: 'comunidad',
  download: 'descargas',
} as const;

export type SectionKey = keyof typeof sections;
