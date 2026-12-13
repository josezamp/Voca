# Voca · instrucciones para la revisión de Chrome Web Store

Documento para preparar la revisión de la extensión `hjgmcgedhgcahdnnefepliobgclidfif`. **No enviar a revisión sin autorización separada** (ver la [lista de publicación](legal/release-checklist.md#chrome-web-store)). Antes de pegar el texto en el panel, completar lo marcado como pendiente: hoy el instalador **no está publicado**, así que el revisor todavía no tendría de dónde descargarlo.

## Qué es Voca

Voca muestra la letra sincronizada de la canción que suena en YouTube Music, en una ventana flotante de Windows. Tiene dos partes:

- **La extensión** (este elemento). Solo en `https://music.youtube.com/*`, y solo después de que la persona acepta su pantalla de divulgación, lee del reproductor el identificador del video, título, artista, duración, posición, velocidad y estado de reproducción, y los envía por Native Messaging a Voca Desktop, en el mismo equipo. No hace solicitudes de red, no tiene `host_permissions` y su único permiso es `nativeMessaging`.
- **Voca Desktop**, una aplicación de Windows que muestra la letra. Busca letras en LRCLIB y en el catálogo opcional Voca Cloud solo si la persona lo autoriza en su asistente de primera ejecución; hasta entonces no hace ninguna consulta. También abre archivos `.lrc` locales.

**Dependencia.** Sin Voca Desktop la extensión no tiene función propia: su icono muestra `!` y un clic intenta volver a conectar. Por eso el revisor necesita instalar Voca Desktop.

## Requisitos

- Windows 10 1809 o posterior, o Windows 11, de 64 bits (x64).
- Google Chrome 111 o posterior.
- Voca Desktop 0.4.0 o posterior, instalado con `Voca-Setup-0.4.0-x64.exe`. Incluye .NET; no requiere permisos de administrador.
- Una cuenta de YouTube Music (gratuita alcanza) para reproducir música. **No hace falta una cuenta de Voca.**

## Instalación

1. Descargar `Voca-Setup-0.4.0-x64.exe` desde **[pendiente: URL del release publicado]** y comprobar su SHA-256 con el publicado junto a la descarga (`Get-FileHash .\Voca-Setup-0.4.0-x64.exe` en PowerShell).
2. Ejecutarlo. **[Pendiente mientras no haya firma digital: Windows SmartScreen muestra «Windows protegió su PC»; elegir «Más información» y «Ejecutar de todas formas».]**
3. Seguir el asistente: Siguiente en cada página e Instalar. El instalador registra Voca Desktop para Chrome y Edge (Native Messaging, solo para este ID de extensión), en `%LOCALAPPDATA%\Programs\Voca`, sin permisos de administrador y sin conectarse a internet.
4. La última página recuerda que la extensión se agrega aparte. Finalizar.

Para desinstalar: Configuración > Aplicaciones > Voca > Desinstalar. Los datos se conservan salvo que se pida borrarlos.

## Agregar la extensión y el consentimiento

1. Instalar la extensión desde su ficha (o, en revisión, desde el paquete enviado).
2. Se abre sola una pantalla de divulgación que explica qué se lee del reproductor, dónde, a dónde va y qué decide aparte Voca Desktop, con enlaces a la Política de Privacidad y a los Términos de Uso.
   - **Aceptar y continuar** habilita la lectura en las pestañas de YouTube Music abiertas.
   - **No aceptar** deja la extensión inactiva: no lee el reproductor ni abre Voca Desktop. El icono muestra `!` y un clic vuelve a la pantalla.
3. La aceptación se puede retirar desde las opciones de la extensión (Detalles > Opciones de extensión): las pestañas dejan de leer y se cierra el canal con Voca Desktop.

## Probar la función principal (sin cuenta)

1. Abrir `https://music.youtube.com` y reproducir una canción.
2. Voca Desktop se abre solo. La primera vez muestra un asistente de privacidad («Privacidad · Voca») con tres opciones desactivadas: **Voca Cloud**, **Búsqueda automática de letras** y **LRCLIB**. La interfaz de Voca Desktop está en español.
   - Para ver letras de internet, activar **LRCLIB** y **Búsqueda automática de letras** y pulsar **Guardar y continuar**. (Voca Cloud es opcional.)
   - Para probar sin red, dejar todo desactivado: Voca queda en modo local y no hace ninguna solicitud.
3. Con LRCLIB activo, Voca busca la letra de la canción. Si hay una coincidencia clara la muestra sola; si no, **Buscar letra** lista las versiones disponibles para elegir. Muchas canciones populares tienen letra sincronizada en LRCLIB.
4. Sin conexión o en modo local: botón **Vincular .lrc** de la ventana y elegir un archivo `.lrc` (el repositorio incluye `examples/prueba.lrc`, con «Primera línea» a 0 s y «Segunda línea» a 3 s).

## Validar la sincronización

- La línea resaltada sigue la posición de la canción y la siguiente aparece debajo.
- **Pausa**: la letra se detiene en la línea actual; al reanudar sigue desde ahí.
- **Saltar** con la barra de progreso de YouTube Music: la letra salta a la línea correspondiente en menos de un segundo.
- **Cambiar de canción** (siguiente pista): Voca muestra la letra del tema nuevo o permite buscarla.
- **Varias pestañas** de YouTube Music: Voca sigue la que empezó a reproducir más recientemente.
- **Cerrar Voca Desktop**: un clic en el icono de la extensión lo vuelve a abrir y retoma la canción.
- **−0,5 s / +0,5 s** ajusta el desfase de la letra para ese video.

## Problemas habituales

| Síntoma | Causa y solución |
| --- | --- |
| El icono muestra `!` y no se abre nada | Falta aceptar la divulgación (un clic la abre), o Voca Desktop no está instalado. Volver a ejecutar el instalador lo repara. |
| El instalador dijo que Chrome usa «otra instalación de Voca» | Había una instalación manual anterior. Responder **Sí** para usar la instalada. |
| Voca se abre pero no muestra letra | En el asistente de privacidad no se activó LRCLIB, o la canción no tiene letra sincronizada. Probar **Buscar letra** o **Vincular .lrc**. |
| Una directiva del equipo bloquea Native Messaging | El instalador lo avisa en «Verificación de requisitos». Usar un equipo sin esa directiva. |
| Windows SmartScreen bloquea el instalador | Instalador sin firma (ver arriba). |

## Funciones que requieren cuenta

Ninguna función necesaria para la finalidad principal requiere cuenta. Con Voca Cloud activado, el menú suma **Iniciar sesión**, **Valorar letra actual** y **Reportar un problema**, que sí requieren una cuenta de Voca; el registro de cuentas **todavía no está abierto al público**. Se pueden ignorar en la revisión. Ver las valoraciones existentes no requiere cuenta.

## Política de privacidad y soporte

- Política de Privacidad: https://voca.lacasadelplan.com.ar/privacy **[pendiente: aprobar y publicar la versión vigente; hoy es un borrador]**
- Términos de Uso: https://voca.lacasadelplan.com.ar/terms
- Soporte: el correo de contacto publicado en https://voca.lacasadelplan.com.ar/privacy#contact
- Sitio: https://voca.lacasadelplan.com.ar

## Versión breve en inglés para el panel (Test instructions)

Completar las URL pendientes antes de pegar. Ajustar si cambia algo de lo de arriba.

```text
Voca shows synchronized lyrics for the song playing on YouTube Music in a floating Windows window. The extension only works together with the Voca Desktop app (Windows 10 1809+ or Windows 11, x64). No Voca account is needed.

1. Download and run the Voca Desktop installer: [INSTALLER URL] (SHA-256: [HASH]). It installs per user, without admin rights, and registers Voca for this extension ID only. [If unsigned: SmartScreen may warn; choose "More info" > "Run anyway".]
2. Install the extension. A disclosure screen opens: click "Accept and continue". Until you accept, the extension reads nothing and does not open Voca Desktop.
3. Open https://music.youtube.com and play a popular song. Voca Desktop opens and asks which external services it may use. The Voca Desktop UI is in Spanish: turn on "LRCLIB" and "Búsqueda automática de letras" (automatic lyrics search) and click "Guardar y continuar" (save and continue) to fetch lyrics from LRCLIB. Or keep everything off and use the "Vincular .lrc" button with a local .lrc file.
4. The highlighted line follows playback. Test pause, seeking with the progress bar, next track, and closing Voca Desktop (clicking the extension icon reopens it).

Account features (sign in, ratings, reports) are optional and not needed to test the core purpose. Privacy policy: https://voca.lacasadelplan.com.ar/privacy. Support: contact address listed at https://voca.lacasadelplan.com.ar/privacy#contact
```
