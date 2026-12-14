# Voca en Chrome Web Store

## Estado del borrador

El borrador de Voca tiene el Item ID **`hjgmcgedhgcahdnnefepliobgclidfif`**. La clave pública y el ID se conservan en [scripts/chrome-web-store.json](../scripts/chrome-web-store.json). Reutilizá este elemento para futuras versiones. La integración con el registro de Windows no requiere volver a subir el ZIP de la extensión. Sigue pendiente probar la instalación completa antes de enviar a revisión.

## Generar y comprobar el ZIP

Desde la raíz del repositorio, en Windows con PowerShell y Node.js 24 o posterior, ejecutá lo siguiente.

```powershell
node --test tests/browser.test.mjs tests/chrome-store.test.mjs tests/chrome-registration.test.mjs
.\scripts\Empaquetar-Chrome.ps1
```

El script devuelve la ruta y el SHA-256 de **`artifacts/chrome/voca-chrome-extension.zip`**. Si falla, no uses una copia de una ejecución anterior. No hace falta compilar el escritorio, instalar paquetes de npm ni registrar el host.

- `browser/build.mjs` genera el JavaScript de `youtube-music.ts` con Node y normaliza los saltos de línea. Usa una lista cerrada de fuentes. La opción interna `--store` omite la clave pública local solo en memoria. No lee ni modifica la carpeta de desarrollo.
- `browser/store.mjs` comprueba el perfil MV3 de Voca, la versión de tres componentes, el permiso, los scripts, la página de divulgación (un único script propio, sin código en línea y con solo los dos enlaces legales), los sitios, los iconos PNG (tamaño, formato, CRC y datos comprimidos) y la sintaxis de los scripts. Rechaza archivos extra, rutas faltantes e indicadores comunes de credenciales y código remoto. Revisá los cambios de código y del perfil en cada entrega. Los patrones de búsqueda no detectan todos los secretos ni sustituyen la revisión de Google.
- PowerShell genera el ZIP con orden y fechas fijos, lo vuelve a abrir y compara nombres y bytes antes de reemplazar la salida. Para reproducir el hash usá las mismas versiones de Node, PowerShell y .NET. Windows PowerShell 5.1 y PowerShell 7 pueden escribir distintas cabeceras ZIP con el mismo contenido.

