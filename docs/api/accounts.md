# API de cuentas (v1)

El contrato completo está en OpenAPI: `GET /openapi/v1.json`. JSON en camelCase; los errores usan Problem Details con `traceId`. Los errores de validación traen `errors` por campo.

La cuenta es opcional. Los endpoints del catálogo ([catalog.md](catalog.md)) siguen siendo anónimos.

## Autenticación

Voca.Api es un servidor OpenID Connect (OpenIddict). El documento de descubrimiento está en `GET /.well-known/openid-configuration`.

| | |
| --- | --- |
| Flujo | Código de autorización con PKCE (`S256`, obligatorio). No se admiten el flujo implícito ni el de contraseña |
| Cliente | `voca-desktop`, público, sin secreto |
| Redirección | `http://127.0.0.1:<puerto>/callback`, con cualquier puerto |
| Alcances | `openid profile offline_access` |
| Endpoints | `GET /connect/authorize`, `POST /connect/token`, `POST /connect/revoke` |
| Token de acceso | 15 minutos, audiencia `voca-api`. Se envía como `Authorization: Bearer <token>` |
| Token de renovación | Un solo uso: cada renovación entrega uno nuevo. Vence a los 30 días sin uso; la sesión completa, a los 90 |

- `/connect/authorize` muestra `/account/login` si hace falta. La contraseña se escribe solo en esa página. Al emitirse el código, la cookie del navegador se elimina: iniciar sesión otra vez vuelve a pedir las credenciales.
- Canjear dos veces un código o reutilizar un token de renovación ya canjeado (pasados 30 segundos de margen) revoca la sesión completa.
- `POST /connect/revoke` con el token de renovación cierra esa sesión: sus tokens de acceso dejan de servir de inmediato.
- Cada solicitud personal verifica la vigencia del token y la sesión, la cuenta activa y verificada, la fecha de aceptación y la versión de los términos en la cuenta y en el token (`voca_terms_version`). La versión no se incluye en el ID token ni en el perfil público.
- Si faltan la aceptación o su fecha, o cambió la versión, el navegador pasa por `/account/terms` después de autenticar las credenciales. Al aceptar se retoma la autorización con el mismo PKCE y `state`. Cancelar cierra la sesión temporal sin emitir código. No hace falta reaceptar para usar `/account/delete` con contraseña.
- Un código o token de renovación de otra versión devuelve `invalid_grant`. Un token de acceso desactualizado no habilita operaciones personales (401). Volvé a iniciar sesión en el navegador. La revocación sigue disponible.
- El token lleva `sub` (identificador de la cuenta), `preferred_username`, `name` y los roles. No lleva el correo.

## Páginas web

Las acciones que piden una contraseña o llegan desde un correo se hacen en páginas de la API, en el navegador:

`/account/login`, `/account/register`, `/account/terms`, `/account/confirm-email`, `/account/resend-confirmation`, `/account/forgot-password`, `/account/reset-password`, `/account/change-password`, `/account/delete`.

Los enlaces de los correos no cambian nada al abrirse: la página pide apretar un botón, así los antivirus y vistas previas que visitan enlaces no confirman ni consumen nada. Las páginas se sirven sin caché, sin `Referer` y sin scripts.

## Reglas

| Dato | Regla |
| --- | --- |
| `username` | 3 a 24 caracteres: letras ASCII, dígitos y `_`. Único sin distinguir mayúsculas. No cambia. No se aceptan nombres reservados (`admin`, `administrator`, `support`, `system`, `voca`) ni variantes que los imiten |
| `email` | Obligatorio y único. Nunca es público |
| `password` | Mínimo 15 caracteres, máximo 128. Sin reglas de composición |
| `displayName` | Opcional, hasta 50 caracteres. Se puede cambiar |

## Endpoints públicos

Límite: 6 solicitudes por minuto por IP (429 con `Retry-After`).

### POST /api/v1/accounts/register

```json
{ "username": "lucia_m", "email": "lucia@example.com", "password": "…", "confirmPassword": "…", "acceptTerms": true, "termsVersion": "test-1" }
```

| Respuesta | Significado |
| --- | --- |
| 202 | Datos válidos. Si el correo ya tenía cuenta, la respuesta es la misma y esa persona recibe un aviso en lugar de un enlace |
| 400 | Datos inválidos, con `errors` por campo. Un nombre de usuario en uso se informa aquí: los nombres son públicos |
| 503 | El registro no está habilitado (interruptor cerrado, correo ausente, configuración legal inválida o inicialización incompleta) |

El ejemplo usa una versión ficticia. El cliente debe mostrar los términos de la versión vigente y el aviso de privacidad por separado. Enviar `acceptTerms: true` solo tras una elección explícita y `termsVersion` con la versión mostrada, respetando mayúsculas. Si falta o cambió la versión se responde 400 y hay que volver a presentar el documento. El servidor guarda la versión configurada y su propia fecha UTC. La aceptación contractual no otorga permisos de privacidad.

La cuenta queda pendiente hasta confirmar el correo. Una cuenta nunca confirmada cuyo enlace venció libera su nombre y su correo.

### POST /api/v1/accounts/resend-confirmation y /forgot-password

```json
{ "email": "lucia@example.com" }
```

Siempre 202 con el mismo mensaje, exista o no la cuenta. Hay una espera mínima entre correos del mismo tipo a una misma cuenta.

### POST /api/v1/accounts/reset-password

```json
{ "userId": "…", "token": "…", "password": "…", "confirmPassword": "…" }
```

`userId` y `token` vienen del enlace del correo (30 minutos, un solo uso). 204 si se cambió; 400 si el enlace no es válido o la contraseña no cumple las reglas. Cambiar la contraseña así cierra todas las sesiones y envía un aviso por correo.

## Endpoints autenticados

Requieren `Authorization: Bearer`. La identidad sale siempre del token validado, nunca del cuerpo. Sin token válido: 401.

| Endpoint | Cuerpo | Respuesta |
| --- | --- | --- |
| `GET /api/v1/accounts/me` | — | 200 con el perfil personal |
| `PATCH /api/v1/accounts/me` | `{ "displayName": "Lucía" }` (`null` o vacío lo quita) | 200 con el perfil, o 400 |
| `POST /api/v1/accounts/me/change-password` | `{ "currentPassword", "newPassword", "confirmPassword" }` | 204, o 400. Cierra las demás sesiones y conserva la actual |
| `POST /api/v1/accounts/me/revoke-sessions` | — | 204. Cierra todas las sesiones, incluida la actual |
| `DELETE /api/v1/accounts/me` | `{ "currentPassword" }` | 204, o 400. Elimina la cuenta y sus sesiones |

Perfil personal:

```json
{
  "id": "0193a6c4-…",
  "username": "lucia_m",
  "displayName": "Lucía",
  "email": "lucia@example.com",
  "emailConfirmed": true,
  "createdAtUtc": "2026-03-05T15:00:00Z",
  "updatedAtUtc": "2026-03-05T15:00:00Z",
  "roles": ["User"]
}
```

## GET /api/v1/users/{username}

Perfil público, sin autenticación. Solo cuentas con el correo verificado y activas; si no, 404.

```json
{ "id": "0193a6c4-…", "username": "lucia_m", "displayName": "Lucía" }
```

No expone correo, fechas, roles, estadísticas ni actividad.
