# API de valoraciones (v1)

Valoraciones, reportes y moderación de Voca Ratings. El contrato completo está en OpenAPI (`GET /openapi/v1.json`). Mismas convenciones que el [catálogo](catalog.md): JSON en camelCase, enumeraciones como texto y errores en Problem Details.

Una valoración pertenece a una cuenta, una asociación (`trackLyricsId`) y una versión (`versionId`). Los dos identificadores vienen en cada candidata del catálogo. La ruta base de este documento es:

```
/api/v1/track-lyrics/{associationId}/versions/{versionId}
```

Responde 404 si la asociación no existe o si la versión no pertenece a la letra de esa asociación.

| Endpoint | Cuenta | Límite |
| --- | --- | --- |
| `GET …/ratings` | No | 120 por minuto por IP |
| `GET …/ratings/me` | Sí | 120 por minuto por IP |
| `PUT …/ratings/me` | Sí | 30 escrituras por minuto por cuenta |
| `DELETE …/ratings/me` | Sí | El mismo cupo que `PUT` |
| `POST …/reports` | Sí | 10 por hora por cuenta |
| `PUT`/`DELETE /api/v1/moderation/track-lyrics/{associationId}/verification` | Rol de moderación | 120 por minuto por IP |
| `GET /api/v1/moderation/reports` | Rol de moderación | 120 por minuto por IP |

«Cuenta» significa `Authorization: Bearer <access token>` de una cuenta activa con el correo verificado (ver [accounts.md](accounts.md)). La cuenta sale siempre del token: ningún endpoint acepta un identificador de usuario, y si el cuerpo trae uno se ignora. Sin token, con un token inválido, o si la cuenta fue suspendida, eliminada o no verificó su correo, la respuesta es 401.

Los límites por cuenta no se renuevan al cambiar de red, y dos cuentas en la misma red no comparten cupo. Una solicitud sin token válido a esos endpoints cuenta contra el cupo de su IP.

## GET …/ratings

Público. Devuelve el resumen de una versión para una grabación, sin votos individuales.

```json
{
  "trackLyricsId": "0193a6c4-…",
  "versionId": "0193a6c4-…",
  "isCurrentVersion": true,
  "average": 4.8,
  "count": 128,
  "distribution": [1, 2, 5, 20, 100],
  "score": 4.7511,
  "recommended": true
}
```

| Campo | Significado |
| --- | --- |
| `isCurrentVersion` | `false` si la asociación ya apunta a otra versión. Sus valoraciones se conservan pero ya no se pueden modificar. |
| `average` | Promedio real, o `null` sin valoraciones. |
| `distribution` | Cinco posiciones: cantidad de votos de 1 a 5 estrellas. |
| `score` | Promedio bayesiano. Sirve para ordenar, no para mostrar. |
| `recommended` | Igual que en el catálogo. Siempre `false` para una versión que no es la actual. |

## GET …/ratings/me

```json
{ "stars": 4, "createdAtUtc": "2026-12-12T18:00:00Z", "updatedAtUtc": "2026-12-12T18:05:00Z" }
```

Los tres campos son `null` si la cuenta todavía no valoró esa versión.

## PUT …/ratings/me

Crea o modifica la valoración de la cuenta. Idempotente: repetir la misma solicitud no duplica ni cambia fechas.

```json
{ "stars": 5, "contentHash": "sha256:9f2c…" }
```

| Campo | Regla |
| --- | --- |
| `stars` | Entero de 1 a 5: Incorrecta, Necesita muchas correcciones, Aceptable, Buena, Excelente. |
| `contentHash` | Hash del contenido que tiene el cliente: `sha256:` y 64 dígitos hexadecimales en minúscula. |

El servidor compara `contentHash` con el hash que él mismo registró para esa versión. Nunca lo guarda ni lo usa para crear versiones. Responde 200 con el mismo cuerpo que `GET …/ratings/me`.

409 con un campo `reason`:

| `reason` | Qué pasó | Qué hace el cliente |
| --- | --- | --- |
| `outdatedVersion` | La asociación ya apunta a otra versión. El voto no se traslada. | Actualizar la letra y valorar la versión nueva. |
| `contentMismatch` | El contenido del cliente no es el de la versión registrada. | Volver a descargar la letra. |
| `unidentifiableVersion` | La versión no tiene un hash verificable. | No ofrecer valoraciones. |

