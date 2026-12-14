# Etapa 7.2.1 · Minimización de registros

Alcance del 14 de diciembre de 2026. La política se aplica a los eventos de `ILogger` dentro de Voca.Api. No modifica la base de datos, los plazos de conservación, las altas ni el consentimiento. La revisión de infraestructura de la etapa 7.2 sigue abierta.

## Qué cambió

Antes se registraban identificadores de cuentas, pistas, letras, versiones y asociaciones. Una verificación podía vincular al moderador con una pista. Un error no controlado incluía la ruta y la excepción completa. Los diagnósticos de las bibliotecas podían añadir consultas, parámetros de autenticación o datos de conexión.

Los proveedores reciben únicamente eventos de las siguientes categorías revisadas, además de metadatos técnicos del formato como nivel y categoría.

| Categoría | Evento permitido | Datos variables |
| --- | --- | --- |
| `ApiExceptionHandler` | Error interno 500 | Clase cerrada de falla (`database`, `http` o `unexpected`) y código aleatorio |
| `AccountService` | Fallo de envío de correo | Ninguno |
| `IdentityMaintenance` | Error de inicialización o de limpieza | Ninguno |
| `LrcLibLyricsProvider` | Falla del proveedor o filas descartadas | Tipo de falla enumerado o cantidad |

El `traceId` de Problem Details se genera localmente para esa solicitud. En un 500 del manejador central coincide con `TraceId` del evento. No se reutilizan identificadores del cliente, de la conexión ni de la cuenta. Para investigar un incidente pedir solo el código y la hora aproximada. Evitar adjuntar enlaces, cuerpos, cabeceras o volcados.

En `server/Program.cs` el filtro alcanza las reglas generales y las específicas de cada proveedor, incluso si se solicita `Trace`. Desactiva los contextos de solicitud y excluye los diagnósticos automáticos de ASP.NET Core, Identity, OpenIddict, EF Core, HttpClient y Polly. El cliente de LRCLIB también desactiva sus registradores HTTP. El filtro limita categorías y niveles. Cada llamada autorizada debe seguir usando plantillas fijas y valores controlados, porque el filtro no depura el contenido de una categoría permitida.

## Prueba local

Ejecutar desde la raíz en PowerShell. La segunda ejecución requiere LocalDB. La suite crea bases temporales y usa correo y LRCLIB simulados.

```powershell
$env:VOCA_TEST_SQLSERVER = ''
dotnet run --project tests/api/Voca.Api.Tests.csproj
$env:VOCA_TEST_SQLSERVER = 'Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True'
dotnet run --project tests/api/Voca.Api.Tests.csproj
```

[LoggingChecks](../../tests/api/LoggingChecks.cs) captura los eventos antes del formateo. Comprueba mensajes, campos estructurados, excepciones y contextos con datos ficticios. Fuerza fallos de Identity, de LRCLIB y de una ruta con nombre de usuario, parámetros y cabeceras. Repite la solicitud con el mismo `traceparent` y verifica que cambie el código. También prueba un canje rechazado y reglas de log más detalladas. [RatingChecks](../../tests/api/RatingChecks.cs) recorre registro, confirmación, acceso, catálogo, votos, reportes, moderación, baja y un fallo de correo.

El 14 de diciembre de 2026 pasaron las 239 comprobaciones de la API en SQLite y las mismas 239 en SQL Server LocalDB con migraciones. El error de inicialización de Identity se provoca a propósito y su mensaje se verifica. También pasaron 41 pruebas de Node, 16 de Core y 207 de WPF. La solución compiló sin advertencias. La web pasó tipos, lint, formato y compilación local con ambos documentos en borrador.

## Verificación pendiente en el entorno de destino

1. Repetir los flujos con cuentas de prueba y marcadores ficticios. Revisar por separado consola, captura de salida de IIS, registros de acceso y de errores, Cloudflare, trazas, recolectores y exportaciones. No trasladar datos reales como evidencia.
2. Comprobar qué capas guardan IP, rutas con nombres o identificadores, parámetros de enlaces de cuenta, cookies o cabeceras. Revisar también si la hora o un campo añadido permiten relacionar consultas del catálogo con cuentas. Reducir campos en cada origen y verificar el resultado en destino.
3. Documentar responsables, acceso, rotación, retención y borrado de cada copia. Este cambio no limpia registros anteriores. Los archivos de correo de desarrollo, las copias de la base y los diagnósticos del proceso fuera de `ILogger` requieren controles propios.

La menor cantidad de detalle limita el diagnóstico desde producción. Para investigar fallos reproducirlos en un entorno aislado con datos ficticios. La disponibilidad se puede comprobar en `/health`. Ver la [matriz de datos](../legal/data-matrix.md) y la [lista de publicación](../legal/release-checklist.md).
