# Voca

Voca muestra la letra de YouTube Music en una ventana flotante de Windows. Mové la ventana desde el encabezado y arrastrá cualquier borde o esquina para cambiar el ancho y el alto. Las líneas largas se reparten en varios renglones y, si no entran, la letra se achica. Voca recuerda el tamaño, la posición y el modo **solo letra** en `%LOCALAPPDATA%\Voca\window.txt`. La primera línea sigue la posición de la canción y la segunda anticipa la que viene. El audio sigue saliendo del navegador.

## Instalación

### Con el instalador

`Voca-Setup-<versión>-x64.exe` instala Voca Desktop para tu usuario de Windows (10 1809 o posterior, u 11, x64), sin permisos de administrador ni PowerShell, en `%LOCALAPPDATA%\Programs\Voca`. Incluye .NET, registra Voca en Chrome y Edge para la extensión oficial de Chrome Web Store, se actualiza ejecutando la versión nueva y se desinstala desde Configuración > Aplicaciones, conservando tus letras y preferencias salvo que pidas borrarlas. Después agregá la extensión desde Chrome Web Store, aceptá su pantalla de divulgación y abrí YouTube Music.

> El instalador 0.4.0 todavía no está publicado ni firmado, y la extensión todavía no está en Chrome Web Store. Para generarlo: `.\scripts\Empaquetar-Instalador.ps1` (ver [installer/README.md](installer/README.md) y [docs/deployment/windows-installer.md](docs/deployment/windows-installer.md)).

### Manual, con PowerShell (desarrollo y paquete ZIP)

Usá Windows x64 con .NET Desktop Runtime 10 y Chrome o Edge. Conservá la carpeta del proyecto o del paquete en su ubicación definitiva, porque el navegador guarda la ruta del ejecutable.

1. Si partís del código fuente, instalá .NET SDK 10 y Node.js 24 o posterior y ejecutá `.\scripts\Preparar-Voca.ps1` en PowerShell desde esta carpeta. El paquete compilado ya incluye `artifacts`.
2. Ejecutá `.\scripts\Registrar-Voca.ps1`. Registra el host en el usuario actual. Podés elegir un único navegador con `-Browser Edge` o `-Browser Chrome`.
3. Abrí `chrome://extensions` o `edge://extensions`, activá **Modo desarrollador**, elegí **Cargar descomprimida** y seleccioná la carpeta **artifacts\extension**.
4. La extensión abre una pantalla que explica qué lee del reproductor: aceptala para que empiece a funcionar. Después abrí o recargá YouTube Music y reproducí un tema. La primera vez, Voca te pregunta qué servicios externos puede consultar: hasta que elijas no busca letras en línea. Después elegí **Buscar letra** para ver las versiones disponibles en LRCLIB, o **Vincular .lrc** para abrir un archivo local.

Si PowerShell usa `RemoteSigned` y marca el script descargado como «no firmado», revisá el archivo y ejecutá `Unblock-File -LiteralPath .\scripts\Registrar-Voca.ps1` antes del paso 2. Si movés la carpeta, repetí el registro y volvé a cargar la extensión desde la nueva ubicación.

Para actualizar sobre una instalación en uso, cerrá la ventana de Voca antes de reemplazar los archivos y pulsá **Recargar** en la ficha de la extensión. Recargá también la pestaña de YouTube Music. Los vínculos existentes se leen desde la carpeta de letras del usuario.

## Uso y prueba rápida

