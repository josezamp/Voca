# Privacidad y almacenamiento de letras

## Qué lee la extensión

Al instalarla, la extensión abre una pantalla que explica qué lee y a dónde va. Hasta que aceptes no lee el reproductor ni abre Voca Desktop. Si no aceptás queda inactiva, y podés retirar tu aceptación desde las opciones de la extensión. La extensión guarda tu decisión, la fecha y la versión del aviso en IndexedDB en tu navegador, sin permisos adicionales. La lectura empieza recién cuando la extensión comprobó que la aceptación quedó guardada. Al retirarla deja de leer en el acto, borra su estado en memoria y cierra el canal con Voca Desktop; si no puede guardar el retiro, sigue detenida, te lo avisa y te sugiere desactivarla o quitarla desde el navegador. Si una pestaña pierde el contacto con la extensión (por ejemplo, al actualizarla o desactivarla), deja de leer y espera una autorización nueva.

Una vez que aceptás, Voca observa el reproductor en la página principal de cada pestaña de `https://music.youtube.com/`, incluso en segundo plano, para sincronizar la letra. Lee el ID del video, título, artista, duración, posición, velocidad y estado de reproducción. Si falta el ID en los metadatos puede extraerlo del enlace del reproductor. Mantiene las sesiones en memoria, prioriza las que están reproduciendo música y envía una sola sesión por vez a Voca Desktop mediante Native Messaging. Cuando no hay una pista activa le indica que está inactivo.

La extensión no guarda un historial ni envía el audio, la URL completa, cookies o credenciales. No realiza solicitudes de red propias. Las búsquedas de letras que puede iniciar el escritorio se detallan más abajo.

## Lo que queda en tu PC

- Letras vinculadas (`.lrc`) y desfases (`.offset`) en `%LOCALAPPDATA%\Voca\Lyrics\youtube-music`, o en `VOCA_LYRICS_DIRECTORY`.
- Junto a cada letra descargada, un archivo `.json` con su origen: proveedor, identificador en LRCLIB, identificadores de Voca Cloud y el hash del contenido. No guarda nada sobre vos ni sobre cuándo la escuchaste.
- Tamaño, posición y modo de la ventana en `window.txt`.
- Tus elecciones de privacidad en `privacy.json`: qué servicios externos activaste o desactivaste, si la instalación ya existía antes de este control, cuándo confirmaste y qué versión de la información sobre el uso de datos tenías delante al elegir. Si el archivo estaba dañado cuando elegiste, queda una copia sin tocar en `privacy.invalid.json`. No guarda nada sobre vos ni sobre lo que escuchás.
- Si iniciaste sesión, `account.bin`: el token de renovación, tu nombre de usuario y tu nombre visible, cifrados con DPAPI para tu usuario de Windows. Se borra al cerrar sesión. El token de acceso vive solo en memoria.

Las letras, los desfases, la ventana y las elecciones de privacidad no se envían a Voca Cloud ni a ningún otro servicio. Importar un `.lrc` solo lo copia a esa carpeta: no existe ninguna acción que lo publique.

## Controles de privacidad

El menú del logo abre **Privacidad**. Desde ahí, sin editar archivos:

| Opción | Desactivada |
| --- | --- |
| Voca Cloud | No se consulta el catálogo y no se pueden ver valoraciones, valorar ni reportar. La sesión guardada queda en pausa: no se restaura, no se renueva y no se consulta el perfil. |
| Búsqueda automática de letras | Voca no busca al empezar una canción. **Buscar letra** sigue disponible. |
| LRCLIB | Voca no busca ni descarga letras, ni directamente ni a través de Voca Cloud. |

Los cambios valen en el acto: se cancelan las búsquedas en curso y no se borra nada. Desactivar Voca Cloud no cierra la sesión de la cuenta ni borra `account.bin`: la deja en pausa hasta que lo vuelvas a activar. Para cerrarla está **Cerrar sesión**.

**Modo local.** Con las tres opciones desactivadas Voca no hace ninguna solicitud por su cuenta: ni a Voca Cloud, ni a LRCLIB, ni para restaurar o renovar la sesión, consultar el perfil o reintentar la autenticación. Las letras guardadas, **Vincular .lrc**, los ajustes de sincronización y la apariencia siguen funcionando. Las únicas conexiones posibles son las que pedís vos y Voca anuncia antes: **Cerrar sesión** con una sesión guardada envía una solicitud para invalidarla en el servidor (previa confirmación), y **Eliminar cuenta** abre la página de Voca en tu navegador.

