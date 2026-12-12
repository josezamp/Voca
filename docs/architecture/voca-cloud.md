# Arquitectura de Voca Cloud

## Arquitectura actual

```
YouTube Music ──► extensión (browser/) ──Native Messaging──► Voca Desktop (desktop/)
                                                               │
                                     preferencia local ◄───────┤  %LOCALAPPDATA%\Voca\Lyrics\youtube-music
                                                               │
                               Voca Cloud (opcional) ◄─────────┤  POST /api/v1/catalog/resolve
                                                               │
                                      LRCLIB (directo) ◄───────┘  búsqueda de respaldo y descarga de la letra elegida
```

- La extensión envía el ID real del video, título, artista, posición, velocidad y estado. El escritorio interpola el tiempo.
- Cada video tiene un `.lrc` local (ID en hexadecimal) y un `.offset` con el desfase personal. Esos archivos son la preferencia de la persona y no se envían a ningún servidor.
- `Voca.Api` (`server/`) es un monolito modular ASP.NET Core .NET 10 con EF Core y SQL Server.

## Flujo de resolución en el escritorio

1. Llega una pista nueva. `LyricsWindow.Receive` lee la letra y el desfase locales.
2. Si hay letra local, se muestra de inmediato y no se consulta nada.
3. Si no hay, se crea una sesión de búsqueda para ese video (`LyricsSearch`). Espera 700 ms por si la canción cambia enseguida. El primer cuadro de un tema suele llegar sin duración, así que después espera hasta 2 s más el cuadro que la trae; si no llega, busca igual.
4. Con Voca Cloud activo (`appsettings.json` junto a `Voca.exe`; las variables `VOCA_CLOUD_URL` y `VOCA_CLOUD` tienen prioridad), `VocaCloudClient` envía `provider`, `externalId`, `title`, `artist` y `durationMs` a `/api/v1/catalog/resolve`.
5. Si el título o el artista que devuelve el catálogo no son los de la canción que suena, la respuesta se descarta y se sigue con el paso 7.
6. Si responde con candidatas sincronizadas de LRCLIB, aparecen en **Buscar letra** con la marca «Voca Cloud». Al elegir una, el escritorio descarga el texto de `lrclib.net/api/get/{id}` y lo guarda en la PC como antes.
7. Si Voca Cloud no responde, tarda más de 4 s, devuelve un error o no tiene candidatas, se busca directamente en LRCLIB como en la versión 0.2.
8. Tras una falla o un 429, el cliente deja de consultar a Voca Cloud por 2 minutos (o lo que indique `Retry-After`).

Garantías que ya tenía el escritorio y se conservan:

- Una sola búsqueda por video. Las actualizaciones de posición no repiten consultas.
- Cambiar de canción cancela la sesión anterior y una respuesta tardía no reemplaza la letra de otra canción.
- La consulta corre fuera del hilo de interfaz; un error del servidor nunca afecta la reproducción.
- Elegir una versión no modifica el desfase del video.
- La selección sigue siendo explícita: Voca no aplica una letra sin que la persona la elija.

## Servidor

```
server/
├── Domain/                         entidades del catálogo
├── Features/
│   ├── Catalog/                    resolve, validación, consultas y servicio de resolución
│   ├── Tracks/                     GET /api/v1/tracks/{id}/lyrics
│   ├── Lyrics/                     GET /api/v1/lyrics/{id}
│   └── Providers/                  ILyricsProvider, proveedores de pistas, caché de búsquedas
├── Infrastructure/
│   ├── Persistence/                VocaDbContext y migraciones
│   └── ExternalProviders/LrcLib/   LrcLibLyricsProvider y su control de tráfico
├── Configuration/                  opciones por ambiente
└── Common/                         texto, hash, rate limiting, errores
tests/api/                          Voca.Api.Tests
```

### Resolución en el servidor

1. Validar y limpiar la solicitud. Solo se acepta `youtube` con un ID de 11 caracteres válidos.
2. Buscar `TrackSource (Provider, ExternalId)`. Si no existe, crear `Track` + `TrackSource`. Ante una carrera, la restricción única decide y la solicitud perdedora relee la fila ganadora.
3. Si el título o el artista recibidos no coinciden con los de la pista registrada, sumar uno a `MetadataConflictCount` y responder `metadataMismatch` sin candidatas ni llamadas externas.
4. Si la última consulta a proveedores sigue vigente (14 días con candidatas, 24 h sin ellas), devolver lo guardado sin llamadas externas (`lyricsLookup: cached`).
5. Si venció, consultar cada `ILyricsProvider` a través de `ProviderSearch`, que une búsquedas iguales en curso y recuerda el resultado 30 minutos por título y artista normalizados. Si la consulta literal no trae nada, se reintenta con el artista principal («A, B y C» → «A») y luego con el título sin agregados entre paréntesis (`SearchVariants`), igual que el escritorio.
6. Registrar cada candidata de forma idempotente: `Lyrics` por `(SourceType, Provider, ExternalId)`, `LyricsVersion` por hash y `TrackLyrics` por `(TrackId, LyricsId)`.
7. Si un proveedor falla, la pista no queda marcada como consultada y la respuesta informa `deferred` o `unavailable`.

## Modelo de datos