Otros errores: 400 (con `errors` por campo), 401, 404, 429.

## DELETE …/ratings/me

Quita la valoración de la cuenta. 204 aunque no hubiera ninguna. Se puede quitar la valoración de una versión anterior.

## POST …/reports

Reporta un problema en una versión para una grabación. Los reportes no son públicos, no cambian la puntuación y no ocultan la letra.

```json
{ "category": "syncLate", "description": "Opcional, hasta 500 caracteres" }
```

| `category` | Significado |
| --- | --- |
| `wrongLyrics` | Letra incorrecta |
| `syncEarly` | Sincronización adelantada |
| `syncLate` | Sincronización atrasada |
| `incomplete` | Letra incompleta |
| `wrongRecording` | Grabación incorrecta |
| `other` | Otro |

201 con `{ "id", "category", "status": "open", "createdAtUtc" }`. Si esa cuenta ya había enviado la misma categoría para esa versión y asociación, responde 200 con el reporte existente y no crea otro. Errores: 400, 401, 404, 429.

## Moderación

Requieren una cuenta que hoy tenga el rol `Moderator` o `Administrator`. El rol se comprueba en la base en cada solicitud: si se lo quitaron, responde 403 aunque el token todavía lo declare. Sin sesión, 401. Cómo asignar el primer rol: [despliegue](../deployment/voca-api.md#voca-ratings).

### PUT /api/v1/moderation/track-lyrics/{associationId}/verification

```json
{ "versionId": "0193a6c4-…" }
```

Marca como verificada la versión actualmente asociada. `versionId` es la versión que la persona revisó: si la asociación ya apunta a otra, responde 409 y no verifica nada. Queda registrado quién verificó y cuándo. Respuesta 200:

```json
{ "trackLyricsId": "0193a6c4-…", "versionId": "0193a6c4-…", "status": "verified", "verifiedAtUtc": "2026-12-12T18:00:00Z" }
```

Cuando el proveedor publica una versión nueva de esa letra, la asociación vuelve a `automaticMatch`: la verificación no se hereda. Las estrellas nunca verifican una asociación.

### DELETE /api/v1/moderation/track-lyrics/{associationId}/verification

Retira la verificación. 200 con el estado resultante; 404 si la asociación no existe.

### GET /api/v1/moderation/reports

`status` filtra por `open` (predeterminado) o `closed`; `take` admite de 1 a 100 (predeterminado 50). Del más reciente al más antiguo.

```json
{
  "reports": [
    {
      "id": "0193a6c4-…", "trackId": "0193a6c4-…", "trackLyricsId": "0193a6c4-…", "versionId": "0193a6c4-…",
      "isCurrentVersion": true, "category": "syncLate", "description": "Llega tarde en el estribillo",
      "status": "open", "createdAtUtc": "2026-12-12T18:00:00Z", "reporterId": "0193a6c4-…"
    }
  ]
}
```

`reporterId` y `description` son `null` si la cuenta que reportó fue eliminada. Todavía no hay un endpoint para cerrar reportes.

## Ranking y «Recomendada»

```
score = (n × R + m × C) / (n + m)
```

`n` es la cantidad de valoraciones de la versión asociada hoy, `R` su promedio, `C` el promedio de referencia (`Ratings:PriorMean`, 3,5) y `m` su peso (`Ratings:PriorWeight`, 5). Con pocos votos el `score` queda cerca de `C`: un único voto de 5 estrellas da 3,75 y cien votos con 4,7 de promedio dan 4,64.

Una candidata se marca `recommended` solo si cumple todo esto:

- Está verificada, o es sincronizada y su duración difiere de la grabación en 2 s o menos.
- Su versión tiene un hash verificable.
- Tiene al menos `Ratings:MinimumRecommendationVotes` (5) valoraciones.
- Su promedio real es de al menos `Ratings:MinimumRecommendationAverage` (4,0).
- Es la de mayor `score` entre las que cumplen lo anterior. Los empates se resuelven por cantidad de votos y después por el orden estable del catálogo.

Hay a lo sumo una recomendada por grabación. Es una sugerencia para mostrar: no cambia la elección automática del escritorio ni reemplaza una letra ya guardada.
