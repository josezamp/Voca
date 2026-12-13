# Despliegue de Voca.Web

Este documento describe cómo publicar la web oficial (`web/`) en IIS. Es un sitio estático: no tiene backend, base de datos ni configuración por ambiente. No hay un despliegue automático configurado en el repositorio; la publicación es manual.

El sitio de producción es `https://voca.lacasadelplan.com.ar`, en IIS detrás de Cloudflare, en el mismo servidor que la API.

## Requisitos

- Node.js 24 para compilar.
- En el servidor, IIS con el módulo **URL Rewrite**. Sin el módulo, el `web.config` hace que el sitio responda 500.19.
- [win-acme](https://www.win-acme.com/) para el certificado, si se usa Let's Encrypt.

No hace falta el Hosting Bundle de ASP.NET Core ni ningún runtime: IIS solo sirve archivos.

## Compilación

```powershell
npm --prefix web ci
```

```powershell
npm --prefix web run build
```

El resultado en `web/dist/` incluye `index.html`, `privacy.html`, `terms.html`, `sitemap.xml`, `favicon.svg`, `robots.txt`, `web.config` y `assets/`. Se publica la carpeta completa. Usar el comando de npm, porque ejecutar Vite solo omite el prerenderizado. Antes de enviar el build a producción, completar la [aprobación y el archivo legal](../legal/README.md) y la [lista de publicación](../legal/release-checklist.md).

Antes de compilar una versión nueva, conviene correr las verificaciones:

```powershell
npm --prefix web run lint
```

```powershell
npm --prefix web run format:check
```

## Qué hace `web.config`

El archivo vive en `web/public/web.config` y Vite lo copia a `dist/` sin cambios.

| Parte | Para qué |
| --- | --- |
| `rewrite` | Redirige HTTP a HTTPS con un 301, conservando ruta y parámetros. Después sirve `/privacy` y `/terms` desde su HTML específico con reescritura interna |
| `httpErrors` | Una ruta desconocida recibe `index.html`: las rutas las resuelve la aplicación en el navegador |
| `staticContent` | Declara `.woff2` como `font/woff2` |
| `customHeaders` | `X-Content-Type-Options: nosniff` y `Referrer-Policy: strict-origin-when-cross-origin` |
| `location path="assets"` | Un año de caché para `assets/`, cuyos archivos llevan un hash en el nombre |

Dos detalles a tener en cuenta:

- **Redirección detrás de un proxy.** Cloudflare llega al servidor siempre por HTTPS, también cuando el visitante entró por HTTP, e informa el protocolo original en `X-Forwarded-Proto`. Por eso hay dos reglas: una mira esa cabecera y la otra cubre el acceso directo al servidor por el puerto 80. Una regla que solo mirara `{HTTPS}` no redirigiría nunca detrás de Cloudflare.
- **Las rutas desconocidas responden 200.** `/no-existe` muestra la página de «no encontrado» de la aplicación, pero con código 200, porque IIS entrega `index.html`. `index.html` no tiene caché larga, así que una versión nueva se ve al recargar.

## Primera publicación en IIS

1. Copiá el contenido de `web/dist/` a una carpeta del servidor, por ejemplo `C:\Sites\Voca\web`.
2. Creá el grupo de aplicaciones y el sitio, desde PowerShell como administrador:

   ```powershell
   Import-Module WebAdministration
   New-WebAppPool -Name 'Voca.Web'
   Set-ItemProperty IIS:\AppPools\Voca.Web -Name managedRuntimeVersion -Value ''
   New-Website -Name 'Voca.Web' -PhysicalPath 'C:\Sites\Voca\web' -ApplicationPool 'Voca.Web' -Port 80 -HostHeader 'voca.lacasadelplan.com.ar'
   ```

   El grupo queda **Sin código administrado**. El binding HTTP es necesario: recibe el acceso directo y lo redirige.
3. Creá en Cloudflare el registro DNS del host, con el proxy activado.
4. Emití el certificado con win-acme. El sitio usa validación DNS con el token de Cloudflare guardado en el almacén de secretos de win-acme, igual que la API. Reemplazá `<id>` por el id del sitio (`(Get-Website -Name 'Voca.Web').id`):

   ```powershell
   wacs.exe --source iis --siteid <id> --host voca.lacasadelplan.com.ar --validationmode dns-01 --validation cloudflare --cloudflareapitoken "vault://json/apitoken-cloudflare" --store certificatestore --installation iis --installationsiteid <id>
   ```

   win-acme guarda el certificado en el almacén `WebHosting`, agrega el binding HTTPS en el puerto 443 con SNI y registra la renovación. La tarea programada de win-acme lo renueva sola; no hay que repetir este paso.

   La validación DNS puede tardar un par de minutos: win-acme reintenta hasta que los servidores de nombres de Cloudflare muestran el registro TXT.

## Actualizar el sitio

1. Compilá.
2. Reemplazá el contenido de la carpeta del sitio con el de `web/dist/`. No hace falta detener el sitio ni reciclar el grupo.
3. Borrá de `assets/` los archivos de versiones anteriores cuando ya no se usen. No es urgente: tienen otro nombre y no interfieren, pero se acumulan.

Si copiás por SSH desde la máquina de desarrollo:

```powershell
scp -r web/dist/* <host>:C:/Sites/Voca/web/
```

## Verificación

Desde afuera del servidor:

```powershell
curl.exe -s -o NUL -w "%{http_code} %{redirect_url}\n" http://voca.lacasadelplan.com.ar/
```

Tiene que responder `301 https://voca.lacasadelplan.com.ar/`.

```powershell
curl.exe -s -o NUL -w "%{http_code} %{content_type}\n" https://voca.lacasadelplan.com.ar/
```

Tiene que responder `200 text/html`.

Comprobar la portada, la demo y la vista de «no encontrado» en `/no-existe`. Para los documentos legales verificar HTTP 200, HTML, título, canonical, versión, anclas y contenido tras ejecutar JavaScript en ambos idiomas. Una respuesta 200 sola puede ocultar un soft 404. Repetir tras purgar la caché de Cloudflare. Confirmar también la medición inyectada por el proxy y la configuración de cookies.

Para probar el sitio dentro del servidor sin pasar por Cloudflare, mandá la cabecera `Host`. Por HTTP directo la respuesta esperada es el 301:

```powershell
Invoke-WebRequest http://localhost/ -Headers @{ Host = 'voca.lacasadelplan.com.ar' } -UseBasicParsing -MaximumRedirection 0
```

## Si cambia el dominio

Si cambia el host, actualizá `web/index.html`, `site.origin`, `public/robots.txt`, las referencias de cuentas y tienda, el binding de IIS y el certificado. Revisá el impacto en las versiones legales publicadas.