| Tabla | Propósito | Restricciones |
| --- | --- | --- |
| `Tracks` | Grabación: título, artista, álbum, duración, formas normalizadas, `LyricsCheckedAtUtc`, `MetadataConflictCount` | Índice `(NormalizedArtist, NormalizedTitle)` |
| `TrackSources` | ID externo de la grabación (`youtube` + ID de video) | Única `(Provider, ExternalId)`, FK a `Tracks` |
| `Lyrics` | Identidad lógica de una letra. Solo referencia y metadatos del proveedor | Única `(SourceType, Provider, ExternalId)` cuando hay referencia |
| `LyricsVersions` | Revisión identificable: número, formato, sincronización, hash, estado de verificación | Únicas `(LyricsId, VersionNumber)` y `(LyricsId, ContentHash)` |
| `TrackLyrics` | Asociación grabación-letra con la versión observada | Única `(TrackId, LyricsId)`, FK a `Tracks`, `Lyrics`, `LyricsVersions` |

Decisiones:

- **Dos videos, dos grabaciones.** No se fusionan pistas por título y artista. Las letras sí se comparten: varias pistas pueden apuntar a la misma `Lyrics`.
- **Los metadatos del cliente no se reescriben.** El primer resolve define título y artista de la pista. Los metadatos de `Lyrics` vienen del proveedor y se actualizan desde él.
- **Metadatos sin verificar, daño acotado.** El servidor no puede comprobar que el título enviado corresponde al video, así que un cliente malicioso podría registrar un video con datos falsos. Dos barreras lo contienen: el servidor no entrega candidatas a quien llega con otros metadatos, y el escritorio descarta cualquier respuesta cuyo título o artista no sean los que ve en el reproductor. En ambos casos la app busca directamente en LRCLIB. `MetadataConflictCount` cuenta esos desacuerdos, sin guardar quién consultó ni qué envió, y queda como señal para la moderación de etapas futuras. La corrección de la pista llega con las asociaciones verificadas (etapa 3). Un título traducido por YouTube según el idioma de la interfaz también cuenta como desacuerdo: esa persona sigue con LRCLIB directo.
- **Identificadores exactos.** `ExternalId` usa la intercalación `Latin1_General_100_BIN2` en SQL Server, porque dos videos de YouTube pueden diferir solo en mayúsculas y la intercalación por defecto los confundiría.
- **Una sola instancia.** La caché de búsquedas, el presupuesto de llamadas a LRCLIB y el rate limiting viven en la memoria del proceso. Con más de un proceso, cada uno tendría su propio presupuesto; ver [despliegue](../deployment/voca-api.md).
- **Coincidencia no es verificación.** Toda asociación creada por búsqueda queda `AutomaticMatch` con `MatchMethod = title-artist-search` y la diferencia de duración.
- **Versiones inmutables.** Un hash nuevo crea la versión siguiente; la anterior conserva su `Id`. Si el contenido vuelve a uno conocido, se reutiliza esa versión.
- **Sin revisión inventada.** LRCLIB no expone revisiones. `ExternalRevision` queda vacío y `RevisionStatus` es `ContentHashed` solo cuando se calculó el hash sobre contenido recibido. Un proveedor sin contenido verificable genera una única versión `Unverified`.
- **IDs:** `Guid` versión 7, generados por la aplicación. Fechas en UTC, convertidas explícitamente al leer.
- **Enumeraciones como texto** en la base para que agregar valores no rompa datos.

## Integración con LRCLIB

Condiciones verificadas en `https://lrclib.net/docs` (diciembre de 2026):

- API abierta, sin clave obligatoria. Pide un User-Agent con nombre, versión y un contacto. Ofrece claves opcionales para aplicaciones registradas, con límites más altos; Voca no las usa.
- Límites aproximados por IP: ~45 solicitudes/min sin identificación, ~90/min con User-Agent propio. Pueden cambiar sin aviso.
- Ante un 429 hay que respetar `Retry-After` y sumar hasta 30 % de variación. Ignorarlo puede causar un bloqueo temporal.
- `/api/search` devuelve hasta 20 registros con el contenido. `/api/get/{id}` usa un ID descrito como estable.
- Los registros no tienen campo de revisión ni fecha de modificación. LRCLIB dice conservar las revisiones anteriores, pero la API no las expone.
- La documentación no declara una licencia para el contenido de las letras ni condiciones de redistribución.

Por eso el servidor:

- No guarda ni devuelve el texto. Solo calcula un SHA-256 del contenido recibido para detectar cambios y lo descarta.
- No hace descargas masivas: consulta solo cuando una persona reproduce una pista y la información venció.
- Usa un presupuesto global de 60 llamadas/min (configurable), 2 en paralelo, y una pausa global tras un 429.
- Reintenta una sola vez y solo ante 5xx o fallas de red, nunca ante un 429. Tiene timeout por intento (5 s), total (12 s) y un circuit breaker.
- Valida la respuesta: tamaño máximo, JSON con lista, ID positivo, longitudes, duración en rango. Los registros inválidos se descartan uno a uno; una respuesta que no es una lista cuenta como falla.

El escritorio conserva su cliente de LRCLIB. No se comparte código con el servidor porque cumplen funciones distintas: el escritorio descarga el texto para la persona y el servidor solo registra referencias con controles de tráfico propios.

## Comportamiento sin conexión

| Situación | Resultado |
| --- | --- |
| `"Enabled": false` en `appsettings.json`, `VOCA_CLOUD=off` o sin dirección válida | Igual que la versión 0.2. No hay tráfico hacia Voca Cloud. |
| Voca Cloud caído, lento o con error | Búsqueda directa en LRCLIB. Pausa de 2 min antes de volver a intentarlo. |
| Sin conexión a internet | Se muestran las letras ya vinculadas con su desfase. Las búsquedas informan el error como antes. |
| LRCLIB caído para el servidor | El servidor responde `unavailable` y el escritorio busca directamente. |
