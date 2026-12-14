# Despliegue de Voca.Api

Este documento describe cómo preparar y publicar la API. No hay un despliegue configurado en el repositorio y ninguna credencial real forma parte del código.

## Requisitos

- .NET SDK 10 para compilar. En el servidor, ASP.NET Core Runtime 10 con el **Hosting Bundle** para IIS.
- SQL Server 2019 o posterior (o Azure SQL).
- Herramienta de EF Core para generar scripts: `dotnet tool install --global dotnet-ef`.

## Ambientes y configuración

| Clave | Development | Production |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Development` | `Production` |
| `ConnectionStrings:Voca` | LocalDB en `appsettings.Development.json` | `appsettings.Production.json` (Windows, base `Voca` local) |
| HTTPS | Opcional (`http://localhost:5187`) | Redirección a HTTPS y HSTS |
| Registros | Consola legible | JSON estructurado en consola |

En ambos ambientes se aplica la [política de registros de Voca.Api](../architecture/logging-data-minimization.md). `Logging:LogLevel:Default` vale `None` y `Voca.Api` vale `Information`. Los niveles permiten reducir la salida. Subirlos no habilita categorías externas ni contextos de solicitud. Para comprobar disponibilidad usar `/health` y para localizar un error interno usar el `traceId` de la respuesta. Verificar por separado la captura de consola, IIS, Cloudflare y los recolectores.

Toda la configuración se puede sobrescribir con variables de entorno, usando `__` como separador: `ConnectionStrings__Voca`, `Providers__LrcLib__Contact`, `ApiLimits__ResolvePerMinute`.

| Sección | Clave | Predeterminado | Para qué |
| --- | --- | --- | --- |
| `Catalog` | `RefreshAfterDays` | 14 | Vigencia de las candidatas de una pista |
| | `EmptyRetryAfterHours` | 24 | Reintento de una pista sin candidatas |
| | `SearchCacheMinutes` | 30 | Caché de búsquedas por título y artista |
| | `MaxCandidatesPerProvider` | 10 | Candidatas registradas por búsqueda |
| | `ManualRefreshMinutes` | 60 | Espera mínima por pista entre actualizaciones pedidas por una cuenta |
| `Ratings` | `PriorMean` | 3.5 | Promedio de referencia del ranking bayesiano |
| | `PriorWeight` | 5 | Cuántos votos «pesa» ese promedio de referencia |
| | `MinimumRecommendationVotes` | 5 | Votos mínimos para marcar «Recomendada» |
| | `MinimumRecommendationAverage` | 4.0 | Promedio mínimo para marcar «Recomendada» |
| | `MaxRecommendationDurationDifferenceMs` | 2000 | Diferencia de duración máxima para considerar compatible una letra no verificada |
| `Providers:LrcLib` | `Enabled` | true | Desactiva LRCLIB sin cambiar código |
| | `BaseUrl` | `https://lrclib.net/api/` | |
| | `UserAgent` / `Contact` | `Voca.Api/0.1.0` / vacío | LRCLIB pide un contacto: configurá la URL del proyecto o un correo |
| | `OutboundRequestsPerMinute` | 60 | Presupuesto global de llamadas a LRCLIB |
| | `MaxConcurrentRequests` | 2 | |
| | `AttemptTimeoutSeconds` / `TotalTimeoutSeconds` | 5 / 12 | |
| | `MaxRetries` | 1 | Solo 5xx y fallas de red |
| | `MaxResponseBytes` | 4 MB | |
| | `DefaultBackoffSeconds` | 60 | Pausa tras un 429 sin `Retry-After` |
| `ApiLimits` | `ResolvePerMinute` / `ReadPerMinute` | 30 / 120 | Límite por IP |
| | `AccountsPerMinute` / `SignInPerMinute` | 6 / 20 | Límite por IP de registro, correos y recuperación / de envíos de acceso y contraseña |
| | `RatingWritesPerMinute` | 30 | Límite por cuenta de valoraciones creadas, modificadas o quitadas |
| | `ReportsPerHour` | 10 | Límite por cuenta de reportes |
| | `VersionRefreshPerHour` | 10 | Límite por cuenta de actualizaciones a pedido |
| | `MaxRequestBodyBytes` | 8192 | |
| | `RequestTimeoutSeconds` | 20 | |
| | `CorsOrigins` | vacío | Sin CORS: la app de escritorio no lo necesita |
| | `TrustedProxies` | vacío | IPs o redes CIDR de los proxies delante de la API |

