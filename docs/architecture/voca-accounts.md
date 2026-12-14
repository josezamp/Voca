# Arquitectura de Voca Accounts

Etapa 2 de Voca: una identidad opcional. Voca sigue siendo gratuita y funciona sin cuenta, sin conexión y con la sesión vencida; la autenticación nunca interviene en la reproducción ni en las letras. Contratos en [docs/api/accounts.md](../api/accounts.md), despliegue en [docs/deployment/voca-api.md](../deployment/voca-api.md), datos guardados en [docs/privacy.md](../privacy.md).

## Piezas

| Pieza | Dónde | Qué hace |
| --- | --- | --- |
| Usuarios, contraseñas, bloqueo, tokens de correo | ASP.NET Core Identity (`VocaUser`, `server/Domain/Accounts.cs`) | Hash de contraseñas, verificación de correo, recuperación |
| Servidor OpenID Connect | OpenIddict (`server/Infrastructure/Authentication/VocaAuth.cs`, `server/Features/Identity/ConnectEndpoints.cs`) | Código de autorización con PKCE, tokens, renovación, revocación, validación |
| Reglas de la cuenta | `server/Features/Accounts/AccountService.cs` | Registro, nombres de usuario, perfil, sesiones, eliminación |
| API REST | `server/Features/Accounts/AccountEndpoints.cs` | `/api/v1/accounts/*`, `/api/v1/users/{username}` |
| Páginas web | `server/Pages/Account`, `server/Features/Identity/AccountPages.cs` | Acceso, registro, confirmación, recuperación, cambio de contraseña, eliminación |
| Correo | `server/Infrastructure/Email/Email.cs` | `IAccountEmailSender` y las plantillas |
| Sesión en el escritorio | `desktop/Account.cs`, `desktop/AccountStore.cs` | Inicio, restauración, renovación, perfil, cierre |
| Interfaz | `desktop/LyricsWindow.xaml.cs` (`BuildMenu`), `desktop/AccountWindow.xaml` | Grupo de cuenta en el menú del logo y ventana «Mi cuenta» |

Todo vive dentro de Voca.Api y de la misma base. Identity y OpenIddict usan sus tablas nativas (`Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`, `OpenIddict*`); no hay entidades duplicadas. La migración `Accounts` solo crea esas tablas.

Ni la criptografía ni el protocolo están hechos a mano: los resuelven Identity, OpenIddict y, en el escritorio, `Duende.IdentityModel.OidcClient`. La extensión del navegador no participa: no recibe contraseñas ni tokens y no cambió.

## Modelo

`VocaUser` extiende `IdentityUser<Guid>`: `Id` (UUID v7, estable), `UserName`, `DisplayName`, `Email`, `EmailConfirmed`, `Status` (`Active` o `Suspended`), `CreatedAtUtc`, `UpdatedAtUtc`, y el último par de versión y fecha UTC de aceptación. Las valoraciones y los reportes se vinculan a `VocaUser.Id`.

Roles: `User`, `Moderator`, `Administrator`. Quien se registra recibe solo `User` y no puede elegir otro. No se crea ningún administrador. Políticas `user`, `moderator` y `administrator` disponibles para endpoints futuros.

## Inicio de sesión

```text
Voca Desktop                      Navegador                         Voca.Api
     | abre 127.0.0.1:<puerto>        |                                  |
     | abre el navegador -----------> | GET /connect/authorize (PKCE,    |
     |                                |   state, nonce) ---------------> |
     |                                | <------- /account/login          |
     |                                | usuario o correo + contraseña -> |
     |                                | <--- /account/terms si hace falta|
     |                                | aceptación de esa versión -----> |
     |                                | <------- redirección con código  |
     | <-- 127.0.0.1:<puerto>/callback|                                  |
     | POST /connect/token (código + verificador) ---------------------> |
     | <----------------------------- tokens de acceso, renovación e id  |
```

