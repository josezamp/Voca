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

Toda la configuración se puede sobrescribir con variables de entorno, usando `__` como separador: `ConnectionStrings__Voca`, `Providers__LrcLib__Contact`, `ApiLimits__ResolvePerMinute`.

| Sección | Clave | Predeterminado | Para qué |
| --- | --- | --- | --- |
| `Catalog` | `RefreshAfterDays` | 14 | Vigencia de las candidatas de una pista |
| | `EmptyRetryAfterHours` | 24 | Reintento de una pista sin candidatas |
| | `SearchCacheMinutes` | 30 | Caché de búsquedas por título y artista |
| | `MaxCandidatesPerProvider` | 10 | Candidatas registradas por búsqueda |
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
| | `MaxRequestBodyBytes` | 8192 | |
| | `RequestTimeoutSeconds` | 20 | |
| | `CorsOrigins` | vacío | Sin CORS: la app de escritorio no lo necesita |
| | `TrustedProxies` | vacío | IPs o redes CIDR de los proxies delante de la API |

Para desarrollo local, guardá la cadena de conexión fuera del repositorio:

```powershell
dotnet user-secrets set "ConnectionStrings:Voca" "Server=(localdb)\MSSQLLocalDB;Database=VocaDev;Trusted_Connection=True;TrustServerCertificate=True" --project server
```

## Base de datos: migraciones explícitas

La API **no** aplica migraciones al iniciar. El esquema se actualiza con un paso deliberado y revisado.

1. Generá el script idempotente:

   ```powershell
   dotnet ef migrations script --idempotent --project server -o artifacts\voca-api-migrate.sql
   ```

2. Revisá el script y hacé una copia de seguridad de la base.
3. Ejecutalo con una cuenta que tenga permisos de DDL, por ejemplo con `sqlcmd -S <servidor> -d <base> -I -b -i artifacts\voca-api-migrate.sql`. `-I` activa `QUOTED_IDENTIFIER`, que SQL Server exige para los índices filtrados; sin esa opción la migración falla y se revierte.
4. La aplicación usa otra cuenta, con permisos de lectura y escritura sobre las tablas (`db_datareader` y `db_datawriter`), sin DDL.

En desarrollo, contra LocalDB:

```powershell
dotnet ef database update --project server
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
6. Verificá `https://<host>/health` y `https://<host>/openapi/v1.json`.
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