- Cuando falta una letra, el escritorio busca el título y el artista en LRCLIB. Si no aparece nada, reintenta con el artista principal (sin invitados) y luego con el título sin agregados entre paréntesis. Si una versión tiene el mismo título, el mismo artista y una duración a 2 s o menos de la del tema, Voca la guarda y la muestra sola; si no hay una coincidencia así de clara, las versiones esperan en **Buscar letra**. **Buscar letra** permite corregir esos datos y comparar grabaciones por álbum y duración. **Usar esta letra** guarda la versión elegida en tu PC. Una canción ya vinculada se abre directamente desde el disco. Podés elegir otra versión cuando quieras.
- El ojo junto a **Buscar letra** activa el modo **solo letra**. El panel se oculta en el acto y quedan el verso actual y el siguiente sobre un fondo transparente. Si todavía no hay letra, la ventana queda en blanco. Para ver los controles un momento, sacá el puntero de la ventana y volvé a entrar. Para dejarlos visibles, pulsá el ojo otra vez o presioná **Esc** con Voca activa. Voca recuerda el modo al reabrirse.
- El menú del logo abre **Apariencia**: temas, fuente, tamaño, colores y transparencia del fondo, con vista previa inmediata. **Aplicar** guarda las preferencias en `%LOCALAPPDATA%\Voca\appearance.json`; **Cancelar** vuelve a lo guardado. Detalle en [docs/appearance.md](docs/appearance.md).
- Al abrirse por primera vez, Voca muestra un asistente con lo que lee la extensión y lo que enviaría a Voca Cloud y a LRCLIB. Las opciones vienen desactivadas y nada se consulta hasta que guardes tu elección. Si lo cerrás, vuelve a aparecer la próxima vez.
- El menú del logo abre **Privacidad**: activá o desactivá Voca Cloud, la búsqueda automática de letras y LRCLIB, mirá cuántas letras y ajustes hay guardados y borralos por separado. Los cambios valen en el acto y se guardan en `%LOCALAPPDATA%\Voca\privacy.json`. Con todo desactivado Voca queda en modo local: no hace ninguna consulta por su cuenta, una sesión guardada queda en pausa sin borrarse, y las letras guardadas y **Vincular .lrc** siguen funcionando. Detalle en [docs/architecture/privacy-controls.md](docs/architecture/privacy-controls.md) y [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md).
- **−0,5 s** adelanta la letra y **+0,5 s** la atrasa. Los clics se acumulan, incluso en pausa. El valor central indica el ajuste total para ese video y se suma al efecto de las marcas del archivo. Cambiar la letra del mismo video conserva su ajuste.

- Podés asociar `examples\prueba.lrc` a cualquier canción para probar los tiempos. Al pasar por 3 s aparece «Segunda línea». En pausa se mantiene fija. Si saltás a 12 s aparece «Cuarta línea» y al volver a 1 s reaparece «Primera línea».
- Cambiá a otra canción con la pestaña en segundo plano. Voca muestra su propia letra o permite vincular una. Al volver a la primera canción recupera la asociación. Vincular otro archivo reemplaza el anterior para ese tema.
- Cada vínculo guarda una copia en `%LOCALAPPDATA%\Voca\Lyrics\youtube-music`. Voca 0.2 usa el ID codificado en hexadecimal para distinguir mayúsculas en Windows. Guarda la letra en `.lrc` y el ajuste en `.offset`. También reconoce los archivos `<videoId>.lrc` de 0.1. El archivo original puede moverse después de vincularlo. Se admiten LRC por línea, múltiples marcas por verso, etiquetas `[offset:...]`, UTF-8, UTF-16 con BOM y Windows-1252.
- Durante la carga se congela el reloj. Si el reproductor indica un anuncio o termina la pista, se despeja la letra. Con varias pestañas de un perfil tiene prioridad la que empezó a reproducir más recientemente entre las que siguen sonando.
- Si cerrás la ventana, hacé clic en el icono de Voca para reabrirla. Si el icono muestra **!**, verificá el registro, la carpeta de instalación y la instalación de .NET Desktop Runtime 10 x64. Hacé clic para reintentar.

## Desarrollo

Para generar el instalador de Windows ejecutá `.\scripts\Empaquetar-Instalador.ps1` (requiere .NET SDK 10 e Inno Setup 6.7); `node --test tests/installer.test.mjs` y `.\tests\installer\Probar-Instalador.ps1` lo prueban, este último con instalaciones reales en un entorno aislado que no toca tu registro ni tus datos. Para generar el ZIP de Chrome Web Store ejecutá `.\scripts\Empaquetar-Chrome.ps1`. El borrador de Voca ya tiene un ID propio. La [guía de distribución](docs/chrome-web-store.md) explica cómo comprobarlo y cómo registrar la versión de tienda con `.\scripts\Registrar-Voca.ps1 -ChromeWebStore`. Ese comando cambia el host de Chrome para el usuario de Windows. Para desarrollo seguí usando la instalación anterior con `artifacts\extension` y su clave local.

