# Prácticas de privacidad de Voca · borrador para el panel

Elemento `hjgmcgedhgcahdnnefepliobgclidfif`. Hay un solo formulario para ambas fichas. Los bloques en inglés son propuestas para el panel y el texto en español explica cada respuesta. El responsable debe contrastar las categorías y las certificaciones con el formulario vigente antes de decidir. Ninguna certificación está aprobada aquí.

## Single purpose

Mostrar letras sincronizadas en Voca Desktop para la canción de YouTube Music. Se necesita la aplicación de Windows, instalada aparte. La función principal se puede probar con un archivo local y sin cuenta de Voca.

```text
Voca displays synced lyrics for YouTube Music™ in a floating window using Voca Desktop, a separate Windows app. After consent, the extension reads the player on music.youtube.com and sends one session at a time to Desktop to identify the song and follow playback. Desktop can use local lyrics. Online searches require separate choices in Desktop.
```

## Permission justification

**nativeMessaging** es el único permiso. El instalador registra el host para el ID de tienda. El permiso permite sincronizar la letra y volver a abrir la ventana.

```text
After consent, the extension sends the selected session’s video ID, title, artist, duration, position, speed and playback state (playing, paused or waiting) to ar.voca.desktop on the same PC. Voca Desktop uses this local channel to show synchronized lyrics and reopen the window on a toolbar click. Position, speed and playback state stay local. The extension makes no network requests.
```

**Acceso al sitio** mediante dos scripts en `https://music.youtube.com/*`. No hay `host_permissions`, permiso de historial ni permiso general de pestañas. Incluir esta justificación si el panel la pide.

```text
The scripts load only in the top-level page of each music.youtube.com tab, including background tabs. After consent, the isolated script follows playback and requests player metadata from the page script. The player link can supply a missing video ID. The extension keeps sessions in memory, prioritizes playing tabs and forwards one session at a time to Desktop. It does not send full URLs or read audio, cookies, credentials or general browsing history.
```

## Remote code

Propuesta **No, I am not using remote code**. El ZIP incluye los cuatro scripts. `browser/store.mjs` revisa el paquete y los recursos de la divulgación. Los enlaces legales abren páginas externas.

## Data usage

La [guía de datos de usuario](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq) incluye el tratamiento local. Declarar la actividad del reproductor aunque no se use la API de historial. Revisar las definiciones exactas antes de marcar las casillas.

| Categoría | Propuesta | Fundamento |
| --- | --- | --- |
| Website content | **Marcar** | ID del video, título, artista, duración y datos del reproductor leídos de la página. |
| Web history | **Marcar** | El ID y el título identifican contenido reproducido. Puede obtenerse el ID del enlace del reproductor y recuperarse de los nombres de archivos locales de Desktop. La extensión no conserva una lista de visitas. |
| User activity | **Revisar con el responsable** | Se procesan posición, velocidad, reproducción, pausa, espera y cambios de pista. Declarar si la definición incluye estas interacciones. No se registran clics, pulsaciones, movimientos del puntero ni tráfico de red. |
| Personally identifiable information, Authentication information | No marcar para la extensión | No lee identidad, correo, credenciales ni cookies. Las cuentas opcionales y sus tokens pertenecen a Desktop y al servicio de cuentas. |
| Personal communications, Location, Health, Financial and payment information | No marcar para la extensión | Los scripts no recopilan estas categorías. Revisar por separado la infraestructura de los servicios opcionales. |

### Destinos, control y conservación

- El navegador guarda decisión, fecha y versión del aviso en IndexedDB. Las opciones permiten retirar el consentimiento y detener la lectura y el canal nativo. Retirarlo no elimina las letras ni los ajustes guardados por Desktop.
- En Desktop, Voca Cloud, la búsqueda automática y LRCLIB vienen desactivados y se cambian en **Privacidad**. Con LRCLIB se puede buscar a pedido. La búsqueda automática requiere además su propia autorización.
- LRCLIB recibe título y artista, variantes o texto de búsqueda, y el ID de la letra al descargar. Puede recibir consultas desde Desktop o desde el servidor. Cada proveedor ve la IP de quien lo consulta.
- Con Voca Cloud y LRCLIB, la consulta al catálogo incluye proveedor, ID del video, título, artista y duración disponible. No lleva la cuenta. Los datos de la primera consulta pueden conservarse en el catálogo compartido y mostrarse a otras personas. La renovación de sesión con Voca Cloud activo es independiente de las búsquedas.

Texto de apoyo para explicar las transferencias si el panel lo solicita.

```text
The browser stores the consent decision, date and disclosure version. Consent can be withdrawn in extension options. Desktop can save lyrics and timing offsets keyed by video ID. Voca Cloud, automatic search and LRCLIB are off by default. LRCLIB receives title and artist or search text and a lyrics ID for downloads. Automatic search also requires separate permission. With both services enabled, Desktop sends the provider, video ID, title, artist and available duration to Voca Cloud. First lookup details may persist in a shared catalog visible to others. The lookup is not tied to a Voca account. The server also queries LRCLIB.
```

## Certificaciones y política

**Bloqueante.** `https://voca.lacasadelplan.com.ar/privacy` sigue como borrador sin aprobar en `web/src/config/legal.ts`. Revisar también la versión pública y su vigencia. La declaración de uso limitado del borrador no certifica cumplimiento.

- Verificar la [divulgación previa a la instalación](https://developer.chrome.com/docs/webstore/program-policies/disclosure-requirements) y el consentimiento afirmativo. La pantalla de Voca se abre al instalar y bloquea la lectura del reproductor hasta aceptar. Por sí sola no demuestra el paso previo.
- Antes de certificar, verificar usos, transferencias, exposición de metadatos del catálogo, retención, acceso humano y datos derivados según [Limited Use](https://developer.chrome.com/docs/webstore/program-policies/limited-use). Contrastar cada declaración sobre venta, finalidad, publicidad, crédito y préstamos con la operación real. No marcar por defecto.
- Cotejar [matriz de datos](../docs/legal/data-matrix.md), [ficha ES](listing/es.md), [ficha EN](listing/en.md), [divulgación](../browser/disclosure.js) y política aprobada. Registrar las decisiones en la [lista de publicación](../docs/legal/release-checklist.md).
