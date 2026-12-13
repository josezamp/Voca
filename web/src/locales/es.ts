import { legalEs } from './legal.es';

/** Textos en español (rioplatense). Es el diccionario de referencia: en.ts debe tener la misma forma. */
export const es = {
  legal: legalEs,
  meta: {
    title: 'Voca · Letras sincronizadas para tu música',
    description:
      'Voca muestra letras sincronizadas en una ventana flotante de Windows mientras tu música suena en YouTube Music. Cada palabra. Cada ritmo.',
  },
  slogan: 'Cada palabra. Cada ritmo.',
  common: {
    comingSoon: 'Próximamente',
    skipToContent: 'Saltar al contenido',
    opensInNewTab: 'se abre en una pestaña nueva',
  },
  nav: {
    label: 'Navegación principal',
    features: 'Funciones',
    customization: 'Personalización',
    community: 'Comunidad',
    download: 'Descargar',
    home: 'Voca, ir al inicio',
    openMenu: 'Abrir menú',
    closeMenu: 'Cerrar menú',
    language: 'Idioma',
    languages: { es: 'Español', en: 'English' },
  },
  hero: {
    eyebrow: 'Tu música, cada palabra.',
    title: 'Sentí cada letra.',
    description:
      'Disfrutá tus canciones favoritas con letras sincronizadas en tiempo real. Una experiencia musical que se adapta a vos, sin importar qué estés haciendo.',
    primaryCta: 'Descargar Voca',
    secondaryCta: 'Ver cómo funciona',
    facts: 'Para Windows · Funciona con YouTube Music en Chrome y Edge',
    previewHint: 'Esto es una demostración: probá pausar, adelantar o cambiar el tema.',
  },
  preview: {
    label: 'Demostración interactiva de Voca',
    demoTag: 'Demo',
    simulated: 'Reproducción simulada, sin audio',
    play: 'Reproducir',
    pause: 'Pausar',
    restart: 'Reiniciar la demostración',
    seek: 'Posición de la canción',
    minimalOn: 'Mostrar solo la letra',
    minimalOff: 'Mostrar los controles de la ventana',
    earlier: 'Adelantar la letra medio segundo',
    later: 'Atrasar la letra medio segundo',
    delay: 'Desfase de la letra',
    statusPlaying: 'Reproduciendo',
    statusPaused: 'En pausa',
    findLyrics: 'Buscar letra',
    linkLrc: 'Vincular .lrc',
    lyrics: 'Letra de la canción de demostración',
    theme: 'Tema de la demostración',
    fictional: 'Canción y artista ficticios, creados para esta demostración.',
  },
  themes: {
    classic: { name: 'Classic', description: 'El aspecto predeterminado de Voca.' },
    midnight: {
      name: 'Midnight',
      description: 'Fondo casi negro y versos blancos, para la noche.',
    },
    lavender: {
      name: 'Lavender',
      description: 'Fondo violeta oscuro, con el verso activo en lila.',
    },
    ocean: { name: 'Ocean', description: 'Fondo azul profundo, con el verso activo en celeste.' },
    karaoke: {
      name: 'Karaoke',
      description: 'Versos centrados, grandes y en negrita, en amarillo.',
    },
    floating: {
      name: 'Floating',
      description: 'Sin fondo: los versos flotan sobre tu escritorio.',
    },
  },
  features: {
    title: 'Hecha para acompañar la música',
    intro: 'Todo lo que ves acá ya funciona en Voca.',
    synced: {
      title: 'Letras sincronizadas',
      body: 'El verso que suena queda en primer plano, el siguiente se anticipa y el resto sube como en un teleprompter. Si pausás, la letra espera con vos.',
      sample: [
        'mejor que cualquier despedida',
        'Cada palabra llega a tiempo',
        'cada silencio tiene su lugar',
        'Si la noche pregunta por vos',
      ],
    },
    floating: {
      title: 'Ventana flotante',
      body: 'Siempre visible sobre lo que estés haciendo. Movela, cambiale el tamaño desde cualquier borde y Voca recuerda dónde la dejaste.',
    },
    search: {
      title: 'Búsqueda en LRCLIB',
      body: 'Si la coincidencia es clara, Voca elige la letra sola. Si no, compará las versiones por álbum y duración y quedate con la que corresponde.',
      useThis: 'Usar esta letra',
      versions: [
        { album: 'Ventanas encendidas', length: '3:42', match: true },
        { album: 'En vivo en el puerto', length: '4:05', match: false },
        { album: 'Sesiones de invierno', length: '3:39', match: false },
      ],
      matchLabel: 'Coincide',
    },
    sync: {
      title: 'Ajuste de sincronización',
      body: 'Corregí el tiempo de a medio segundo. El ajuste se guarda para cada canción.',
    },
    minimal: {
      title: 'Modo solo letra',
      body: 'Ocultá el panel y dejá el verso actual y el siguiente sobre un fondo transparente.',
      sample: ['Que suene, que suene otra vez', 'que la letra me encuentre despierto'],
    },
    lrc: {
      title: 'Tus archivos .lrc',
      body: 'Vinculá un archivo propio a cualquier canción. Voca guarda una copia en tu PC y no la publica.',
    },
    player: {
      title: 'YouTube Music',
      body: 'Una extensión para Chrome y Edge lee el reproductor. El audio sigue saliendo del navegador.',
    },
    themes: {
      title: 'Temas visuales',
      body: 'Voca trae seis temas y deja ajustar la fuente, el tamaño, los colores y la transparencia del fondo.',
      link: 'Ver los temas',
    },
  },
  how: {
    title: 'Cómo funciona',
    steps: [
      {
        title: 'Instalá Voca',
        body: 'Prepará la app de escritorio, registrala en tu usuario de Windows y cargá la extensión en Chrome o Edge.',
      },
      {
        title: 'Reproducí tu música',
        body: 'Abrí YouTube Music en el navegador y poné un tema. La ventana de Voca aparece sola.',
      },
      {
        title: 'Disfrutá la letra',
        body: 'Voca busca la letra en LRCLIB y la sigue verso a verso. Si hay varias versiones, elegís vos.',
      },
    ],
    more: 'Ver los pasos de instalación',
  },
  customization: {
    title: 'Una ventana con tu estilo',
    body: 'Elegí un tema y mirá cómo cambian el fondo, los colores de los versos, el tamaño y la alineación.',
    note: 'Son los seis temas de Voca, con los colores, el tamaño y la alineación que tienen en la aplicación. Los encontrás en el menú Apariencia, donde además podés cambiar la fuente y ajustar cada valor.',
    pickerLabel: 'Temas disponibles en la demostración',
  },
  community: {
    title: 'La música nos conecta. Las letras también.',
    body: 'Construyamos juntos una comunidad donde cada canción pueda tener su mejor versión sincronizada.',
    listLabel: 'Lo que vas a poder hacer',
    items: [
      {
        title: 'Crear una cuenta',
        body: 'Opcional: Voca funciona igual sin iniciar sesión.',
      },
      { title: 'Compartir letras autorizadas', body: 'Propias, de dominio público o con permiso.' },
      { title: 'Crear archivos LRC', body: 'Un editor para sincronizar línea por línea.' },
      {
        title: 'Corregir sincronizaciones',
        body: 'Mejorar entre varios los tiempos de una letra.',
      },
      {
        title: 'Valorar versiones',
        body: 'Para que la mejor sincronización sea fácil de encontrar.',
      },
      { title: 'Reconocer aportes', body: 'Darle crédito a quienes contribuyen.' },
    ],
    status:
      'Los dos primeros pasos ya están hechos: Voca Cloud, un catálogo compartido y opcional de referencias a letras, y las cuentas, que ya forman parte de la aplicación aunque el registro todavía no está abierto. Compartir, corregir y valorar letras viene después.',
    roadmap: 'Ver el roadmap',
  },
  download: {
    title: 'Descargas',
    statusTitle: 'Todavía no hay un instalador público',
    statusBody:
      'Voca está en desarrollo. Hoy se instala desde el código fuente, con los pasos de abajo. Cuando haya un instalador, va a estar acá.',
    sourceCta: 'Ver el código en GitHub',
    downloadCta: 'Descargar Voca',
    version: 'Versión',
    versionNote: 'en desarrollo',
    platform: 'Plataforma',
    requirementsTitle: 'Requisitos',
    requirements: {
      runtime: 'para ejecutar Voca',
      browsers: 'con YouTube Music',
      build: 'solo para compilar desde el código',
      browserJoin: ' o ',
      minVersion: 'o posterior',
    },
    installTitle: 'Instalación',
    steps: [
      'Descargá el paquete, extraelo en su ubicación definitiva y abrí PowerShell en esa carpeta.',
      'Ejecutá {register} para registrar Voca en tu usuario de Windows.',
      'En chrome://extensions o edge://extensions activá el Modo desarrollador, elegí Cargar descomprimida y seleccioná la carpeta {extension}.',
      'Abrí o recargá YouTube Music y reproducí un tema.',
    ],
    installNote:
      'Conservá la carpeta en su ubicación definitiva: el navegador guarda la ruta del ejecutable.',
    extensionTitle: 'Extensión del navegador',
    extensionBody:
      'La extensión para Chrome y Edge todavía no está publicada en las tiendas. Por ahora se carga a mano, en modo desarrollador.',
    installer: {
      cta: 'Descargar el instalador',
      size: 'Tamaño',
      sha256: 'SHA-256',
      sha256Note: 'Compará este valor con el del archivo descargado (Get-FileHash en PowerShell).',
      runtimeIncluded: 'incluido en el instalador',
      noAdmin: 'Se instala para tu usuario, sin permisos de administrador.',
      compatibility: 'Compatibilidad',
      compatibilityBody:
        'Chrome con la extensión de Chrome Web Store. Edge puede instalar la misma extensión si permitís las extensiones de otras tiendas.',
      zip: 'Paquete ZIP (avanzado)',
      zipNote: 'Para instalaciones manuales con PowerShell, siguiendo el README.',
      instructions: 'Instrucciones completas',
      steps: [
        'Descargá Voca Desktop.',
        'Ejecutá el instalador y seguí el asistente. Registra Voca en Chrome y Edge, sin PowerShell.',
        'Agregá la extensión de Voca desde Chrome Web Store.',
        'La extensión explica qué lee del reproductor: aceptá o rechazá su divulgación.',
        'La primera vez que se abre, Voca Desktop te pregunta qué servicios externos puede consultar.',
        'Abrí YouTube Music y reproducí un tema.',
      ],
    },
  },
  footer: {
    navLabel: 'Navegación secundaria',
    product: 'Producto',
    project: 'Proyecto',
    repository: 'Repositorio en GitHub',
    roadmap: 'Roadmap',
    docsSoon: 'Documentación',
    independence:
      'Voca es un proyecto independiente. No está afiliado a YouTube Music, Google ni LRCLIB, ni cuenta con su respaldo. Las marcas pertenecen a sus dueños.',
  },
  notFound: {
    title: 'Esta página no existe',
    body: 'Puede que el enlace esté mal escrito o que la sección todavía no se haya publicado.',
    back: 'Volver al inicio',
  },
};

export type Dictionary = typeof es;
