/**
 * Metadatos de distribución. Única fuente para la sección de descargas.
 *
 * Todo lo que figura acá sale del repositorio: la versión, de desktop/Voca.Desktop.csproj
 * y browser/manifest.json; los requisitos y los pasos, de README.md. Cuando exista un
 * instalador o una publicación en las tiendas, cargar las URL acá: la interfaz muestra
 * los botones solo si hay un enlace.
 */
export interface DistributionChannel {
  /** null mientras no exista una descarga pública. */
  url: string | null;
}

export const distribution = {
  version: '0.3.0',
  /** Instalador o paquete compilado de Voca Desktop. */
  desktop: { url: null } as DistributionChannel,
  /** Publicación de la extensión en las tiendas. Hoy se carga descomprimida. */
  extension: {
    chromeWebStore: { url: null } as DistributionChannel,
    edgeAddons: { url: null } as DistributionChannel,
    minimumChromeVersion: '111',
  },
  /** Código fuente desde el que hoy se instala Voca. */
  sourceUrl: 'https://github.com/josezamp/Voca',
  platform: { os: 'Windows', arch: 'x64' },
  runtime: '.NET Desktop Runtime 10',
  buildTools: ['.NET SDK 10', 'Node.js 24'],
  browsers: ['Chrome', 'Edge'],
  scripts: {
    prepare: '.\\scripts\\Preparar-Voca.ps1',
    register: '.\\scripts\\Registrar-Voca.ps1',
    extensionFolder: 'artifacts\\extension',
  },
} as const;

export const hasPublicDownload = distribution.desktop.url !== null;