| `Accounts` | `PublicUrl` | vacío | URL pública de la API, sin barra final. Emisor de los tokens y base de los enlaces de los correos. Configurala en producción |
| | `RegistrationEnabled` | `false` | Habilitación explícita de altas, independiente del acceso de cuentas existentes |
| | `TermsUrl` / `PrivacyUrl` / `TermsVersion` | vacío | Dos URL HTTPS distintas y versión obligatoria para altas y sesiones en cualquier ambiente |
| | `AccessTokenMinutes` | 15 | |
| | `RefreshTokenDays` | 30 | Inactividad máxima de una sesión |
| | `MaxSessionDays` | 90 | Duración máxima de una sesión aunque se renueve |
| | `AuthorizationCodeMinutes` | 5 | |
| | `EmailConfirmationHours` / `PasswordResetMinutes` | 24 / 30 | Vigencia de los enlaces de los correos |
| | `RefreshReuseLeewaySeconds` | 30 | Margen para repetir una renovación cuya respuesta se perdió |
| | `LockoutAttempts` / `LockoutMinutes` | 5 / 15 | Bloqueo por contraseñas incorrectas |
| | `EmailCooldownSeconds` | 60 | Espera entre correos del mismo tipo a una cuenta |
| | `SigningCertificateThumbprint` / `EncryptionCertificateThumbprint` | vacío | Certificados de los tokens. **Obligatorios en Production** |
| | `KeysPath` | vacío | Carpeta de las claves de Data Protection |
| | `PruneAfterDays` | 14 | Días que se conservan tokens vencidos o revocados |
| `Email` | `Provider` | `None` | `None`: no se envía correo y el registro queda cerrado. `Pickup`: solo en Development, escribe cada correo en una carpeta |
| | `ServiceUrl` / `ApiKey` | vacío | Reservados para el proveedor real. Hoy no se usan |
| | `FromAddress` / `FromName` | vacío / `Voca` | Remitente |
| | `PickupDirectory` | `%TEMP%\voca-mail` | Carpeta de `Pickup` |

Para desarrollo local, guardá la cadena de conexión fuera del repositorio:

```powershell
dotnet user-secrets set "ConnectionStrings:Voca" "Server=(localdb)\MSSQLLocalDB;Database=VocaDev;Trusted_Connection=True;TrustServerCertificate=True" --project server
```

## Voca Accounts

Arquitectura en [docs/architecture/voca-accounts.md](../architecture/voca-accounts.md). Para publicar una versión con cuentas:

1. **Migración `Accounts`.** Solo crea tablas nuevas (Identity y OpenIddict); no modifica ni borra las del catálogo. Se aplica con el script idempotente de la sección siguiente.
2. **Certificados de los tokens.** En Production la API no inicia sin `Accounts:SigningCertificateThumbprint` y `Accounts:EncryptionCertificateThumbprint`. Creá dos certificados en el almacén del equipo y dale a la identidad del grupo de aplicaciones permiso de lectura sobre sus claves privadas:

   ```powershell
   New-SelfSignedCertificate -Subject "CN=Voca Token Signing" -CertStoreLocation Cert:\LocalMachine\My -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 2048 -NotAfter (Get-Date).AddYears(2)
   ```

   ```powershell
   New-SelfSignedCertificate -Subject "CN=Voca Token Encryption" -CertStoreLocation Cert:\LocalMachine\My -KeyUsage KeyEncipherment -KeyAlgorithm RSA -KeyLength 2048 -NotAfter (Get-Date).AddYears(2)
   ```

   Anotá cada huella (`Thumbprint`) y cargala como variable de entorno del sitio (`Accounts__SigningCertificateThumbprint`, `Accounts__EncryptionCertificateThumbprint`). Al renovarlos, las sesiones abiertas dejan de validar y cada persona vuelve a iniciar sesión.