Las tres opciones vienen desactivadas. La primera vez que abrís Voca, un asistente te explica qué lee la extensión y qué enviaría cada servicio, y te deja elegir. Hasta que guardes tu elección, el escritorio no consulta a Voca Cloud ni a LRCLIB y no restaura la sesión de la cuenta. Cerrar el asistente no autoriza nada: vuelve a aparecer la próxima vez. Si ya usabas Voca antes de este control, también te pregunta, y mientras tanto deja de consultar. Si más adelante cambia qué datos usa Voca o a quién se envían, tus elecciones anteriores dejan de valer y el asistente vuelve a preguntarte antes de consultar nada. Lo mismo pasa si Voca no puede comprobar con qué versión de esa información elegiste (por ejemplo, un archivo de preferencias de una versión anterior a ese registro) o si el archivo está dañado: no se toma como aceptación.

La misma ventana muestra cuántas letras y ajustes hay guardados, cuánto ocupan y dónde están, y permite borrar por separado las letras descargadas, las copias de archivos importados y los ajustes de sincronización, o restablecer la apariencia. Cada borrado pide confirmación. Nunca se borra el archivo original que vinculaste, ni archivos que no sean de Voca, ni la cuenta o la sesión.

Quien administra el equipo puede restringir los servicios con `appsettings.json`, junto a `Voca.exe` (`"VocaCloud": { "Enabled": false }`, `"Lrclib": { "Enabled": false }`, `"Privacy": { "AutoSearch": false }`), o con las variables `VOCA_CLOUD=off`, `VOCA_LRCLIB=off` y `VOCA_AUTO_SEARCH=off`. Una restricción así no se puede levantar desde la ventana. Detalle en [architecture/privacy-controls.md](architecture/privacy-controls.md).

## Lo que envía el escritorio

Voca Cloud usa la dirección de `appsettings.json`, junto a `Voca.exe`, y solo se consulta si lo activaste. Se desactiva desde **Privacidad**, con `"Enabled": false` en ese archivo o con la variable `VOCA_CLOUD=off`. Con Voca Cloud y LRCLIB activos, el escritorio envía los siguientes datos al consultar el catálogo. La búsqueda automática requiere además tu permiso y solo se inicia si falta una letra local.

| Dato | Motivo |
| --- | --- |
| `provider` (`youtube`) e ID del video | Identificar la grabación |
| Título, artista, duración | Buscar candidatas |

No envía archivos locales, desfases, posición de reproducción, historial, identificadores de instalación ni datos de la cuenta del navegador. La consulta al catálogo no lleva el token de la cuenta. El servidor puede ver la IP. Los datos de la primera consulta pueden quedar en el catálogo compartido y mostrarse a otras personas. El User-Agent es `Voca/` seguido de la versión del escritorio, por ejemplo `Voca/0.4.0`.

Valorar o reportar son acciones que iniciás vos desde el menú. Al abrir esa ventana el escritorio consulta las valoraciones públicas de la versión (sin token). Si valorás, envía los identificadores de la asociación y de la versión, las estrellas y el hash del contenido guardado; si reportás, la categoría y el texto que escribas. Esas dos operaciones llevan el token de tu cuenta. El texto de la letra no se envía nunca, tampoco al pedir que se actualice una versión: en ese caso es el servidor quien consulta al proveedor. No hay cola sin conexión ni envíos automáticos por reproducción.

Al buscar en LRCLIB, el escritorio envía el título y el artista, variantes o el texto que escribas. Al descargar una versión elegida manual o automáticamente, envía su ID. Con LRCLIB desactivado en **Privacidad** no le envía nada, y tampoco consulta el catálogo de Voca Cloud, porque esa consulta hace que el servidor busque en LRCLIB.

## Cuentas

La cuenta es opcional. Si creás una, el servidor guarda:

