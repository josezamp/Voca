# API de catálogo (v1)

El contrato completo está en OpenAPI: `GET /openapi/v1.json`. Todas las respuestas son JSON con propiedades en camelCase y enumeraciones como texto. Los errores usan Problem Details (`application/problem+json`) con `traceId` y sin detalles internos.

No hay autenticación en esta etapa. Ningún endpoint devuelve el texto de letras externas.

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

Cuerpo máximo: 8 KB (413). Límite: 30 solicitudes por minuto por IP (429 con `Retry-After`).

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
      "association": { "status": "automaticMatch", "matchMethod": "title-artist-search", "durationDifferenceMs": 0 }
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

Las candidatas se ordenan: verificadas, sincronizadas, menor diferencia de duración, más antiguas.

El endpoint no permite registrar letras, cambiar metadatos existentes ni publicar contenido. Repetir la misma solicitud no crea duplicados.

Errores: 400 (JSON malformado o validación, con `errors` por campo), 413, 429, 503 (timeout de la solicitud), 500.

## GET /api/v1/tracks/{trackId}/lyrics

Candidatas guardadas de una grabación, con el mismo formato de `candidates`. No consulta a proveedores. 404 si la pista no existe. Límite: 120 por minuto por IP.

```json
{ "trackId": "0193a6c4-…", "candidates": [ … ] }
```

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
