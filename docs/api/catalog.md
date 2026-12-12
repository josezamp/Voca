# API de catálogo (v1)

El contrato completo está en OpenAPI: `GET /openapi/v1.json`. Todas las respuestas son JSON con propiedades en camelCase y enumeraciones como texto. Los errores usan Problem Details (`application/problem+json`) con `traceId` y sin detalles internos.

Los endpoints del catálogo son anónimos: no requieren cuenta. Los de cuentas están en [accounts.md](accounts.md) y los de valoraciones, reportes y moderación en [ratings.md](ratings.md). Ningún endpoint devuelve el texto de letras externas.

## POST /api/v1/catalog/resolve

Resuelve una grabación por su identificador externo y devuelve las letras candidatas.

```json
{
  "provider": "youtube",
  "externalId": "dQw4w9WgXcQ",
  "title": "Song title",
  "artist": "Artist name",
  "album": "Opcional",
  "durationMs": 215000
}
```

| Campo | Regla |
| --- | --- |
| `provider` | Obligatorio. Hoy solo `youtube`. |
| `externalId` | Obligatorio. Para `youtube`, 11 caracteres `A-Z a-z 0-9 - _`. |
| `title` | Obligatorio. Se quitan caracteres de control y espacios repetidos. Máximo 300. |
| `artist`, `album` | Opcionales. Máximo 300. |
| `durationMs` | Opcional. Entre 1 y 86 400 000. |

Cuerpo máximo: 8 KB (413). Límite: 30 solicitudes por minuto por IP (429 con `Retry-After`). La IP es la de la conexión, salvo que venga de un proxy configurado en `ApiLimits:TrustedProxies`.

Respuesta 200:

```json
{
  "track": {
    "id": "0193a6c4-…",
    "title": "Song title",
    "artist": "Artist name",
    "album": null,
    "durationMs": 215000,
    "sources": [{ "provider": "youtube", "externalId": "dQw4w9WgXcQ" }]
  },
  "lyricsLookup": "fresh",
  "candidates": [
    {
      "lyricsId": "0193a6c4-…",
      "versionId": "0193a6c4-…",
      "versionNumber": 1,
      "sourceType": "external",
      "provider": "lrclib",
      "externalId": "123456",
      "format": "lrc",
      "isSynchronized": true,
      "revisionStatus": "contentHashed",
      "title": "Song title",
      "artist": "Artist name",
      "album": "Album",
      "durationMs": 215000,
      "association": { "status": "automaticMatch", "matchMethod": "title-artist-search", "durationDifferenceMs": 0 },
      "trackLyricsId": "0193a6c4-…",
      "contentHash": "sha256:9f2c…",
      "rating": { "average": 4.8, "count": 128, "score": 4.7511, "recommended": true }
    }
  ]
}
```

`lyricsLookup`:

| Valor | Significado |
| --- | --- |
| `fresh` | Se consultó a los proveedores en esta solicitud. |
| `cached` | La consulta anterior sigue vigente. No hubo llamadas externas. |
| `deferred` | Se pospuso por el presupuesto de llamadas o un 429 del proveedor. Las candidatas pueden estar incompletas. |
| `unavailable` | El proveedor falló, tardó demasiado o respondió algo inválido. |
| `disabled` | No hay proveedores habilitados. |
| `metadataMismatch` | El título o el artista enviados no coinciden con los registrados para ese identificador. `candidates` llega vacío y no hubo llamadas externas. |

Campos de Voca Ratings en cada candidata (los clientes anteriores los ignoran):

| Campo | Significado |
| --- | --- |
| `trackLyricsId` | Asociación entre esta letra y esta grabación. Junto con `versionId` identifica qué se valora. |
| `contentHash` | Hash del contenido de la versión, o `null` si no es verificable. Un cliente solo puede valorar si el contenido que descargó tiene este mismo hash. |
| `rating.average` | Promedio real de estrellas, o `null` sin valoraciones. |
| `rating.count` | Cantidad de valoraciones de la versión asociada hoy. |
| `rating.score` | Promedio bayesiano usado para ordenar. No es para mostrar. |
| `rating.recommended` | A lo sumo una por grabación. Ver [ratings.md](ratings.md#ranking-y-recomendada). |

La respuesta es la misma para todos: no incluye el voto de quien consulta. `association.status` pasa a `verified` cuando una persona con rol de moderación revisó esa versión para esa grabación.

Las candidatas se ordenan: verificadas, sincronizadas, de duración compatible con la grabación (±2 s), mayor `rating.score`, menor diferencia de duración, más antiguas. Sin valoraciones todas tienen el mismo `score` y el orden es el que había antes de Voca Ratings.

`track` siempre trae el título y el artista registrados por la primera resolución de ese identificador. La comparación ignora mayúsculas, diacríticos y signos, y un artista vacío en cualquiera de los dos lados no cuenta como diferencia. El cliente debe tratar `metadataMismatch` como «sin respuesta útil» y usar su propio proveedor.

El endpoint no permite registrar letras, cambiar metadatos existentes ni publicar contenido. Repetir la misma solicitud no crea duplicados.

Errores: 400 (JSON malformado o validación, con `errors` por campo), 413, 429, 503 (timeout de la solicitud), 500.

## GET /api/v1/tracks/{trackId}/lyrics

Candidatas guardadas de una grabación, con el mismo formato de `candidates`. No consulta a proveedores. 404 si la pista no existe. Límite: 120 por minuto por IP.

```json
{ "trackId": "0193a6c4-…", "candidates": [ … ] }
```

## POST /api/v1/tracks/{trackId}/lyrics/refresh

Requiere cuenta (`Authorization: Bearer`). Pide al servidor que vuelva a consultar a los proveedores las letras de una grabación, para cuando la letra que descargó el cliente ya no coincide con la versión registrada. No lleva cuerpo: el servidor no acepta texto ni hashes del cliente para crear versiones.

```json
{ "trackId": "0193a6c4-…", "lyricsLookup": "fresh", "candidates": [ … ] }
```

Si la pista se revisó hace menos de `Catalog:ManualRefreshMinutes` (60) responde `cached` sin llamadas externas. Respeta el presupuesto de llamadas al proveedor. Límite: 10 por hora por cuenta. Errores: 401, 404, 429.

## GET /api/v1/lyrics/{lyricsId}

Metadatos de una letra y todas sus versiones. 404 si no existe.

```json
{
  "id": "0193a6c4-…",
  "sourceType": "external",
  "provider": "lrclib",
  "externalId": "123456",
  "title": "Song title",
  "artist": "Artist name",
  "album": "Album",
  "durationMs": 215000,
  "createdAtUtc": "2026-12-11T20:00:00Z",
  "updatedAtUtc": "2026-12-11T20:00:00Z",
  "versions": [
    {
      "id": "0193a6c4-…",
      "versionNumber": 1,
      "format": "lrc",
      "language": null,
      "isSynchronized": true,
      "revisionStatus": "contentHashed",
      "contentHash": "sha256:…",
      "externalRevision": null,
      "createdAtUtc": "2026-12-11T20:00:00Z",
      "lastSeenAtUtc": "2026-12-11T20:00:00Z"
    }
  ]
}
```

`contentHash` es el SHA-256 del contenido que entregó el proveedor, con finales de línea unificados y sin espacios finales. Permite comparar versiones, no reconstruir la letra.

## GET /health

`200 Healthy` o `503 Unhealthy` en texto plano. Incluye la conexión a la base. No expone nombres de servidores ni mensajes de error. Sin límite de solicitudes.