- El escritorio usa el navegador predeterminado, nunca un WebView. Escucha en `127.0.0.1` con un puerto libre solo mientras dura el inicio de sesión (5 minutos como máximo) y atiende únicamente `/callback`.
- OidcClient valida `state`, PKCE y el `id_token` (firma, emisor, audiencia, vencimiento). El escritorio agrega y compara el `nonce`.
- La cookie del navegador (`voca.signin`) es solo el puente entre la pantalla de acceso y la emisión del código: se elimina en ese momento. Cerrar sesión en Voca y volver a iniciarla pide las credenciales otra vez.
- Cancelar, cerrar el navegador, el vencimiento del plazo, credenciales incorrectas, correo sin verificar, cuenta bloqueada y servidor caído terminan igual: Voca sigue como invitado, sin diálogos.

## Sesiones

| Plazo | Valor | Clave |
| --- | --- | --- |
| Token de acceso | 15 min | `Accounts:AccessTokenMinutes` |
| Inactividad | 30 días | `Accounts:RefreshTokenDays` |
| Sesión máxima | 90 días | `Accounts:MaxSessionDays` |
| Código de autorización | 5 min | `Accounts:AuthorizationCodeMinutes` |
| Confirmación de correo | 24 h | `Accounts:EmailConfirmationHours` |
| Recuperación de contraseña | 30 min | `Accounts:PasswordResetMinutes` |

Cada inicio de sesión es una autorización de OpenIddict; sus tokens cuelgan de ella.

- **Rotación:** cada renovación entrega un token de renovación nuevo y marca el anterior como canjeado.
- **Reutilización:** usar un token ya canjeado, pasado un margen de 30 segundos para respuestas perdidas, revoca la autorización y todos sus tokens.
- **Límite absoluto:** el endpoint de tokens compara la fecha de creación de la autorización con `MaxSessionDays` y acorta el último token de renovación para que no la supere.
- **Revocación:** cerrar sesión revoca la autorización (`RevokeSessionOnTokenRevocation`). «Cerrar todas las sesiones», cambiar o restablecer la contraseña y eliminar la cuenta revocan todas; el cambio de contraseña conserva la sesión desde la que se hizo.
- **Validación:** cada solicitud autenticada comprueba en la base el token y su autorización, así que una revocación surte efecto de inmediato. Cada renovación vuelve a verificar que la cuenta exista, esté activa y tenga el correo confirmado.

Estos comportamientos están comprobados contra OpenIddict real en `tests/api/AccountChecks.cs`.

## Escritorio

`AccountSession` tiene cinco estados: `Guest`, `Authenticating`, `Authenticated`, `Offline` (hay sesión guardada pero el servidor no respondió; se conserva y se reintenta con pausas crecientes) y `SessionExpired` (el servidor la rechazó; Voca sigue como invitado).

- Restaurar la sesión al abrir corre en segundo plano y no demora la ventana.
- Una sola operación de tokens a la vez: dos renovaciones simultáneas parecerían una reutilización.
- Solo una respuesta explícita del servidor (`invalid_grant` y similares) da la sesión por vencida. Un corte de red o un error 5xx la dejan en `Offline`.
- El token de acceso vive en memoria. El de renovación se guarda en `account.bin`, cifrado con DPAPI para el usuario de Windows, y se borra al cerrar sesión. No hay tokens en archivos de configuración, registros, URLs ni en la extensión.
- Los tokens se envían solo con el cliente HTTP de la cuenta, que apunta a Voca.Api. El cliente de LRCLIB es otro y la consulta al catálogo sigue siendo anónima.
- La cuenta existe solo si Voca Cloud está activo (`VOCA_CLOUD=off` la quita junto con el catálogo).

Menú del logo, grupo de cuenta:

| Estado | Opciones |
| --- | --- |
| Invitado o sesión vencida | Iniciar sesión |
| Esperando al navegador | Cancelar inicio de sesión |
| Con sesión o sin conexión | Mi cuenta, Cerrar sesión |