Para usar una carpeta de letras portable o aislada, definí `VOCA_LYRICS_DIRECTORY` antes de iniciar el navegador. Los archivos de esa carpeta se identifican por su ID de video.

El cliente identifica sus solicitudes con `Voca/` y la versión del escritorio (hoy `Voca/0.4.0`). Para incluir un contacto real en el User-Agent, configurá `VOCA_LRCLIB_CONTACT` con la URL de tu proyecto o un correo antes de iniciar el navegador.

### Voca Cloud (opcional)

Voca Cloud es un catálogo compartido de referencias a letras. Voca funciona igual sin él. La dirección está en `desktop\appsettings.json`, que se copia junto a `Voca.exe` (`"VocaCloud": { "Enabled": true, "Url": "https://vocaapi.lacasadelplan.com.ar" }`). Para desactivarlo, usá **Privacidad** en el menú del logo. Para restringirlo en todo el equipo, poné `"Enabled": false` o definí `VOCA_CLOUD=off` antes de iniciar el navegador; del mismo modo, `"Lrclib": { "Enabled": false }` o `VOCA_LRCLIB=off` impiden las consultas a LRCLIB y `"Privacy": { "AutoSearch": false }` o `VOCA_AUTO_SEARCH=off` la búsqueda automática. Una restricción así no se puede levantar desde la ventana. `VOCA_CLOUD_URL` reemplaza la dirección, por ejemplo `http://localhost:5187` con la API local; fuera del propio equipo solo se acepta HTTPS. Con Voca Cloud y LRCLIB activos, la búsqueda automática consulta primero el catálogo y, si no responde, sigue directo con LRCLIB. Al elegir una versión, el texto se descarga de LRCLIB y se guarda en tu PC como siempre. Los archivos `.lrc` importados y los desfases nunca se envían.

### Cuenta (opcional)

Con Voca Cloud activo, el menú del logo suma **Iniciar sesión**. El acceso se hace en tu navegador predeterminado: Voca nunca ve tu contraseña. Después, **Mi cuenta** muestra tu perfil y deja cambiar el nombre visible, cerrar la sesión o abrir en el navegador las pantallas para cambiar la contraseña o eliminar la cuenta. Sin cuenta, sin conexión o con la sesión vencida, las letras funcionan igual. Si desactivás Voca Cloud, la sesión queda en pausa (no se restaura ni se renueva) y vuelve al activarlo. La sesión se guarda cifrada para tu usuario de Windows en `%LOCALAPPDATA%\Voca\account.bin`. El registro de cuentas nuevas todavía no está abierto al público: ver [ROADMAP.md](ROADMAP.md). Detalles en [docs/architecture/voca-accounts.md](docs/architecture/voca-accounts.md) y [docs/api/accounts.md](docs/api/accounts.md).

### Valoraciones (opcional)

Con Voca Cloud activo, **Buscar letra** muestra junto a cada versión del catálogo su valoración pública (`★ 4,8 (128) · Recomendada`, o «Sin valoraciones»). Los resultados de una búsqueda directa en LRCLIB dicen «Valoraciones no disponibles». El menú del logo suma **Valorar letra actual** y **Reportar un problema**: abren una ventana chica con cinco estrellas o una lista de problemas. Para valorar o reportar hace falta iniciar sesión; para ver las valoraciones no. Solo se puede valorar una letra descargada cuyo contenido coincide con la versión registrada en Voca Cloud: un `.lrc` vinculado a mano no admite valoraciones, y si la letra guardada quedó vieja la ventana ofrece actualizarla. Voca nunca pide una valoración por su cuenta, y sin conexión las letras funcionan igual. Detalles en [docs/architecture/voca-ratings.md](docs/architecture/voca-ratings.md) y [docs/api/ratings.md](docs/api/ratings.md).