| Dato | Uso | Público |
| --- | --- | --- |
| Identificador interno y nombre de usuario | Identificarte | Sí |
| Nombre visible (opcional) | Mostrarlo junto al usuario | Sí |
| Correo y si está verificado | Verificación, recuperación y avisos de seguridad | No |
| Contraseña | Solo su hash (ASP.NET Core Identity). Nunca el texto | No |
| Fechas de registro y de última modificación, estado de la cuenta | Administración | No |
| Última versión de los términos aceptada y fecha UTC | Constancia y control de acceso. Si falta o cambia la versión, se pide reaceptación al iniciar sesión. La baja sigue disponible sin reaceptar | No |
| Sesiones: autorizaciones y tokens emitidos, con fechas y estado | Renovar, revocar y detectar reutilización | No |
| Intentos fallidos y bloqueo temporal | Protección contra abuso | No |
| Valoraciones: asociación, versión, estrellas y fechas | Calcular promedios y mostrarte tu voto | Solo el promedio, la cantidad y la distribución. Nunca quién votó qué |
| Reportes: asociación, versión, categoría, texto opcional y fecha | Que la moderación revise el problema | No. Los leen solo cuentas con rol de moderación |
| Verificaciones hechas por una cuenta con rol de moderación: quién y cuándo | Constancia interna | Solo que la asociación está verificada |

No se guarda historial de reproducción, ni qué canciones consulta cada cuenta, ni IPs asociadas a la cuenta. Los tokens no llevan el correo. Una valoración dice que valoraste una letra, no cuándo ni cuántas veces la escuchaste.

- La contraseña se escribe únicamente en las páginas de Voca.Api abiertas en tu navegador. Ni el escritorio ni la extensión la reciben, y la extensión tampoco recibe tokens.
- El escritorio envía los tokens solo a Voca.Api. LRCLIB y YouTube no los reciben.
- Los correos (verificación, recuperación, aviso de cambio de contraseña, aviso de eliminación) se envían por el proveedor configurado. Los enlaces vencen y no confirman nada por sí solos: hace falta apretar un botón en la página.
- Eliminar la cuenta borra el usuario y revoca sus sesiones. También borra todas sus valoraciones, y los promedios públicos dejan de contarlas en ese momento. Sus reportes quedan sin autor y sin el texto que escribió: se conserva solo la categoría, para que el problema señalado se pueda revisar. Si la cuenta verificó asociaciones, siguen verificadas pero sin el dato de quién lo hizo. Las pistas, letras y versiones del catálogo no están asociadas a personas y no cambian.
- Los registros del servidor usan el identificador interno; no incluyen contraseñas, tokens ni correos.

## Lo que guarda el servidor

- Por grabación: título, artista, álbum, duración y el ID externo del video. Son datos del catálogo, no de quien escucha.
- Por letra externa: proveedor, ID externo, metadatos públicos del proveedor y un hash del contenido.
- Valoraciones, reportes y verificaciones, descritos en «Cuentas».
- Fechas de creación y de última consulta al proveedor.
- Por grabación, un contador de resoluciones que llegaron con un título o artista distinto al registrado. Es solo un número: no guarda quién consultó ni qué datos envió.

No guarda:

- Perfiles anónimos, IPs ni historiales de escucha, con cuenta o sin ella. La primera persona que resuelve un video no queda asociada a él.
- El texto de letras externas. LRCLIB no declara una licencia para su contenido, así que el servidor no lo persiste ni lo redistribuye.

## Registros de Voca.Api

- La aplicación registra avisos operativos, tipos de falla y cantidades de resultados descartados de LRCLIB. El manejador de errores internos genera un `traceId` aleatorio por solicitud y lo comparte con la respuesta para localizar el incidente.
- Se omiten rutas, consultas, IP, cabeceras, cuerpos, credenciales, excepciones y eventos de actividad individual. Los identificadores de cuentas, pistas, letras, versiones y asociaciones quedan fuera de estos logs.
- Los límites de solicitudes usan en memoria la IP o un prefijo IPv6 /64, o bien la cuenta, durante ventanas de un minuto o una hora según la operación. Estas ventanas son independientes de la retención de logs.
- IIS, Cloudflare y los recolectores pueden guardar datos de conexión y URL por separado. Quedan pendientes la inspección del entorno, los registros anteriores y los plazos de borrado. Ver [alcance y pruebas](architecture/logging-data-minimization.md).

## Política de almacenamiento de letras

| Origen | Etapa | Qué se guarda |
| --- | --- | --- |
| Externo (LRCLIB) | 1, actual | Referencia, metadatos y hash. Nunca el texto. |
| Archivo local importado | Actual | Solo en la PC de la persona. |
| Comunidad, dominio público o autorizado | Futura | El texto, cuando haya una publicación explícita y derechos suficientes. |

Si un proveedor autoriza expresamente almacenar o redistribuir su contenido, el cambio se documenta aquí antes de implementarlo.