3. **Claves de Data Protection.** Protegen la cookie de acceso y los enlaces de verificación y recuperación. Definí `Accounts:KeysPath` con una carpeta fuera de la publicación, con escritura solo para la identidad del grupo de aplicaciones. Sin una ubicación persistente, cada reciclado invalida los enlaces enviados.
4. **`Accounts:PublicUrl`** con la dirección HTTPS pública. En Production OpenIddict rechaza las solicitudes sin HTTPS.
5. **Correo.** No hay todavía un proveedor de producción: el contrato de Conecta no está definido. Con `Email:Provider=None` el registro responde 503 y no se envían correos de recuperación. `Pickup` no se admite fuera de Development: la API se niega a iniciar. No existe ningún mecanismo para obtener enlaces de confirmación o recuperación en producción sin el correo.
6. **Términos.** Comprobar la versión vigente y las URL. Mantener las altas cerradas hasta la autorización del responsable.
7. **Roles y cliente.** Al iniciar, la API crea si faltan los roles `User`, `Moderator` y `Administrator` y el cliente público `voca-desktop` (sin secreto). No crea usuarios ni administradores. Si la base no está disponible o falta la migración, reintenta cada minuto; hasta lograrlo el registro responde 503 y el catálogo funciona normalmente.
8. **Limpieza.** Después de inicializar roles y cliente, una tarea diaria pide a OpenIddict la poda de tokens y autorizaciones elegibles con un umbral de `PruneAfterDays`. Verificar la ejecución y retención efectivas.

Las cookies y los límites por IP de las pantallas de cuenta dependen de que `ApiLimits:TrustedProxies` esté bien configurado si hay un proxy delante.

En Development, `appsettings.Development.json` usa `Email:Provider=Pickup`: cada correo queda como archivo HTML en `%TEMP%\voca-mail` si se habilita el registro de prueba. La suite `tests/api` configura documentos ficticios y correo en memoria sin abrir el registro del servidor.

### Documentos legales y alta pública

**Configuración futura.** No aplicar en esta etapa. Primero aprobar, archivar y publicar ambos documentos y superar la [lista de publicación](../legal/release-checklist.md). Al entrar en vigencia los términos, comprobar que su versión en [legal.ts](../../web/src/config/legal.ts) coincide exactamente con la que registrará la API. Ejemplo para la primera versión propuesta, a integrar sin reemplazar las demás claves de Accounts.

```json
{
  "Accounts": {
    "RegistrationEnabled": false,
    "PrivacyUrl": "https://voca.lacasadelplan.com.ar/privacy",
    "TermsUrl": "https://voca.lacasadelplan.com.ar/terms",
    "TermsVersion": "1.0.0"
  }
}
```

Los nombres equivalentes en IIS son `Accounts__PrivacyUrl`, `Accounts__TermsUrl` y `Accounts__TermsVersion`. No usar la versión de Desktop ni la de privacidad. No cambiar `Accounts:PublicUrl`, que identifica a la API.

- Dejar `Accounts__RegistrationEnabled=false`. Completar la configuración legal no abre el registro. Las altas requieren, además del interruptor, correo operativo y roles/cliente inicializados. Apagar el interruptor cierra web y JSON sin impedir el acceso de cuentas existentes.
- Los documentos necesitan URL absolutas HTTPS distintas y sin credenciales. La versión requiere de 1 a 32 caracteres ASCII, empieza por letra o dígito y admite además punto, guion, guion bajo y `+`. Se compara de forma exacta. Para producción usar la versión de tres componentes numéricos que exige el archivo legal de la web (`web/prerender.mjs`). La API no comprueba el contenido remoto, las fechas ni la aprobación. El responsable verifica esas condiciones antes de configurar la versión en cada instancia y reiniciar el servicio.
- Una configuración legal incompleta también bloquea la emisión, la renovación y el uso de sesiones personales. El catálogo público, la revocación y la baja en el navegador siguen disponibles. No quitar las URL para detener solo las altas.
- Al activar una nueva versión, coordinar la web y todas las instancias de la API. No reutilizar identificadores. Los clientes vuelven a iniciar sesión y las cuentas pendientes revisan los términos. También deberán iniciar sesión de nuevo quienes tengan tokens previos a 7.1 sin versión. Ver [contrato de cuentas](../api/accounts.md) y [comprobaciones](../legal/release-checklist.md). Ante una reversión, no reemplazar constancias ni restaurar una versión previa sin revisar las aceptaciones ya registradas.