«Mi cuenta» muestra usuario, nombre visible (editable), correo, verificación y fecha de registro; cierra esta sesión o todas, y abre en el navegador las páginas para cambiar la contraseña o eliminar la cuenta. No muestra seguidores, reputación, insignias ni estadísticas.

## Registro, verificación y abuso

- La cuenta nace pendiente y solo se habilita al confirmar el correo con un token de Identity. El enlace lleva a una página que pide una acción explícita.
- Registro, reenvío y recuperación responden igual exista o no el correo. Si ya tenía cuenta, esa persona recibe un aviso.
- Límites por IP (`ApiLimits:AccountsPerMinute`, `ApiLimits:SignInPerMinute`), espera entre correos por cuenta y bloqueo temporal tras 5 contraseñas incorrectas.
- Los [logs de Voca.Api](logging-data-minimization.md) omiten la identidad de la cuenta, las credenciales y los enlaces. Los fallos de correo y mantenimiento generan avisos generales. Los contadores de acceso, bloqueos y sesiones siguen en la base de datos.

## Registro y reaceptación (etapa 7.1)

La página y el alta JSON usan las reglas de `AccountService`. El servidor comprueba la versión presentada y exige una aceptación explícita de los términos. La política es informativa. Un formulario desactualizado vuelve a mostrar la versión vigente sin premarcar la decisión. El alta duplicada no modifica las condiciones aceptadas por una cuenta existente.

Antes de emitir el código, `/connect/authorize` comprueba la cuenta y la cookie temporal de Identity. Si falta la constancia o cambió la versión, deriva a `/account/terms`. Solo el envío protegido contra falsificación con esa cookie, la casilla marcada y la versión correcta puede actualizar la constancia. Se conserva la última aceptación, sin historial adicional. Cancelar descarta la cookie. El regreso se limita a la autorización local original.

El código y los tokens de acceso y renovación incluyen la versión. Al canjear o renovar, y en los endpoints personales, se comprueba que coincida con la configuración y con la última aceptación de la cuenta. Una sesión de otra versión no revive al reaceptar. Ver [contrato](../api/accounts.md) y [despliegue](../deployment/voca-api.md).

## Correo y Conecta

`IAccountEmailSender` separa el envío del resto. Hay cuatro mensajes: verificación, recuperación, aviso de contraseña cambiada y aviso de cuenta eliminada (más el aviso de «ya tenés cuenta»).

El repositorio no contiene ningún contrato de Conecta, y no se inventó uno. Proveedores disponibles:

| `Email:Provider` | Uso |
| --- | --- |
| `None` | No envía. El registro queda cerrado (503) |
| `Pickup` | Solo en Development: escribe cada correo como archivo. En otro ambiente la API no inicia |

Para integrar Conecta hace falta su contrato (URL, autenticación, formato del mensaje y respuestas de error); con eso se agrega una implementación de `IAccountEmailSender` y un valor de `Email:Provider`. Las claves `Email:ServiceUrl`, `Email:ApiKey` y `Email:FromAddress` ya están reservadas. No hay integración con WhatsApp.

## Pendientes y decisiones

- **Registro público cerrado** por defecto. Requiere habilitación explícita, correo, inicialización y documentos vigentes con versión. Los textos web siguen como borradores.
- **Una sola instancia.** La espera entre correos y los límites por IP viven en la memoria del proceso, igual que el presupuesto de LRCLIB. La limpieza de tokens vencidos es una tarea del mismo proceso.
- **Eliminación de cuenta.** Hoy borra el usuario y sus sesiones. Cuando existan datos vinculados a `VocaUser.Id`, la etapa que los cree define si se borran o se desvinculan.
- **Cambio de correo y de nombre de usuario:** fuera de esta versión.
- **Administración:** no hay endpoints ni pantallas de moderación; suspender una cuenta (`Status = Suspended`) es hoy un cambio manual en la base y corta sus renovaciones.
- **Integración con la interfaz:** la especificación de esta etapa llegó cortada en ese punto. Se resolvió con el menú del logo y una ventana «Mi cuenta» con el mismo estilo que Apariencia; queda abierto a revisión.
