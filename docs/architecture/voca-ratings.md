# Voca Ratings

Etapa 3: valoraciones de letras, ranking de candidatas, asociaciones verificadas y reportes de problemas. Se apoya en el catálogo de [Voca Cloud](voca-cloud.md) y en las cuentas de [Voca Accounts](voca-accounts.md). Contrato: [docs/api/ratings.md](../api/ratings.md).

Estado: implementada en el código. Las pruebas automáticas de esta etapa están escritas para la API y todavía no se ejecutaron; las del escritorio no están escritas.

## Qué no cambia

- Voca funciona sin cuenta, sin conexión y con Voca Cloud desactivado. Una letra guardada se muestra sin consultar nada.
- La reproducción no espera ni depende de las valoraciones.
- Las valoraciones se leen sin cuenta. Solo valorar y reportar la requieren.
- El escritorio nunca envía el texto de una letra, ni un archivo vinculado a mano.
- Voca no pide valoraciones por su cuenta: las dos acciones están en el menú.

## Qué se valora

Una valoración pertenece a tres cosas:

| Parte | Por qué |
| --- | --- |
| Cuenta (`VocaUser.Id`) | Una valoración por persona. |
| Asociación (`TrackLyrics.Id`) | La misma letra puede estar bien sincronizada para una grabación y mal para otra. |
| Versión (`LyricsVersion.Id`) | El contenido de una letra puede cambiar en el proveedor. |

El identificador de LRCLIB solo no alcanza: no dice para qué grabación ni qué contenido.

Reglas del servidor (`RatingService`):

- La versión debe pertenecer a la letra de la asociación. Si no, 404.
- Solo se crea o modifica una valoración sobre la versión asociada hoy. Si la asociación ya apunta a otra, 409: el voto no se traslada.
- La versión debe tener un hash verificable y el cliente debe enviar ese mismo hash. El servidor compara; nunca guarda el hash del cliente ni crea versiones con él.
- La cuenta sale del token. Ningún endpoint acepta un identificador de usuario.

## Modelo de datos

Migración `Ratings`. Solo agrega: dos tablas y dos columnas opcionales.

| Tabla | Contenido |
| --- | --- |
| `LyricsRatings` | `Id` (GUID v7), `UserId`, `TrackLyricsId`, `LyricsVersionId`, `Stars`, `CreatedAtUtc`, `UpdatedAtUtc` |
| `LyricsReports` | `Id`, `UserId` (opcional), `TrackLyricsId`, `LyricsVersionId`, `Category`, `Description` (hasta 500), `Status`, `CreatedAtUtc` |
| `TrackLyrics` | Columnas nuevas `VerifiedByUserId` y `VerifiedAtUtc` |

Restricciones:

- `LyricsRatings`: índice único (`UserId`, `TrackLyricsId`, `LyricsVersionId`) y `CHECK (Stars BETWEEN 1 AND 5)`. Índice (`TrackLyricsId`, `LyricsVersionId`, `Stars`) para los promedios y la distribución.
- `LyricsReports`: índice único (`UserId`, `TrackLyricsId`, `LyricsVersionId`, `Category`) para reportes con autor, e índice (`Status`, `CreatedAtUtc`) para la lectura de moderación.
- Dos solicitudes simultáneas de la misma cuenta chocan en el índice único: el servicio relee y aplica el valor sobre la fila que quedó.

Borrado en cascada. SQL Server no admite dos caminos de cascada hacia la misma tabla, así que cada relación tiene un solo camino:

| Relación | Al borrar el principal |
| --- | --- |
| `LyricsRatings.UserId` → `Users` | Cascada |
| `LyricsRatings.TrackLyricsId` → `TrackLyrics` | Cascada |
| `LyricsRatings.LyricsVersionId` → `LyricsVersions` | Sin acción |
| `LyricsReports.UserId` → `Users` | `SET NULL` |
| `LyricsReports.TrackLyricsId` → `TrackLyrics` | Cascada |
| `LyricsReports.LyricsVersionId` → `LyricsVersions` | Sin acción |
| `TrackLyrics.VerifiedByUserId` → `Users` | Sin acción |

Los promedios, la cantidad y la distribución se calculan con consultas agrupadas. No hay tablas de estadísticas ni caché externa.