## Voca Ratings

Arquitectura en [docs/architecture/voca-ratings.md](../architecture/voca-ratings.md). Para publicar una versión con valoraciones:

1. **Migración `Ratings`.** Crea las tablas `LyricsRatings` y `LyricsReports` y agrega a `TrackLyrics` las columnas `VerifiedByUserId` y `VerifiedAtUtc`, ambas opcionales. No modifica ni borra datos existentes. Se aplica con el script idempotente de la sección siguiente, antes de publicar el código nuevo.
2. **Configuración.** Los valores predeterminados de `Ratings` y los límites nuevos de `ApiLimits` ya están en `appsettings.json`. No hace falta ningún secreto nuevo.
3. **Proxy.** Los límites por cuenta no dependen de la IP, pero las solicitudes sin sesión sí: `ApiLimits:TrustedProxies` sigue siendo necesario detrás de un proxy.
4. **Primer moderador.** La API no crea moderadores ni trae credenciales predeterminadas. La persona se registra como cualquiera y verifica su correo; después, alguien con acceso de escritura a la base le asigna el rol:

   ```sql
   INSERT INTO UserRoles (UserId, RoleId)
   SELECT u.Id, r.Id FROM Users u CROSS JOIN Roles r
   WHERE u.NormalizedUserName = 'NOMBRE_DE_USUARIO' AND r.NormalizedName = 'MODERATOR';
   ```

   El nombre va en mayúsculas. El rol vale desde el siguiente inicio de sesión (el access token lleva los roles y dura 15 minutos). Para quitarlo, borrá esa fila de `UserRoles`: la API consulta el rol en la base en cada operación de moderación, así que deja de servir enseguida aunque el token siga vigente. No existe ningún endpoint que asigne roles.

## Base de datos: migraciones explícitas

La API **no** aplica migraciones al iniciar. El esquema se actualiza con un paso deliberado y revisado.

1. Generá el script idempotente:

   ```powershell
   dotnet ef migrations script --idempotent --project server -o artifacts\voca-api-migrate.sql
   ```

2. Revisá el script y hacé una copia de seguridad de la base.
3. Ejecutalo con una cuenta que tenga permisos de DDL, por ejemplo con `sqlcmd -S <servidor> -d <base> -I -b -i artifacts\voca-api-migrate.sql`. `-I` activa `QUOTED_IDENTIFIER`, que SQL Server exige para los índices filtrados; sin esa opción la migración falla y se revierte.
4. La aplicación usa otra cuenta, con permisos de lectura y escritura sobre las tablas (`db_datareader` y `db_datawriter`), sin DDL.

En desarrollo, contra LocalDB. `--connection` es necesario: sin él, la herramienta usa la base auxiliar `VocaDesignTime` y no la de `appsettings.Development.json`:

```powershell
dotnet ef database update --project server --connection "Server=(localdb)\MSSQLLocalDB;Database=VocaDev;Trusted_Connection=True;TrustServerCertificate=True"
```

Para agregar una migración: `dotnet ef migrations add <Nombre> --project server -o Infrastructure/Persistence/Migrations`.

## Publicación en IIS

1. Publicá:

   ```powershell
   dotnet publish server\Voca.Api.csproj -c Release -o artifacts\voca-api
   ```

   La publicación genera `web.config` con el módulo ASP.NET Core en modo in-process.
