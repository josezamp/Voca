# Privacidad y almacenamiento de letras

## Lo que queda en tu PC

- Letras vinculadas (`.lrc`) y desfases (`.offset`) en `%LOCALAPPDATA%\Voca\Lyrics\youtube-music`, o en `VOCA_LYRICS_DIRECTORY`.
- Tamaño, posición y modo de la ventana en `window.txt`.

Nada de esto se envía a Voca Cloud. Importar un `.lrc` solo lo copia a esa carpeta: no existe ninguna acción que lo publique.

## Lo que envía el escritorio

Voca Cloud viene activado con la dirección de `appsettings.json`, junto a `Voca.exe`. Se desactiva con `"Enabled": false` en ese archivo o con la variable `VOCA_CLOUD=off`. Activo, el escritorio envía una solicitud por canción, solo cuando no hay letra local:

| Dato | Motivo |
| --- | --- |
| `provider` (`youtube`) e ID del video | Identificar la grabación |
| Título, artista, duración | Buscar candidatas |

No envía archivos locales, desfases, posición de reproducción, historial, identificadores de instalación ni datos de la cuenta del navegador. El User-Agent es `Voca/0.2.0`.

A LRCLIB, el escritorio le envía como hasta ahora el título y el artista al buscar, y el ID del registro elegido (por la persona o por la elección automática) al descargar una letra de Voca Cloud.

## Lo que guarda el servidor

- Por grabación: título, artista, álbum, duración y el ID externo del video. Son datos del catálogo, no de quien escucha.
- Por letra externa: proveedor, ID externo, metadatos públicos del proveedor y un hash del contenido.
- Fechas de creación y de última consulta al proveedor.
- Por grabación, un contador de resoluciones que llegaron con un título o artista distinto al registrado. Es solo un número: no guarda quién consultó ni qué datos envió.

No guarda:

- Usuarios, perfiles anónimos, IPs ni historiales de escucha. La primera persona que resuelve un video no queda asociada a él.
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