## Eliminación de la cuenta

`AccountService.DeleteAsync` hace todo en una transacción:

1. Borra las valoraciones de la cuenta. Los promedios las dejan de contar en la consulta siguiente.
2. Deja sus reportes sin autor y sin descripción. Queda la categoría.
3. Quita su identificador de las asociaciones que verificó. Siguen verificadas, con su fecha.
4. Borra el usuario.

No se borran pistas, letras, versiones ni asociaciones. Las cascadas de la base cubren el caso de un usuario borrado por otro camino, salvo `VerifiedByUserId`, que no tiene acción: borrar a mano un usuario que verificó algo exige limpiar antes esa columna.

## Ranking

`RatingRanking` calcula el promedio bayesiano y decide la recomendada. La fórmula y las condiciones están en [docs/api/ratings.md](../api/ratings.md#ranking-y-recomendada); los parámetros, en la sección `Ratings` de la configuración.

`CatalogQueries.GetCandidatesAsync` arma las candidatas de una grabación con dos consultas: las asociaciones, y una agrupada con la cantidad y la suma de estrellas de la versión asociada hoy de cada una. No hay una consulta por candidata. La respuesta es igual para todos y no incluye el voto de quien pregunta.

Orden: verificadas, sincronizadas, duración compatible, puntuación bayesiana, diferencia de duración, antigüedad, identificador. Sin valoraciones, todas tienen la misma puntuación y el orden es el anterior a esta etapa.

La elección automática del escritorio (`AutoMatch`: título, artista y duración a ±2 s) no usa las estrellas. Tampoco se reemplaza una letra ya guardada porque otra tenga mejor puntuación.

## Cambios de versión y verificación

Cuando `CatalogService` detecta contenido nuevo para una letra, cambia `TrackLyrics.LyricsVersionId` en una sola sentencia que además vuelve el estado a `AutomaticMatch` y borra quién y cuándo verificó. Las valoraciones no se mueven: siguen ligadas a la versión anterior y dejan de contar en el catálogo.

La verificación la hace una persona con rol `Moderator` o `Administrator`, indicando la versión que revisó. La actualización lleva esa versión como condición: si el catálogo la cambió en el medio, no verifica nada. Las estrellas nunca promueven una asociación. No hay panel de administración.

## Reportes

Entidad aparte de las valoraciones. Un reporte no cambia la puntuación, no oculta la letra y no sanciona a nadie. Lo crea una cuenta y lo lee la moderación por la API. Repetir la misma categoría para la misma versión y asociación devuelve el reporte existente. No hay todavía cierre de reportes ni acciones automáticas.

## Seguridad

- Escrituras con `VocaAuth.UserPolicy` y `AccountService.FindActiveAsync`: cuenta activa, con correo verificado, consultada en la base en cada solicitud.
- Moderación con `VocaAuth.ModeratorPolicy` y, además, el rol comprobado en la base: quitar un rol surte efecto aunque el token siga vigente.
- Límites por cuenta para valorar, reportar y pedir actualizaciones. En esas rutas, OpenIddict inicializa el contexto antes de que `UseRateLimitIdentity` valide el token y seleccione el cupo por cuenta o, sin token válido, por IP. La autorización se comprueba a continuación. Las demás rutas aplican el cupo por IP antes de autenticar, incluso si OpenIddict rechaza la petición a `/connect/token`.
- CORS sin cambios: `PUT` y `DELETE` no se habilitaron para orígenes web.
- Los [logs de Voca.Api](logging-data-minimization.md) omiten votos, reportes y verificaciones, incluidos los identificadores de cuenta, asociación y versión. Los datos necesarios para estas operaciones siguen en la base.

## Escritorio

### Identidad de la letra guardada

`shared/ContentHash.cs` se compila tal cual en Voca.Api y en Voca Desktop. El servidor lo aplica a lo que recibe del proveedor y el escritorio a lo que descarga.

Al guardar una letra descargada, `LocalLyrics.SelectResult` calcula el hash del contenido original, antes de agregarle la línea `[voca-lrclib-id:N]`, y escribe junto al `.lrc` un archivo `<video>.json`:

```json
{
  "schemaVersion": 1,
  "source": "lrclib",
  "externalId": "123456",
  "trackId": "0193a6c4-…",
  "trackLyricsId": "0193a6c4-…",
  "lyricsId": "0193a6c4-…",
  "versionId": "0193a6c4-…",
  "contentHash": "sha256:9f2c…"
}
```

Los identificadores de Voca Cloud se guardan solo si la candidata vino del catálogo y su hash es igual al del contenido descargado. El desfase personal sigue en su archivo `.offset` y no participa del hash.

`LocalLyrics.DescribeOrigin` lee ese archivo sin consultar ningún servicio y clasifica la letra:

| Origen | Cuándo | Valoraciones |
| --- | --- | --- |
| Identificada | Los metadatos existen y su hash es el del `.lrc` actual. | Sí |
| Sin identificar | El `.lrc` tiene la línea de LRCLIB, pero faltan los metadatos, están dañados o no describen el contenido actual. | Después de «Identificar versión» |
| Archivo local | Vinculado a mano, o sin línea de LRCLIB. | No |

Metadatos faltantes o dañados nunca impiden mostrar la letra. Vincular un `.lrc` borra los metadatos anteriores. Una línea `[voca-lrclib-id:N]` dentro de un archivo importado no prueba nada por sí sola: solo vale si el hash del contenido coincide con el del catálogo.

### Resolver la identidad

Todo ocurre a pedido, desde la ventana de valoración. No hay consultas extra por reproducción.

- **Identificar versión**: resuelve el tema en el catálogo, busca la candidata con el mismo identificador de LRCLIB y compara hashes. Si coinciden, guarda los metadatos.
- **Actualizar letra**: aparece cuando el contenido guardado no es el de la versión asociada, o cuando el servidor responde 409. Vuelve a descargar la letra de LRCLIB y la reemplaza solo si su hash es el de la versión registrada. Si el catálogo quedó atrás y hay sesión, pide `POST /tracks/{trackId}/lyrics/refresh`: el servidor consulta al proveedor con su propio presupuesto. Si aun así no coinciden, no cambia nada y lo dice.

### Cliente

`VocaRatingsClient` (`desktop/VocaRatings.cs`) usa el cliente HTTP de la cuenta, que apunta solo a Voca.Api. El token se agrega por solicitud y sale de `AccountSession.GetAccessTokenAsync`, que lo renueva si hace falta. Las consultas públicas van sin token.

| Situación | Resultado |
| --- | --- |
| Invitado | No se envía nada. La ventana ofrece iniciar sesión. |
| Sesión vencida o rechazada (401) | `SignedOut`. Se vuelve a consultar el perfil para que el estado de la cuenta se actualice. |
| Servidor caído o sin red | `Unavailable`. No hay cola: se informa que no se guardó. |
| 409 | `Conflict`, con el motivo. La ventana ofrece actualizar la letra. |
| 429 | `RateLimited`. |
| La cuenta cambió durante la operación | El resultado se descarta. |
| Cancelación | No se informa ningún resultado. |

Una valoración se muestra como guardada solo cuando el servidor respondió con las estrellas guardadas.

### Interfaz

- **Buscar letra** agrega una línea por versión: `LRCLIB · ★ 4,8 (128) · Recomendada`, `LRCLIB · Sin valoraciones` o, para resultados directos de LRCLIB con Voca Cloud activo, `LRCLIB · Valoraciones no disponibles`. La versión guardada dice «En uso». Con Voca Cloud desactivado solo se ve el proveedor.
- El menú del logo suma **Valorar letra actual** y **Reportar un problema**, habilitados cuando hay una letra en uso. Sin Voca Cloud no aparecen.
- `RatingWindow` es una ventana chica, no modal, con el estilo de Mi cuenta. Muestra el promedio público, cinco estrellas y «Quitar valoración», o la lista de problemas con un texto opcional. Se cierra sola al cambiar de tema o de letra.
- No hay estrellas sobre la letra flotante y el modo solo letra no cambia.

## Límites conocidos

- Valorar requiere una cuenta, y el registro público sigue cerrado (ver [ROADMAP.md](../../ROADMAP.md)).
- Las letras descargadas antes de esta etapa no tienen metadatos: hay que identificarlas a mano una vez, desde la ventana de valoración.
- Los límites por cuenta viven en la memoria del proceso, como los demás.
- No hay cierre de reportes ni panel de moderación.