2. Creá un sitio o aplicación en IIS apuntando a esa carpeta, con un grupo de aplicaciones **Sin código administrado**.
3. Configurá un certificado y un binding HTTPS. Dejá el binding HTTP solo para redirigir.
4. La configuración de producción está en `appsettings.Production.json`: cadena de conexión con autenticación de Windows a la base `Voca` local, contacto para LRCLIB y `AllowedHosts`. No hace falta definir `ASPNETCORE_ENVIRONMENT`: sin esa variable ASP.NET Core usa `Production`. Si el servidor necesita valores distintos o una cadena con contraseña, definilos como variables de entorno del sitio (`ConnectionStrings__Voca`, `Providers__LrcLib__Contact`), que tienen prioridad, y no los guardes en el repositorio.
   - Con autenticación de Windows, la identidad del grupo de aplicaciones necesita un login en SQL Server: `CREATE LOGIN [IIS APPPOOL\Voca.Api] FROM WINDOWS`, y en la base `Voca` un usuario con `db_datareader` y `db_datawriter`.
5. El límite de cuerpo de IIS se fija desde la app (`IISServerOptions`).
   - **Proxy o CDN delante de IIS:** sin configuración, todas las solicitudes parecen venir de la IP del proxy y comparten un único límite. Cargá sus direcciones en `ApiLimits:TrustedProxies` (por ejemplo `ApiLimits__TrustedProxies__0=10.0.0.1` o una red como `173.245.48.0/20`). Solo de esas direcciones se acepta `X-Forwarded-For` y `X-Forwarded-Proto`. Si IIS recibe el tráfico directamente, dejalo vacío: la cabecera se ignora y nadie puede falsificar su IP. El sitio de producción está detrás de Cloudflare, así que `appsettings.Production.json` trae sus rangos publicados en `https://www.cloudflare.com/ips-v4` e `ips-v6` (copiados el 12 de diciembre de 2026). Cloudflare los cambia pocas veces; si agrega uno, las solicitudes que lleguen desde él vuelven a compartir un único límite hasta actualizar la lista.
   - **Un solo proceso:** dejá el grupo de aplicaciones con **Máximo de procesos de trabajo = 1** (el valor por defecto) y no publiques la API en varias instancias. El presupuesto de llamadas a LRCLIB y la caché de búsquedas viven en la memoria del proceso; con N procesos, LRCLIB recibiría hasta N veces el presupuesto. Si hace falta escalar, dividí `Providers:LrcLib:OutboundRequestsPerMinute` por la cantidad de instancias. Un reciclado del grupo reinicia el presupuesto; la pausa tras un 429 sigue protegiendo a LRCLIB.
6. Verificá `https://<host>/health`, `https://<host>/openapi/v1.json` y `https://<host>/.well-known/openid-configuration`.
7. El escritorio toma la dirección de `desktop\appsettings.json` (`VocaCloud:Url`), que se publica junto a `Voca.exe`. Si la API cambia de host, actualizá ese archivo antes de generar el paquete; una instalación puntual puede usar `VOCA_CLOUD_URL`.

## Verificación antes de publicar

```powershell
dotnet build Voca.slnx
dotnet run --project tests/api/Voca.Api.Tests.csproj
dotnet run --project tests/wpf/SearchChecks.csproj
dotnet run --project tests/CoreChecks.csproj
node --test tests/browser.test.mjs
```

Las pruebas de la API usan SQLite temporal y un LRCLIB simulado: no necesitan SQL Server ni red.

Antes de publicar un cambio de esquema, corré las mismas pruebas sobre SQL Server. Cada caso crea una base temporal `voca-api-…`, le aplica las migraciones reales y la borra al terminar. La cadena no lleva nombre de base y la cuenta necesita permiso para crear bases; usá LocalDB o un servidor de pruebas, nunca el de producción:

```powershell
$env:VOCA_TEST_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True'; dotnet run --project tests/api/Voca.Api.Tests.csproj; Remove-Item Env:VOCA_TEST_SQLSERVER
```

Esta corrida detecta diferencias que SQLite no muestra, como la intercalación sin distinción de mayúsculas o los índices filtrados.
