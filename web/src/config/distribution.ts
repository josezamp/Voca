/**
 * Metadatos de distribución. Única fuente para la sección de descargas.
 *
 * Todo lo que figura acá sale del repositorio: la versión, de desktop/Voca.Desktop.csproj
 * y browser/manifest.json; los requisitos y los pasos, de README.md. La descarga es el
 * paquete compilado del release de GitHub de esa versión: al publicar una versión nueva,
 * actualizar `version` y la URL juntas. Cuando la extensión esté en las tiendas, cargar
 * las URL acá: la interfaz muestra los botones solo si hay un enlace.
 */
export interface DistributionChannel {
  /** null mientras no exista una descarga pública. */
  url: string | null;
}

/**
 * Instalador de Windows (scripts/Empaquetar-Instalador.ps1). Todo en null hasta que el instalador esté
 * publicado y su URL sea verificable: mientras tanto la web sigue ofreciendo `desktop.url`. Al publicarlo,
 * copiar versión, tamaño y SHA-256 de artifacts/installer/Voca-Setup-<versión>-x64.json, el mismo build que
 * se subió. No inventar URL de releases.
 */
export interface InstallerChannel extends DistributionChannel {
  version: string | null;
  sizeBytes: number | null;
  sha256: string | null;
}

export const distribution = {
  version: '0.3.0',
  /** Instalador o paquete compilado de Voca Desktop. */
  desktop: {
    url: 'https://github.com/josezamp/Voca/releases/download/v0.3.0/Voca-0.3.0-win-x64.zip',
  } as DistributionChannel,
  /** Instalador oficial: por usuario, sin permisos de administrador, con .NET incluido. */
  installer: {
    url: null,
    version: null,
    sizeBytes: null,
    sha256: null,
  } as InstallerChannel,
  /** Requisitos del instalador (docs/deployment/windows-installer.md). */
  installerRequirements: {
    windows: 'Windows 10 1809 / Windows 11',
    runtime: '.NET Desktop Runtime 10',
  },
  /** Publicación de la extensión en las tiendas. Hoy se carga descomprimida. */
  extension: {
    chromeWebStore: { url: null } as DistributionChannel,
    edgeAddons: { url: null } as DistributionChannel,
    minimumChromeVersion: '111',
  },
  /** Código fuente, para quien prefiera compilar Voca. */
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
/** El flujo con instalador se muestra solo con un instalador publicado y sus datos completos. */
export const hasInstaller =
  distribution.installer.url !== null &&
  distribution.installer.version !== null &&
  distribution.installer.sizeBytes !== null &&
  /^[0-9a-f]{64}$/.test(distribution.installer.sha256 ?? '');
