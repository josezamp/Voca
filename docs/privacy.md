# Privacidad y almacenamiento de letras

## Lo que queda en tu PC

- Letras vinculadas (`.lrc`) y desfases (`.offset`) en `%LOCALAPPDATA%\Voca\Lyrics\youtube-music`, o en `VOCA_LYRICS_DIRECTORY`.
- Tamaño, posición y modo de la ventana en `window.txt`.
- Si iniciaste sesión, `account.bin`: el token de renovación, tu nombre de usuario y tu nombre visible, cifrados con DPAPI para tu usuario de Windows. Se borra al cerrar sesión. El token de acceso vive solo en memoria.

Las letras, los desfases y la ventana no se envían a Voca Cloud. Importar un `.lrc` solo lo copia a esa carpeta: no existe ninguna acción que lo publique.

## Lo que envía el escritorio

Voca Cloud viene activado con la dirección de `appsettings.json`, junto a `Voca.exe`. Se desactiva con `"Enabled": false` en ese archivo o con la variable `VOCA_CLOUD=off`. Activo, el escritorio envía una solicitud por canción, solo cuando no hay letra local:

| Dato | Motivo |
| --- | --- |
| `provider` (`youtube`) e ID del video | Identificar la grabación |
| Título, artista, duración | Buscar candidatas |

No envía archivos locales, desfases, posición de reproducción, historial, identificadores de instalación ni datos de la cuenta del navegador. La consulta de letras es anónima también con la sesión iniciada: no lleva el token de la cuenta. El User-Agent es `Voca/0.3.0`.

A LRCLIB, el escritorio le envía como hasta ahora el título y el artista al buscar, y el ID del registro elegido (por la persona o por la elección automática) al descargar una letra de Voca Cloud.

## Cuentas

La cuenta es opcional. Si creás una, el servidor guarda:

| Dato | Uso | Público |
| --- | --- | --- |
| Identificador interno y nombre de usuario | Identificarte | Sí |
| Nombre visible (opcional) | Mostrarlo junto al usuario | Sí |
| Correo y si está verificado | Verificación, recuperación y avisos de seguridad | No |
| Contraseña | Solo su hash (ASP.NET Core Identity). Nunca el texto | No |
| Fechas de registro y de última modificación, estado de la cuenta | Administración | No |
| Versión de los términos aceptados y fecha, cuando existan | Constancia | No |
| Sesiones: autorizaciones y tokens emitidos, con fechas y estado | Renovar, revocar y detectar reutilización | No |
| Intentos fallidos y bloqueo temporal | Protección contra abuso | No |

No se guarda historial de reproducción, ni qué canciones consulta cada cuenta, ni IPs asociadas a la cuenta. Los tokens no llevan el correo.

- La contraseña se escribe únicamente en las páginas de Voca.Api abiertas en tu navegador. Ni el escritorio ni la extensión la reciben, y la extensión tampoco recibe tokens.
- El escritorio envía los tokens solo a Voca.Api. LRCLIB y YouTube no los reciben.
- Los correos (verificación, recuperación, aviso de cambio de contraseña, aviso de eliminación) se envían por el proveedor configurado. Los enlaces vencen y no confirman nada por sí solos: hace falta apretar un botón en la página.
- Eliminar la cuenta borra el usuario y revoca sus sesiones. Los datos del catálogo no están asociados a personas y no cambian.
- Los registros del servidor usan el identificador interno; no incluyen contraseñas, tokens ni correos.

## Lo que guarda el servidor

- Por grabación: título, artista, álbum, duración y el ID externo del video. Son datos del catálogo, no de quien escucha.
- Por letra externa: proveedor, ID externo, metadatos públicos del proveedor y un hash del contenido.
- Fechas de creación y de última consulta al proveedor.
- Por grabación, un contador de resoluciones que llegaron con un título o artista distinto al registrado. Es solo un número: no guarda quién consultó ni qué datos envió.

No guarda:

- Perfiles anónimos, IPs ni historiales de escucha, con cuenta o sin ella. La primera persona que resuelve un video no queda asociada a él.
- El texto de letras externas. LRCLIB no declara una licencia para su contenido, así que el servidor no lo persiste ni lo redistribuye.

## Registros del servidor

- No se registra el cuerpo de las solicitudes, el contenido de las letras ni los títulos consultados.
- Se registran IDs internos (`TrackId`, `LyricsId`), conteos y tipos de falla de proveedores.
- El rate limiting usa la IP (IPv6 agrupada por /64) en memoria, durante el minuto de la ventana. No se persiste.
- Los errores devuelven un `traceId` para correlacionar, sin trazas ni datos de infraestructura.

## Política de almacenamiento de letras

| Origen | Etapa | Qué se guarda |
| --- | --- | --- |
| Externo (LRCLIB) | 1, actual | Referencia, metadatos y hash. Nunca el texto. |
| Archivo local importado | Actual | Solo en la PC de la persona. |
| Comunidad, dominio público o autorizado | Futura | El texto, cuando haya una publicación explícita y derechos suficientes. |

Si un proveedor autoriza expresamente almacenar o redistribuir su contenido, el cambio se documenta aquí antes de implementarlo.