La API vive en `server/` (`Voca.Api`, ASP.NET Core 10 con SQL Server). Para ejecutarla localmente con LocalDB: `dotnet ef database update --project server --connection "Server=(localdb)\MSSQLLocalDB;Database=VocaDev;Trusted_Connection=True;TrustServerCertificate=True"` y luego `dotnet run --project server`. En desarrollo los correos de las cuentas quedan como archivos en `%TEMP%\voca-mail`. Arquitectura, contratos, despliegue y privacidad: [PRODUCT.md](PRODUCT.md), [ROADMAP.md](ROADMAP.md), [docs/architecture/voca-cloud.md](docs/architecture/voca-cloud.md), [docs/api/catalog.md](docs/api/catalog.md), [docs/api/ratings.md](docs/api/ratings.md), [docs/deployment/voca-api.md](docs/deployment/voca-api.md) y [docs/privacy.md](docs/privacy.md).

La extensión envía el identificador real de la pista, su posición, velocidad y estado mediante Native Messaging. La lectura vive en `browser/relay.js`, en el mundo aislado de la extensión: observa los eventos del elemento multimedia (cambios de posición, pausas y esperas de búfer) solo mientras la extensión lo autoriza. `browser/youtube-music.ts` es una sonda pasiva en el mundo de la página que responde, cuando el relay se lo pide, con los datos del reproductor activo. El worker elige la pestaña que se muestra. El escritorio WPF interpola el tiempo entre muestras con un reloj monotónico y lee las letras del disco. Los cambios en la estructura de YouTube Music pueden requerir actualizar la sonda. El historial de versiones está en [CHANGELOG.md](CHANGELOG.md).

Ejecutá `node --test tests/browser.test.mjs` y `dotnet run --project tests/CoreChecks.csproj` para verificar el adaptador, la divulgación previa de la extensión y la persistencia de su aceptación, el corte de lectura al desconectarse, la selección de pestañas, la lectura de mensajes y los archivos LRC.

Después de compilar, `.\tests\Check-Window.ps1` abre el ejecutable real con una carpeta temporal, le envía mensajes por la entrada nativa y comprueba por accesibilidad el texto que muestra la ventana.

`dotnet run --project tests/wpf/SearchChecks.csproj` prueba en la ventana la selección de versiones, la elección automática de coincidencias confiables, los ajustes, la recuperación sin conexión, el menú, la cuenta, las preferencias de apariencia, la consulta a Voca Cloud con su respaldo en LRCLIB los controles de privacidad (persistencia, restricciones, bloqueo de solicitudes, cancelación y borrado selectivo) el asistente de primera ejecución y el modo local (cero solicitudes automáticas con todo desactivado, sesión en pausa, migración de preferencias anteriores), usando catálogos de prueba y carpetas temporales.

`dotnet run --project tests/api/Voca.Api.Tests.csproj` prueba la API con SQLite temporal y un LRCLIB simulado: registro, duplicados, concurrencia, versiones, fallas del proveedor, validación y límites, y las cuentas: registro, verificación, inicio de sesión con PKCE, renovación y revocación de sesiones, recuperación de contraseña y el servicio de sesión del escritorio contra la API real. `tests/api/RatingChecks.cs` agrega las valoraciones: permisos, versiones, ranking, restricciones de la base, moderación, reportes, eliminación de cuenta, límites por cuenta y el cliente de valoraciones del escritorio. Con `VOCA_TEST_SQLSERVER` (una cadena de conexión a LocalDB, sin base) las mismas pruebas corren sobre SQL Server con las migraciones reales. `dotnet build Voca.slnx` compila todos los proyectos.

### Voca.Web

La web oficial (landing y demostración interactiva) vive en `web/`. Es un sitio estático independiente del resto de los proyectos. Para ejecutarla: `cd web`, `npm install` y `npm run dev`. Ver [web/README.md](web/README.md).