El ZIP contiene doce archivos, con `manifest.json` en la raíz según la [guía de preparación de Chrome](https://developer.chrome.com/docs/webstore/prepare).

```text
manifest.json
background.js
relay.js
disclosure.html
disclosure.js
youtube-music.js
_locales/en/messages.json
_locales/es/messages.json
icons/16.png
icons/32.png
icons/48.png
icons/128.png
```

Quedan fuera TypeScript, pruebas, herramientas de build, ejecutables, scripts de instalación, configuraciones, registros, secretos y archivos temporales. Los PNG provienen de [favicon.svg](../web/public/favicon.svg). El de 128 px tiene 96 px de dibujo centrado con 16 px de margen transparente por lado, según la [guía de imágenes](https://developer.chrome.com/docs/webstore/images).

## Auditoría de la extensión

Nombre y nombre corto **Voca**, sin traducir. La descripción y el texto del botón salen de `_locales` (`default_locale: "en"`, con `en` y `es`). La descripción es también el resumen de la ficha:

- en: **Synchronized lyrics for YouTube Music™ in a separate window, with the Voca Desktop app for Windows.**
- es: **Letras sincronizadas para YouTube Music™ en una ventana aparte, con la aplicación Voca Desktop para Windows.**

`browser/store.mjs` exige las mismas claves en ambos idiomas, exactamente las que usan el manifiesto y `background.js`. Rechaza claves sin usar, marcadores, enlaces, marcado, BOM y resúmenes de más de 132 caracteres. Se conserva el mínimo de Chrome 111. El escritorio WPF, la API de `server/` y el sitio de `web/` se distribuyen por separado.

| Declaración | Uso y justificación |
| --- | --- |
| `permissions: ["nativeMessaging"]` | Único permiso de API. El worker conecta con `ar.voca.desktop` para sincronizar la ventana nativa y reabrirla desde el icono. |
| `host_permissions` | Ausente. La extensión no necesita solicitudes de red, lectura de pestañas ni inyección programática. |
| `content_scripts.matches` | Ambos scripts solo en `https://music.youtube.com/*`, documento principal. Se necesita acceso continuo al reproductor, incluso con la pestaña en segundo plano. El patrón puede generar una advertencia de acceso al sitio. |
| `options_page: "disclosure.html"` | Pantalla de divulgación y consentimiento. Se abre sola al instalar o actualizar sin aceptación, con el icono mientras falte aceptar, y desde las opciones de la extensión para retirarla. No requiere permisos. |
| `relay.js` | Mundo aislado, `document_start`. Abre el puerto de la extensión y espera su autorización, que vale solo para ese puerto. Solo entonces escucha los eventos del elemento multimedia, consulta a la sonda y envía el estado al worker. Si el puerto se corta, deja de leer, quita sus escuchas y su temporizador, y pide una autorización nueva al reconectar. Ignora cualquier mensaje que no sea uno de los dos de control conocidos. |
| `youtube-music.js` | Mundo `MAIN`, `document_idle`. Sonda pasiva y sin estado: no tiene temporizadores ni escuchas de reproducción. Solo cuando el relay se lo pide lee los métodos del reproductor y responde una vez. La página puede invocarla o falsificar su respuesta, pero eso no activa nada: el relay solo acepta una respuesta durante su propio pedido y solo si está autorizado. |

No se encontraron permisos sobrantes. No se usan `tabs`, `storage`, `scripting`, `<all_urls>`, recursos web accesibles ni excepciones a la política de seguridad predeterminada. La aceptación de la divulgación se guarda en IndexedDB del origen de la extensión, que no requiere permiso, y `chrome.tabs.create` abre la pantalla sin el permiso `tabs`. Los cuatro scripts están incluidos en el paquete. No se encontró descarga o ejecución de JavaScript o WASM externo, evaluación dinámica ni instrucciones remotas. Las consultas de letras son operaciones de datos del escritorio. Ver [scripts de contenido](https://developer.chrome.com/docs/extensions/reference/manifest/content-scripts) y [código alojado remotamente](https://developer.chrome.com/docs/extensions/develop/migrate/remote-hosted-code).

### Divulgación y consentimiento

![Pantalla de divulgación](images/privacy/extension-divulgacion.jpg)

Hasta que la persona acepta en `disclosure.html`, la extensión no lee el reproductor ni abre Voca Desktop:

- `background.js` lee la aceptación de IndexedDB al iniciar. Sin un registro válido (versión entera vigente `DISCLOSURE`, decisión booleana y fecha legible), no autoriza a las pestañas, descarta cualquier mensaje de reproducción y no conecta con el host nativo. Lo que no se puede abrir, leer o validar no cuenta como aceptación.
- Aceptar habilita la lectura recién cuando la transacción de IndexedDB terminó (`oncomplete`) y una relectura devolvió el mismo registro. Si falla, la extensión sigue inactiva y la pantalla dice que no se pudo guardar. Las decisiones simultáneas se procesan en orden y gana la última.
- Retirar la aceptación detiene todo antes de tocar el almacenamiento: las pestañas reciben `stop`, se borra el estado en memoria, Voca Desktop recibe `idle` y se cierra el canal nativo. Después se guarda el rechazo; si no se puede, se descarta la base (lo que borra la aceptación anterior) y se reintenta, y como último recurso se borra el registro. Si nada de eso funciona, la extensión queda detenida, la pantalla no afirma que se guardó y sugiere desactivarla o quitarla desde el navegador.
- `relay.js` no lee ni envía nada sin la autorización del puerto vigente, y `youtube-music.js` solo responde a su pedido.
- La pantalla se abre sola al instalar, o al actualizar si falta aceptar. Mientras falte, el icono muestra `!` y un clic abre la pantalla en lugar de Voca.
- La pantalla explica, en español o inglés según el navegador, qué se lee, dónde, a dónde va y qué decide aparte Voca Desktop, con enlaces a la política y los términos. **Aceptar y continuar** habilita en el acto las pestañas abiertas. **No aceptar** deja la extensión inactiva.
- Desde las opciones de la extensión se vuelve a la pantalla para **retirar la aceptación**: las pestañas dejan de leer, Voca Desktop recibe `idle` y se cierra el canal nativo.
- Solo la página `disclosure.html` de la propia extensión puede consultar o cambiar la aceptación. Subir `DISCLOSURE` vuelve a preguntar a todos.

Voca Desktop pregunta por separado antes de consultar Voca Cloud o LRCLIB. Ver [controles de privacidad](architecture/privacy-controls.md).

### Worker y mensajes nativos

`background.js` registra los eventos al iniciar, filtra nombre del puerto, URL y marco, valida los campos de reproducción y prioriza la pestaña que empezó a reproducir más recientemente entre las activas. Al cerrarla recupera otra pestaña o emite `idle`. El estado vive en memoria. La [conexión nativa mantiene activo el worker](https://developer.chrome.com/docs/extensions/develop/concepts/service-workers/lifecycle). Si se corta, suspende los reintentos en esa instancia hasta un clic. Un error muestra `!`. El clic vuelve a conectar y solicita el estado a cada pestaña.

El proceso recibe JSON UTF-8 por entrada estándar con longitud de 4 bytes. `desktop/NativeInput.cs` limita el mensaje a 16 KiB. `desktop/Playback.cs` verifica el protocolo v1, el origen lógico `youtube-music` y los valores de la pista. `desktop/Program.cs` gestiona el cierre del canal. El ID del video de 11 caracteres no es el ID de la extensión.

## Primera carga manual como borrador (ya realizada)

1. Entrá al [panel de desarrolladores](https://chrome.google.com/webstore/devconsole) con la cuenta habilitada y revisá el editor seleccionado. Si ya existe un borrador de Voca, abrilo para conservar su ID.
2. Solo para la primera carga, elegí **Add new item**, seleccioná `artifacts/chrome/voca-chrome-extension.zip` y pulsá **Upload**. Esperá la validación del paquete. La [carga y el envío a revisión son pasos separados](https://developer.chrome.com/docs/webstore/publish).
3. Copiá el **Item ID** del elemento recién creado. Es el ID oficial que se debe conservar para futuras versiones. No uses el ID de una extracción local del ZIP.
4. En **Package → View public key**, copiá el contenido Base64 entre las líneas de inicio y fin de la clave pública, sin encabezados, espacios ni saltos de línea. Guardalo junto al Item ID para la siguiente etapa. Seguí la [guía de Chrome para la clave pública](https://developer.chrome.com/docs/extensions/reference/manifest/key).
5. Dejá el elemento como borrador. **Detenete antes de Submit for Review**. Desactivar la publicación automática tampoco autoriza el envío a revisión. En futuras cargas del mismo elemento aumentá la versión según la estrategia de Voca.

## Registro de Voca Desktop

**Distribución pública: el instalador.** `scripts/Empaquetar-Instalador.ps1` genera `Voca-Setup-<versión>-x64.exe`, que instala Voca Desktop por usuario y registra el host en Chrome y Edge con un único origen permitido, `chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/`, derivado y verificado desde la clave pública de `scripts/chrome-web-store.json` en cada compilación. No incluye el ID de desarrollo. Ver [Voca Windows Installer](deployment/windows-installer.md) y, para la revisión, [instrucciones para revisores](chrome-web-store-review.md).

El registro con PowerShell sigue disponible para desarrollo y para el paquete ZIP avanzado: incluí en el paquete de Windows `scripts/Registrar-Voca.ps1` y `scripts/chrome-web-store.json` junto a la carpeta `artifacts/desktop` con Voca.exe y sus dependencias. El modo tienda no necesita Node ni la carpeta de la extensión local. Estos dos archivos de registro no se incluyen en el ZIP de Chrome.

Desde la raíz del paquete, verificá primero el destino sin modificar el registro.

```powershell
.\scripts\Registrar-Voca.ps1 -ChromeWebStore -WhatIf
```

En un usuario de Windows de prueba con Desktop instalado, ejecutá `.\scripts\Registrar-Voca.ps1 -ChromeWebStore` para activar la tienda. Chrome admite una ruta por nombre de host para ese usuario, compartida por sus perfiles. El modo tienda reemplaza la referencia de Chrome al host local. No modifica la clave de Edge. Para volver al modo descomprimido de Chrome ejecutá `.\scripts\Registrar-Voca.ps1 -Browser Chrome` con `artifacts/extension` disponible. Sin parámetros, el script registra el modo local en ambos navegadores.

| Ubicación | Estado actual |
| --- | --- |
| `browser/manifest.json` y `artifacts/extension/manifest.json` | La clave pública de desarrollo fija el ID local `jpopblnfnakijaigpjeleoibppebpegi`. El ZIP de tienda omite `key`. |
| `scripts/Preparar-Voca.ps1` | Ejecuta el build de desarrollo y publica Desktop localmente. No contiene un ID fijo. |
| `scripts/Registrar-Voca.ps1` | Calcula SHA-256 de la clave pública DER, toma los primeros 16 bytes y convierte cada dígito hexadecimal a las letras de `a` a `p`. En modo tienda verifica que coincida con el Item ID antes de escribir. |
| `artifacts/desktop/ar.voca.desktop.json` | Manifiesto generado con `allowed_origins` limitado al origen exacto de desarrollo, incluida la barra final. Volver a ejecutar el registro lo sobrescribe. |
| `artifacts/desktop/ar.voca.desktop.chrome-store.json` | Manifiesto generado solo con `-ChromeWebStore`. El único origen permitido es `chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/`. |
| Registro del usuario | `HKCU\Software\Google\Chrome\NativeMessagingHosts\ar.voca.desktop` apunta al manifiesto del modo seleccionado. `HKCU\Software\Microsoft\Edge\NativeMessagingHosts\ar.voca.desktop` se configura solo en modo local. |
| Worker y ejecutable | El worker conoce el nombre del host. El navegador aplica la lista de orígenes. No hay ID de extensión incrustado en el C# ni en los scripts de contenido. |
| `installer/Voca.iss` | Genera `ar.voca.desktop.json` al instalar, con la ruta real y solo el origen de tienda, y lo registra en `HKCU` para Chrome y Edge. Rechaza el ID de desarrollo al compilar. Al desinstalar borra solo las claves que apuntan a su propio manifiesto. |
| Web y documentación | El instalador no está publicado. `web/src/config/distribution.ts` tiene el canal del instalador y los enlaces de las tiendas en `null`. No hay otro ID configurado en el proyecto. |

**Pendiente para distribución.** El instalador ya automatiza el registro, las actualizaciones y la desinstalación, con pruebas en un entorno aislado. Falta verificar la conexión real con Chrome y Edge en un usuario o máquina de prueba con la identidad oficial. Activar el enlace web solamente cuando haya una ficha pública. Ver [Native Messaging en Windows](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging).

## Validación local de 0.4.0

Hecha el 13 de diciembre de 2026 sobre el árbol de trabajo, sin publicar ni subir nada.

- Pasaron las 20 pruebas de Node (`tests/browser.test.mjs`, `tests/chrome-store.test.mjs`, `tests/chrome-registration.test.mjs`), incluidas las de persistencia del consentimiento con fallas inyectadas, corte y reconexión del relay y eventos sintéticos de la página.
- `.\scripts\Empaquetar-Chrome.ps1` con Node 24.22.1 y PowerShell 7.7.1, dos ejecuciones seguidas tras agregar `_locales` el 14 de diciembre: mismo SHA-256, `695d4ebc42561c6668b4da7dd61e056f40776c173dc9fc7d98722d847eb134fb`, 45 562 bytes. Reemplaza al hash anterior de 0.4.0 (`5389da0a…`), que no llegó a subirse.
- Chromium 156, sin marca y con un perfil temporal, cargó el paquete de tienda en español y en inglés. La extensión abrió sola la pantalla de divulgación, y el resumen y el texto del botón salieron traducidos de `_locales` (`store/scripts/capturar-divulgacion.mjs`).
- Un lector ZIP independiente verificó los CRC de las entradas. El manifiesto del paquete es MV3, versión 0.4.0, con `nativeMessaging` como único permiso, sin `host_permissions`, sin `key` y con `disclosure.html` como página de opciones. Las únicas URL del paquete son el patrón de `music.youtube.com` y los dos enlaces legales. Sin evaluación dinámica, solicitudes de red ni claves.
- El perfil del manifiesto es el mismo que el de 0.3.0 salvo la versión, así que el paquete es compatible con el elemento `hjgmcgedhgcahdnnefepliobgclidfif`: la identidad la da la tienda, no el ZIP. Hay que confirmar en el panel que la versión del borrador es menor que 0.4.0.
- **No se probó** en un navegador real: ni la carga del ZIP, ni YouTube Music, ni la identidad de tienda, ni fallas reales de almacenamiento. Queda en la [lista de publicación](legal/release-checklist.md).

## Validación local de 0.3.0

- Pasaron siete pruebas de Node, incluidas la correspondencia de la clave pública con el ID y la simulación del registro de Windows en ambos modos. Un lector ZIP independiente verificó los CRC y comparó los ocho archivos con el build local, descontando únicamente `key`.
- En un perfil aislado de Chromium se cargó una copia del ZIP descomprimido con la clave pública de tienda en `manifest.key`. El identificador de ejecución del worker coincidió con el del borrador. El ZIP de tienda y el manifiesto de desarrollo siguen intactos.
- Con Node 24.22.1, dos ejecuciones por versión de PowerShell dieron el mismo hash en cada entorno. Los archivos extraídos coincidieron byte por byte entre 5.1 y 7.7. El ZIP generado con 7.7 ocupó 17 183 bytes y su SHA-256 fue `1d63a9f267a509cfa131008c760f32c1f3e64ede349e32ac186f214269491e8c`.
- Chromium 156 cargó el ZIP extraído y el build de desarrollo en perfiles aislados. Con un reproductor simulado en el origen de YouTube Music, ambos informaron la pausa a 1250 ms. En otro dominio no se abrió sesión. El build local conectó con Desktop y el ZIP mostró el aviso de host no autorizado. Falta probar con YouTube Music real y la identidad de tienda.
- Compilaron los seis proyectos, con una advertencia CS8602 en `tests/api/RatingChecks.cs`. Pasaron CoreChecks, SearchChecks y la prueba de ventana con mensajes nativos. Se comprobó la correspondencia entre la clave local y el origen registrado sin modificar el registro.

## Pruebas y riesgos antes de revisión

Para verificar hoy el canal usá la instalación de desarrollo del [README](../README.md). Cargar el ZIP extraído permite comprobar el manifiesto y los scripts, pero el navegador puede asignar un ID dependiente de la ruta que el host actual rechazará. No cambies el registro para autorizar ese ID.

- Ejecutá `dotnet build Voca.slnx`, `dotnet run --project tests/CoreChecks.csproj` y `dotnet run --project tests/wpf/SearchChecks.csproj`. Con Desktop ya compilado en `artifacts/desktop`, ejecutá `.\tests\Check-Window.ps1` en Windows PowerShell para probar la ventana real por entrada nativa.
- **Dependencia de Desktop y funcionalidad mínima.** Antes de enviar, probar en un equipo limpio con el origen oficial y YouTube Music real. Incluir en la ficha los requisitos de Windows x64 y Voca Desktop (el instalador incluye .NET), un medio de instalación verificable (el instalador publicado, con su SHA-256) y pasos para el revisor ([borrador](chrome-web-store-review.md)). Mostrar la sincronización, la pausa, los saltos, el cambio de pestaña, el cierre y la recuperación. Probar también sin el host. Un icono con `!` sin instrucciones puede parecer una extensión rota.
- **Persistencia del consentimiento.** Si el almacenamiento de la extensión falla por completo al retirar la aceptación y el worker se reinicia, un registro anterior podría volver a leerse como válido. La pantalla lo advierte y ofrece desactivar o quitar la extensión. Probarlo con el paquete real.
- **Datos de reproducción.** Alinear la ficha, la interfaz y el formulario de privacidad con [los flujos de datos](privacy.md). Explicar el propósito único, los datos de la pista y su transferencia local, las búsquedas de Desktop en Voca Cloud y LRCLIB (desactivadas hasta que la persona elija). Publicar una política accesible, declarar el uso limitado y verificar con el paquete real que la pantalla de divulgación aparece al instalar y que nada se lee antes de aceptar. No declarar que todo permanece en el equipo.
- **Integridad de la página.** El sitio puede alterar el mundo `MAIN` o emitir eventos sintéticos. Desde 0.4.0 eso no puede activar la lectura: la decisión vive en el mundo aislado. Sí puede falsear los datos de su propio reproductor, que se tratan como no confiables y se validan en el relay, el worker y el escritorio. Mantener esos límites. Probar cambios de reproductor, navegación interna, anuncios y pausas largas. El DOM de YouTube Music puede cambiar.
- **Ficha, marca y contenido.** Preparados en [store/](../store/README.md): fichas en inglés y en español, cinco capturas reales por idioma con una canción de demostración original, mosaico pequeño, marquesina y una propuesta de prácticas de privacidad. Falta que el responsable los revise y los cargue, y aprobar la política antes de enviar. Revisar las [políticas del programa](https://developer.chrome.com/docs/webstore/program-policies/policies) antes de solicitar revisión.
