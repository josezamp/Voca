export const legalEs = {
  label: 'Información legal',
  home: 'Inicio',
  breadcrumb: 'Ruta de navegación',
  contents: 'En esta página',
  version: 'Versión',
  updated: 'Última actualización',
  published: 'Publicación',
  effective: 'Vigencia',
  draft: 'Borrador sin vigencia',
  pending: 'Pendiente',
  operator: 'Responsable y operador',
  contact: 'Contacto',
  unconfirmed:
    'Falta confirmar la identidad, el domicilio y el canal de contacto del responsable antes de publicar este documento.',
  authority: 'Derechos y reclamos ante la AAIP',
  limitedUse: 'Requisitos de uso limitado de Chrome Web Store',
  privacy: {
    title: 'Política de Privacidad',
    description:
      'Conocé qué datos usa Voca para sincronizar letras, qué se guarda en tu PC, cómo desactivar Voca Cloud y LRCLIB y cómo ejercer tus derechos.',
    intro:
      'Podés ver letras sin crear una cuenta. La sincronización ocurre en tu PC. Para encontrar letras, Voca Desktop puede consultar a Voca Cloud y a LRCLIB.',
    sections: {
      scope: {
        title: 'Alcance y responsable',
        paragraphs: [
          'Esta política abarca Voca.Web, la extensión para Chrome y Edge, Voca Desktop para Windows y los servicios de Voca Cloud, incluidos Voca Accounts y Voca Ratings. El operador de Voca en Argentina es responsable del tratamiento de datos que describe esta política.',
          'El registro público sigue cerrado. Las cuentas, las valoraciones y los reportes están implementados, pero las acciones que requieren una cuenta verificada todavía no están abiertas al público general. La extensión y Voca Desktop se instalan por separado.',
        ],
      },
      extension: {
        title: 'Datos del reproductor',
        paragraphs: [
          'Al instalarse, la extensión muestra una pantalla que explica qué lee y a dónde va. Hasta que aceptes no lee el reproductor ni abre Voca Desktop, y podés retirar tu aceptación desde las opciones de la extensión. La extensión guarda tu decisión, la fecha y la versión del aviso en el navegador. Solo empieza a leer cuando comprueba que tu aceptación quedó guardada. Si retirás la aceptación, la extensión deja de leer en el acto, y si no puede guardar esa decisión te lo avisa. Sus scripts se cargan solo en la página principal de cada pestaña de music.youtube.com, incluso en segundo plano. Una vez que aceptás, leen el identificador del video, el título, el artista, la duración, la posición, la velocidad y el estado de reproducción. Si falta el identificador, pueden extraerlo del enlace del reproductor.',
          'La extensión mantiene las sesiones en memoria y prioriza las que están reproduciendo música. Envía los datos de una sola sesión por vez a Voca Desktop mediante Chrome Native Messaging, un canal local del navegador. Así la aplicación identifica la canción, busca la letra y sigue las pausas y los saltos. La posición, la velocidad y el estado quedan en el dispositivo.',
          'La extensión no hace solicitudes de red propias, no envía audio ni la URL completa y no accede a otros sitios. No obtiene contraseñas ni tokens de Google, no lee correos ni conversaciones privadas y no guarda un historial general de navegación.',
        ],
      },
      local: {
        title: 'Archivos en tu PC',
        paragraphs: [
          'En %LOCALAPPDATA%\\Voca\\Lyrics\\youtube-music se guardan letras descargadas y copias de archivos importados (.lrc), desfases (.offset) y, para descargas, referencias al proveedor, identificadores y huellas del contenido o hashes (.json). Los nombres de archivo permiten reconocer el video asociado.',
          'En %LOCALAPPDATA%\\Voca se guardan el tema, la fuente, los colores y otros ajustes en appearance.json, y el tamaño, la posición y el modo de ventana en window.txt. Si iniciás sesión, account.bin conserva el token de renovación y los nombres de usuario y visible, protegidos con DPAPI para tu usuario de Windows. El token de acceso queda en memoria. El archivo privacy.json guarda si activaste o desactivaste Voca Cloud, la búsqueda automática y LRCLIB, si la instalación ya existía antes de ese control, cuándo confirmaste tus elecciones y con qué versión de la información sobre el uso de datos lo hiciste. No se envía a ningún servicio. Si esa información cambia, o si Voca Desktop no puede comprobar con qué versión elegiste, deja de consultar servicios externos hasta que vuelvas a elegir.',
          'Si definiste VOCA_LYRICS_DIRECTORY, buscá todos estos archivos en esa carpeta. Desde Privacidad, en el menú de Voca Desktop, podés ver cuántas letras y ajustes hay guardados y borrar por separado las letras descargadas, las copias importadas y los desfases, o restablecer la apariencia. Cada borrado pide confirmación y no se puede deshacer. Para quitar el resto, cerrá sesión, salí de Voca y borrá solo los archivos de Voca que elijas. El original importado sigue en su ubicación. Borrar archivos locales no elimina la cuenta ni revoca por sí solo una sesión remota.',
        ],
      },
      cloud: {
        title: 'Voca Cloud',
        paragraphs: [
          'El catálogo compartido es opcional y viene desactivado. La primera vez que abrís Voca Desktop, un asistente te explica qué se envía y te deja elegir si activás Voca Cloud, la búsqueda automática y LRCLIB. Hasta que guardes tu elección, Desktop no consulta a ninguno de esos servicios, y cerrar el asistente no autoriza nada. Con los tres desactivados, Desktop funciona en modo local: no hace ninguna consulta por su cuenta y usa solo las letras guardadas y los archivos que importes. Desktop solo busca por su cuenta si activás tanto la búsqueda automática como LRCLIB y falta una letra local. Si habilitás LRCLIB y Voca Cloud, al buscar en el catálogo o identificar una versión Desktop envía a Voca.Api el proveedor, el ID de video, el título, el artista y la duración disponible. No envía archivos locales, ajustes ni desfases.',
          'Estas consultas al catálogo no llevan tokens de sesión ni se vinculan a tu cuenta, incluso si iniciaste sesión. La conexión puede revelar tu dirección IP. Los datos de la primera consulta pueden quedar en el catálogo y mostrarse a otras personas.',
          'El catálogo guarda identificadores, metadatos de grabaciones y letras como título, artista, álbum y duración, referencias externas, versiones, hashes, fechas de alta y consulta al proveedor y un contador de discrepancias. Procesa las letras externas para calcular su hash y descarta el texto.',
          'Para evitar búsquedas repetidas, la API mantiene en memoria resultados por título y artista durante 30 minutos por defecto. Los registros del catálogo se conservan independientemente de las cuentas, sin un plazo de eliminación confirmado.',
          'Para desactivarlo, abrí Privacidad en el menú de Voca Desktop y apagá Voca Cloud. El cambio vale en el acto, cancela las consultas en curso y no borra nada. Desactivado, Desktop no consulta el catálogo ni permite ver valoraciones, valorar o reportar. No cierra tu sesión ni borra account.bin: la sesión guardada queda en pausa y Desktop no la restaura, no la renueva ni consulta tu perfil hasta que vuelvas a activar Voca Cloud. Para cerrarla usá Cerrar sesión. Si lo hacés con Voca Cloud desactivado, Desktop te avisa antes de enviar la única solicitud que invalida la sesión en el servidor. Las búsquedas directas en LRCLIB pueden continuar mientras LRCLIB siga activado. También podés restringirlo en todo el equipo con "Enabled": false dentro de "VocaCloud" en el archivo appsettings.json junto a Voca.exe, o con VOCA_CLOUD=off antes de abrir el navegador, y reiniciando el navegador y Voca.',
        ],
      },
      providers: {
        title: 'Servicios externos',
        paragraphs: [
          'Desktop y Voca.Api consultan a LRCLIB por título y, si está disponible, artista. Desktop puede enviar variantes o lo que escribas al buscar, y el ID de la letra para descargar una versión elegida manual o automáticamente. LRCLIB recibe la IP del equipo que consulta, la identificación del cliente y, si se configuró, el contacto incluido en el agente de usuario (VOCA_LRCLIB_CONTACT en Desktop). Desde Privacidad podés desactivar la búsqueda automática, y Desktop solo busca cuando elegís Buscar letra, o desactivar LRCLIB. Con LRCLIB desactivado, Desktop no le envía búsquedas ni descargas y tampoco consulta el catálogo de Voca Cloud, porque esa consulta hace que Voca.Api busque en LRCLIB. Las letras guardadas y los archivos que importes siguen funcionando.',
          'Cloudflare interviene en la distribución y protección de la web y la API. Puede procesar direcciones IP, direcciones solicitadas y cabeceras. La web pública también usa su medición de rendimiento, detallada más adelante. Si seguís enlaces al repositorio o a las descargas, GitHub recibe tu solicitud.',
          'YouTube Music gestiona tu reproducción y tu cuenta de Google conforme a sus propias condiciones. Voca es independiente de Google, YouTube y LRCLIB. Los servicios externos pueden tratar datos fuera de Argentina. Falta confirmar los destinos, las garantías y los plazos aplicables.',
          'No hay un proveedor de correo de producción confirmado. Al habilitar el envío, el proveedor recibirá tu dirección, usuario y el mensaje con el aviso de seguridad o el enlace de verificación o recuperación que corresponda.',
        ],
      },
      accounts: {
        title: 'Cuentas y seguridad',
        paragraphs: [
          'La cuenta es opcional. Para crearla se requieren usuario, correo y contraseña. En una cuenta activa con correo verificado, el identificador interno, el usuario y el nombre visible opcional son públicos.',
          'Se mantienen privados el correo y su verificación, el hash de la contraseña, el estado, los roles, las fechas de alta y modificación, los intentos fallidos, los bloqueos y los datos de sesiones, autorizaciones y tokens. Al registrarte se guardan en tu cuenta la versión de los términos que aceptaste y la fecha de aceptación. Si la versión cambia o falta esa constancia, te pedimos que revises y aceptes los términos antes de volver a iniciar sesión. La nueva aceptación reemplaza la anterior. Podés cancelar y seguir usando Voca sin cuenta. Esa aceptación contractual no sustituye un consentimiento específico.',
          'En el flujo de Desktop escribís la contraseña en las páginas de Voca.Api en el navegador. ASP.NET Core Identity gestiona el hash. El acceso usa HTTPS y OpenID Connect con PKCE, con retorno local a la aplicación. La extensión no recibe credenciales ni tokens. Con Voca Cloud activado, Desktop puede renovar tu sesión al iniciarse; desactivado, no la restaura ni la renueva. Envía los tokens solo a Voca.Api. Estas medidas reducen riesgos, pero ningún sistema es infalible.',
        ],
      },
      ratings: {
        title: 'Valoraciones y reportes',
        paragraphs: [
          'Reproducir una canción no genera votos ni reportes. El promedio, la cantidad y la distribución de votos son públicos. Para consultar tu voto, cambiarlo o quitarlo, reportar un problema o pedir una actualización del catálogo se usa tu sesión. Estas acciones identifican la grabación o la asociación y la versión correspondientes.',
          'Al valorar, Desktop envía de una a cinco estrellas y el hash para verificar la versión. La API guarda el voto, sus fechas y su vínculo privado con tu cuenta hasta que lo quites o elimines la cuenta. Podés modificarlo desde la ventana de valoración.',
          'Los reportes guardan autor, categoría, texto opcional, estado, fecha y referencias. Solo moderadores y administradores autorizados pueden consultarlos en la API. Evitá incluir datos sensibles. Si un moderador verifica una asociación, se guarda quién lo hizo y cuándo. Se muestra públicamente la verificación.',
          'Al eliminar la cuenta se quitan tus votos del cálculo, se borran el autor y el texto de tus reportes y se mantienen la categoría, las referencias, el estado y la fecha. Tus verificaciones permanecen sin identificarte como responsable. No hay un plazo confirmado para eliminar esos registros restantes.',
        ],
      },
      retention: {
        title: 'Registros y conservación',
        paragraphs: [
          'Voca.Api limita sus registros a avisos de funcionamiento, tipos de falla y recuentos de resultados descartados. Ante un error interno genera un código aleatorio para ubicar ese fallo sin registrar tu cuenta ni la canción. Para limitar solicitudes usa en memoria la IP o un prefijo IPv6 en ventanas de un minuto. Algunas operaciones usan límites por cuenta de un minuto o una hora. Estas ventanas no determinan cuánto duran los registros.',
          'La autenticación usa intentos fallidos, bloqueos, fechas y estados de sesión para proteger la cuenta. Por defecto el acceso dura 15 minutos y la sesión permite hasta 30 días de inactividad y 90 días en total. Una tarea diaria solicita la limpieza de tokens y autorizaciones elegibles con un umbral configurable de 14 días. El vencimiento no garantiza el borrado inmediato.',
          'Los datos de la cuenta se conservan mientras exista. Un registro sin confirmar cuyo plazo venció puede eliminarse al volver a intentar el alta. La baja revoca las sesiones. El servidor IIS, Cloudflare y otros sistemas de diagnóstico pueden registrar por separado tu IP, la dirección solicitada y otros datos de conexión. Falta confirmar qué registros se guardan en producción, quién accede, cuánto tiempo se conservan y cuándo se eliminan las copias de seguridad.',
        ],
      },
      web: {
        title: 'Cookies y medición web',
        paragraphs: [
          'Voca.Web guarda el idioma en localStorage con la clave voca.locale. Podés borrar los datos del sitio en el navegador. Si bloqueás ese almacenamiento, podés seguir leyendo y cambiar el idioma durante la visita. El código de Voca.Web no utiliza sessionStorage ni instala cookies de terceros.',
          'En la web pública, Cloudflare Web Analytics recibe datos de rendimiento como la URL visitada, un identificador de carga, tiempos de navegación y renderizado y datos técnicos del navegador. Esta medición de la web es independiente de la extensión. Debe confirmarse la configuración de cookies de infraestructura y la necesidad de consentimiento en cada territorio.',
          'Las páginas de Voca.Api usan la cookie temporal voca.signin para completar el acceso y voca.af para proteger formularios contra solicitudes falsificadas. La primera se elimina al emitir el código de autorización. Podés borrar las cookies del sitio de la API desde el navegador. Estas páginas legales no requieren iniciar sesión ni aceptar cookies opcionales.',
        ],
      },
      rights: {
        title: 'Tus derechos y la baja',
        paragraphs: [
          'Según la ley aplicable, incluida la Ley argentina 25.326, podés pedir acceso, rectificación, actualización o supresión de tus datos y retirar tu consentimiento cuando sea la base del tratamiento. También pueden corresponderte derechos adicionales en tu país.',
          'Desde Mi cuenta podés revisar tu perfil y cambiar el nombre visible. Para darte de baja elegí Eliminar cuenta. En el navegador ingresá usuario o correo y contraseña, marcá la confirmación y enviá el formulario. Esta operación es irreversible y no borra archivos de tu PC.',
          'Para otros pedidos, indicá al responsable qué derecho querés ejercer y qué datos están involucrados. Puede ser necesario comprobar tu identidad. No envíes contraseñas ni tokens. En Argentina podés presentar un reclamo ante la Agencia de Acceso a la Información Pública (AAIP).',
        ],
      },
      'limited-use': {
        title: 'Uso limitado en Chrome',
        paragraphs: [
          'Voca usará la información obtenida por la extensión de conformidad con la política de datos de usuarios de Chrome Web Store, incluidos los requisitos de uso limitado (Limited Use). Esta regla incluye los datos derivados y agregados.',
          'El único fin es ofrecer y mejorar la visualización de letras sincronizadas, incluida su búsqueda. Las transferencias y el acceso humano se limitan a los supuestos permitidos por esa política. Voca no vende datos personales ni los usa para publicidad personalizada, préstamos o evaluación de solvencia crediticia.',
          'Esta política no sustituye la información destacada ni el consentimiento informado que exige Chrome Web Store antes de la instalación. Al instalar la extensión, Voca también pide tu aceptación antes de leer el reproductor.',
        ],
      },
      contact: {
        title: 'Cambios y contacto',
        paragraphs: [
          'Publicaremos los cambios en esta página con su versión y fechas. Si cambian de forma relevante los usos o destinatarios, lo informaremos de forma destacada antes de aplicar el cambio y pediremos consentimiento cuando corresponda. Para consultas y solicitudes de privacidad usá el contacto del responsable.',
        ],
      },
    },
  },
  terms: {
    title: 'Términos de Uso',
    description:
      'Condiciones de uso de Voca, sus letras sincronizadas, las cuentas opcionales, el catálogo compartido y las aportaciones de usuarios.',
    intro:
      'Voca te permite seguir la letra de una canción mientras suena. Estos términos explican cómo podés usar el software, qué podés compartir y qué derechos conservás.',
    sections: {
      scope: {
        title: 'Aceptación y alcance',
        paragraphs: [
          'Estos términos regulan el uso de Voca.Web, Voca Desktop, la extensión para Chrome y Edge y los servicios de Voca Cloud, incluidos Voca Accounts y Voca Ratings. El operador de Voca se encuentra en Argentina.',
          'Leé las condiciones vigentes antes de usar Voca. Si no estás de acuerdo, no uses el servicio. Cuando el registro esté abierto, tendrás que aceptar los términos para crear una cuenta. La Política de Privacidad explica el tratamiento de datos. Aceptar el contrato no equivale a consentir usos específicos de datos.',
        ],
      },
      service: {
        title: 'Qué ofrece Voca',
        paragraphs: [
          'La extensión conecta YouTube Music con una ventana de Windows. Podés buscar y ver letras sincronizadas, importar archivos LRC, ajustar el tiempo y personalizar el aspecto. Desktop guarda letras y preferencias en tu PC. La demostración de la web simula la reproducción sin audio.',
          'El catálogo compartido de Voca Cloud es opcional y viene desactivado hasta que lo actives. Podés activarlo o desactivarlo como se explica en la Política de Privacidad. Las funciones básicas no requieren cuenta. El registro público sigue cerrado. Las valoraciones y los reportes personales requieren una cuenta verificada y todavía no están abiertos a todos.',
        ],
      },
      license: {
        title: 'Licencia de uso',
        paragraphs: [
          'El operador te concede una licencia limitada, no exclusiva y gratuita para instalar y usar las copias de Voca que distribuye y acceder a sus servicios según estos términos. Conservás los derechos que te otorguen la ley y las licencias específicas aplicables a cada componente.',
          'El acceso al código no otorga por sí solo permiso para redistribuirlo. Los componentes de terceros conservan sus propias licencias. Esta autorización no transfiere marcas, canciones ni letras.',
        ],
      },
      accounts: {
        title: 'Cuentas y seguridad',
        paragraphs: [
          'Si creás una cuenta, usá datos exactos, un correo propio y un nombre de usuario que puedas mantener. Verificá tu correo y mantené la información actualizada. Protegé tu contraseña y tus sesiones. Usá únicamente cuentas para las que tengas autorización.',
          'Si sospechás un acceso indebido, cambiá la contraseña, cerrá las sesiones y avisá al operador. Nunca incluyas contraseñas o tokens en un reporte.',
        ],
      },
      conduct: {
        title: 'Uso aceptable',
        paragraphs: [
          'No envíes spam ni contenido malicioso, no suplantes identidades, no acoses y no publiques datos ajenos sin autorización. Respetá los derechos de autor, las marcas y los demás derechos de terceros.',
          'No manipules votos ni reportes, abuses de la API, eludas los límites de solicitudes, intentes acceder sin autorización a cuentas o sistemas ni ataques la infraestructura o interfieras con el servicio.',
        ],
      },
      copyright: {
        title: 'Letras y derechos de autor',
        paragraphs: [
          'Las canciones y las letras pertenecen a sus respectivos titulares. Voca no adquiere su propiedad ni otorga licencias sobre contenido ajeno. Que una letra esté disponible en LRCLIB no implica que tengas autorización para publicarla, copiarla o redistribuirla.',
          'Desktop obtiene letras externas de LRCLIB. Un archivo LRC que importás se copia localmente. Usá contenido para el que tengas permiso o cuyo uso permita la ley. El catálogo de Voca Cloud guarda referencias, metadatos y hashes, sin conservar ni redistribuir el texto de las letras externas.',
          'Si creés que se infringen derechos de propiedad intelectual, escribí al contacto del operador. Identificá la obra, la referencia o URL cuestionada, tu relación con el titular y una forma de responderte. Evitá reproducir la letra completa.',
        ],
      },
      contributions: {
        title: 'Aportes y moderación',
        paragraphs: [
          'El usuario y el nombre visible del perfil son públicos en cuentas activas verificadas. Las valoraciones voluntarias aportan al promedio, al recuento y a la distribución públicos. Los reportes se destinan a la moderación autorizada. Enviá información pertinente y de buena fe.',
          'Conservás los derechos sobre tus aportes y permitís que Voca los procese y muestre según estas funciones y la Política de Privacidad. El operador podrá revisar, restringir o retirar contenido abusivo o ilícito de manera proporcional. Un reporte no oculta automáticamente una letra.',
          'Voca todavía no permite publicar letras comunitarias. Antes de habilitar esa función se definirán condiciones específicas sobre permisos, atribución, moderación y retiro. Estos términos no conceden una licencia sobre futuras letras.',
        ],
      },
      providers: {
        title: 'Servicios de terceros',
        paragraphs: [
          'Voca es independiente de Google, YouTube y LRCLIB. No es un producto oficial ni cuenta con su patrocinio. Cuando uses servicios de terceros, se aplican sus propias condiciones. Cambios en YouTube Music, LRCLIB o sus interfaces pueden afectar la sincronización, las búsquedas y las descargas.',
        ],
      },
      availability: {
        title: 'Disponibilidad y cambios',
        paragraphs: [
          'El mantenimiento, las actualizaciones y los cambios en navegadores, Windows o servicios externos pueden causar interrupciones o requerir una versión compatible. El operador podrá ajustar funciones para mantener el servicio y comunicará los cambios importantes.',
          'No se garantiza disponibilidad continua ni que exista una letra para cada canción. Las versiones, los tiempos y las recomendaciones pueden contener errores. Conservá copias de los archivos locales que quieras preservar.',
        ],
      },
      pricing: {
        title: 'Gratuidad',
        paragraphs: [
          'Voca se ofrece actualmente de forma gratuita. En el futuro podría ofrecer funciones de pago opcionales. Antes de contratar se informarán su alcance, precio y condiciones, y se requerirá tu aceptación. Estos términos no autorizan cobros ni suscripciones automáticas.',
        ],
      },
      closure: {
        title: 'Suspensión y baja',
        paragraphs: [
          'Ante abuso, acceso indebido o incumplimientos graves o reiterados, el operador podrá limitar el acceso, suspender la cuenta o, si resulta necesario y proporcionado, eliminarla. Podés solicitar una revisión por el canal de contacto. Estas medidas respetarán los avisos y derechos exigidos por ley.',
          'Podés eliminar tu cuenta desde Mi cuenta → Eliminar cuenta. Ingresá usuario o correo y contraseña y confirmá la baja en el navegador. Se revocan las sesiones y se eliminan el perfil y los votos. Los reportes conservan sus datos operativos sin autor ni texto. Las verificaciones quedan sin autor. El catálogo y los archivos de tu PC permanecen.',
        ],
      },
      liability: {
        title: 'Responsabilidad y ley',
        paragraphs: [
          'Cada parte responde por los daños que le sean atribuibles según la ley aplicable. Dentro de los límites legales, el operador no responde por fallas exclusivamente atribuibles a factores fuera de su control razonable. Nada de lo aquí previsto excluye responsabilidades legales obligatorias ni limita derechos irrenunciables de consumidores.',
          'Se aplicará la legislación argentina en la medida que corresponda, sin desplazar las protecciones obligatorias ni los tribunales competentes que te reconozca la normativa de tu jurisdicción.',
        ],
      },
      contact: {
        title: 'Cambios y contacto',
        paragraphs: [
          'Publicaremos cada actualización en esta dirección con su versión y fechas. Avisaremos de cambios sustanciales antes de su vigencia y solicitaremos nueva aceptación cuando corresponda. Para consultas, revisiones o reclamos de propiedad intelectual, contactá al operador.',
        ],
      },
    },
  },
};
