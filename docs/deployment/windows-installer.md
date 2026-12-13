# Voca Windows Installer

Instalador oficial de Voca Desktop para Windows x64: `Voca-Setup-<versión>-x64.exe`. Implementado en la versión 0.4.0 con Inno Setup. Reemplaza, para quien usa Voca, los pasos de descomprimir un ZIP y ejecutar PowerShell. **Todavía no está publicado ni firmado**: los pendientes están al final.

Cómo compilarlo, firmarlo y probarlo: [installer/README.md](../../installer/README.md).

## Qué resuelve

| Necesidad | Antes (ZIP) | Con el instalador |
| --- | --- | --- |
| Registrar Native Messaging | `Registrar-Voca.ps1`, a veces con `Unblock-File`. | Automático, sin PowerShell. |
| Chrome y Edge | El modo tienda registraba solo Chrome. | Ambos, con el mismo manifiesto y el origen oficial. |
| .NET Desktop Runtime 10 | No se detectaba: el icono mostraba `!` sin explicación. | Incluido (autocontenido). |
| Actualización | Cerrar Voca y reemplazar archivos a mano. | Mismo instalador: cierra Voca, reemplaza, regenera el registro. |
| Desinstalación | No existía; quedaban claves huérfanas. | Desde Configuración > Aplicaciones, con el registro limpio. |
| Ruta estable | Mover la carpeta rompía la conexión. | `%LOCALAPPDATA%\Programs\Voca`, la misma en cada versión. |

## Arquitectura

```text
scripts\Empaquetar-Instalador.ps1
 ├─ lee versión (Voca.Desktop.csproj), ID de tienda (chrome-web-store.json), responsable (legal.ts), enlace (distribution.ts)
 ├─ dotnet publish -r win-x64 --self-contained  →  artifacts\installer\payload\self-contained
 ├─ valida el contenido (Test-Payload) y, si hay configuración, firma Voca.exe y Voca.dll
 ├─ ISCC installer\Voca.iss /D...               →  artifacts\installer\Voca-Setup-<v>-x64.exe
 └─ verifica versión y firma, escribe SHA256SUMS.txt y Voca-Setup-<v>-x64.json

Voca-Setup-<v>-x64.exe (sin elevación, por usuario)
 ├─ PrepareToInstall: valida la carpeta, clasifica el registro existente, retira el manifiesto, cierra Voca
 ├─ ssInstall: escribe y verifica HKCU\Software\{Google\Chrome,Microsoft\Edge}\NativeMessagingHosts\ar.voca.desktop
 ├─ copia de archivos a %LOCALAPPDATA%\Programs\Voca
 └─ ssPostInstall: genera ar.voca.desktop.json con la ruta real y lo verifica byte a byte
```

### Instalación por usuario

- `PrivilegesRequired=lowest`, sin opción de instalar para todos. Nunca pide elevación (probado sin privilegios de administrador).
- Carpeta predeterminada `{userpf}\Voca` = `%LOCALAPPDATA%\Programs\Voca`. `UsePreviousAppDir`: las actualizaciones usan la carpeta de la instalación anterior y no muestran la página de carpeta.
- AppId fijo `{96BB10F7-DA26-4987-9DE0-F491FF523756}`: una sola entrada en Aplicaciones instaladas (`HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{…}_is1`), sin duplicados entre versiones. Una prueba automática impide cambiarlo.
- No escribe en HKLM, directivas, inicio automático ni variables de entorno. No crea accesos directos: a Voca lo abre el navegador, y un acceso directo abriría una ventana sin reproductor.
- Solo lee HKLM para informar: si Chrome y Edge están instalados y si una directiva `NativeMessagingUserLevelHosts = 0` bloquea los hosts por usuario.
- `MinVersion=10.0.17763` (Windows 10 1809 / LTSC 2019) y `ArchitecturesAllowed=x64compatible`.

Si se elige otra carpeta, se valida que no sea la raíz de una unidad, que no sea ni contenga `%LOCALAPPDATA%\Voca` ni `VOCA_LYRICS_DIRECTORY`, y que el usuario pueda escribir en ella (se prueba en la carpeta existente más cercana, sin crear la de destino). La validación se repite antes de instalar, también en modo silencioso.

### Asistente

Español o inglés según el idioma de Windows (`/LANG=es|en` para forzarlo). Estilo oscuro de Inno Setup con la paleta de Voca Desktop y el logotipo oficial.

| # | Página | Contenido |
| --- | --- | --- |
| 1 | Bienvenida | Qué se instala, sin permisos de administrador, la extensión va aparte. |
| 2 | Información | Las dos partes de Voca, qué hace y qué no hace el instalador (`installer/text`). |
| 3 | Privacidad y términos | Botones para abrir `/privacy` y `/terms`. **Sin casilla de aceptación**: el texto aclara que instalar no es consentir ningún tratamiento y que la extensión y Voca Desktop piden su propio consentimiento. |
| 4 | Carpeta | Solo en la primera instalación. |
| 5 | Requisitos | Windows, .NET, tipo de instalación, navegadores, directivas, registro existente de cada navegador y carpeta de datos. Si otro Voca está registrado, pregunta por navegador (predeterminado: No). |
| 6 | Listo | Resumen de lo decidido. |
| 7 | Instalación y Native Messaging | Cierre de Voca, registro, copia, manifiesto. |
| 8 | Instalación completada | Carpeta, manifiesto, origen autorizado y estado verificado de cada navegador. |
| 9 | Agregar la extensión | Sin ficha pública: «publicación pendiente», sin enlace a la tienda. Con ficha: botón a Chrome Web Store. |
| 10 | Finalización | Próximos pasos. Con ficha pública, casilla para abrir la tienda. |

Capturas (las páginas 8 a 10 y la desinstalación se tomaron con la variante de prueba, que solo cambia el nombre visible, el AppId y las rutas):

| | |
| --- | --- |
| ![Bienvenida](../images/installer/instalador-01-bienvenida.png) | ![Información](../images/installer/instalador-02-acerca.png) |
| ![Privacidad y términos](../images/installer/instalador-03-privacidad.png) | ![Carpeta](../images/installer/instalador-04-carpeta.png) |
| ![Requisitos](../images/installer/instalador-05-requisitos.png) | ![Otra instalación](../images/installer/instalador-06-otra-instalacion.png) |
| ![Listo](../images/installer/instalador-07-listo.png) | ![Completada](../images/installer/instalador-08-confirmacion.png) |
| ![Extensión](../images/installer/instalador-09-extension.png) | ![Final](../images/installer/instalador-10-final.png) |
| ![Welcome (English)](../images/installer/installer-en-01-welcome.png) | |

### Native Messaging

El manifiesto se genera al instalar, porque contiene la ruta real:

```json
{
  "name": "ar.voca.desktop",
  "description": "Voca Desktop",
  "path": "C:\\Users\\<usuario>\\AppData\\Local\\Programs\\Voca\\Voca.exe",
  "type": "stdio",
  "allowed_origins": [
    "chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/"
  ]
}
```

- Un solo origen: el ID oficial de Chrome Web Store, derivado y verificado en cada compilación desde la clave pública de `scripts/chrome-web-store.json`. El ID de desarrollo (`jpopblnfnakijaigpjeleoibppebpegi`) no puede entrar: el compilador y las pruebas lo rechazan. No se inventa un ID de Edge Add-ons.
- JSON en ASCII puro: comillas y barras escapadas, y todo carácter fuera de ASCII como `\uXXXX`. Las rutas con espacios y Unicode (probado con `Voca ñandú 音楽 (prueba)`) llegan intactas, sin depender de la codificación ni de un BOM.
- Claves: `HKCU\Software\Google\Chrome\NativeMessagingHosts\ar.voca.desktop` y `HKCU\Software\Microsoft\Edge\NativeMessagingHosts\ar.voca.desktop`, valor predeterminado = ruta del manifiesto. Se escriben en la vista de 64 bits y se verifican en las dos (Chrome consulta primero la de 32; en `HKCU\Software` ambas son la misma clave).
- Edge con la extensión de Chrome Web Store conserva el mismo ID, así que el mismo origen sirve. **No está validado en un navegador real** (ver pendientes).

### Instalaciones anteriores

Antes de escribir, el instalador clasifica la clave de cada navegador:

| Caso | Acción |
| --- | --- |
| No hay clave (instalación limpia) | Se registra. |
| Apunta a esta instalación (actualización o reparación) | Se actualiza. |
| Apunta a un manifiesto que no existe, o a un ejecutable que no existe | Huérfana: se reemplaza sin preguntar. |
| Apunta a otra instalación válida (ZIP, desarrollo, otra carpeta) | Se pregunta por navegador, con «No» como opción predeterminada, explicando que una extensión en modo desarrollador deja de conectarse. En modo silencioso se conserva salvo `/REPLACENATIVEHOST`. La otra carpeta nunca se borra. |

Los datos de una instalación por ZIP ya están en `%LOCALAPPDATA%\Voca`: se usan sin migración.

**Recuperación.** Las claves se escriben antes de copiar archivos, apuntando a un manifiesto que todavía no existe. Si la escritura o la verificación fallan, se restauran los valores anteriores (o se borran las claves nuevas) y la instalación se cancela sin copiar nada. Si la instalación se cancela o falla durante la copia, Inno Setup revierte los archivos nuevos y el instalador restaura claves y manifiesto. Si falla solo la generación del manifiesto al final, se restaura el registro, se informa y el instalador termina con código 10. Probado con una falla inyectada en una variante de prueba, sobre una instalación existente y sobre una limpia.

### Actualización

- Mismo AppId y misma carpeta; la entrada de Aplicaciones instaladas pasa a la versión nueva.
- **Voca en ejecución.** Se buscan por WMI los procesos `Voca.exe` cuya ruta está dentro de la carpeta de instalación; los de otras carpetas, Chrome, Edge y cualquier otro programa no se tocan. En modo interactivo se pide permiso; después se cierran con `taskkill /PID` sin `/F` (WM_CLOSE): Voca guarda su ventana y termina como si la persona la hubiera cerrado. Nunca se fuerza. Si en 10 s no cerró, la instalación se detiene. Restart Manager (`CloseApplications=yes`, sin reinicio de aplicaciones) queda como red de seguridad.
- **Sin relanzamientos a mitad de la copia.** El manifiesto se retira antes de cerrar Voca y se genera recién cuando todos los archivos están copiados: si el navegador intenta abrir el host en ese intervalo, no lo encuentra y falla sin ejecutar archivos a medio copiar. Tras cerrar Voca, la extensión no reintenta sola hasta un clic en su icono.
- **Versión anterior sobre una más nueva**: se bloquea con un mensaje. `/ALLOWDOWNGRADE` lo permite de forma explícita.
- Limitación: los archivos que una versión vieja tenía y la nueva ya no incluye quedan en la carpeta hasta desinstalar. En 0.4.0, primera versión con instalador, no aplica.

### Conservación de datos y configuración

El instalador no lee ni escribe `%LOCALAPPDATA%\Voca` (`Lyrics\`, `appearance.json`, `privacy.json`, `account.bin`, `window.txt`) ni `VOCA_LYRICS_DIRECTORY`. Las pruebas comparan el SHA-256 de cada archivo antes y después de instalar, actualizar y desinstalar.

- **Consentimiento.** El instalador no crea ni modifica `privacy.json`. Las migraciones las hace `PrivacyService` al abrir Voca: una instalación anterior a 0.4.0 vuelve a ver el asistente porque la divulgación del escritorio pasó a la versión 2 (ver [Privacy Hardening](../architecture/privacy-hardening.md#estados-del-consentimiento)).
- **`appsettings.json`** es configuración de la instalación y puede tener restricciones administrativas (`VocaCloud.Enabled`, `Lrclib.Enabled`, `Privacy.AutoSearch`). Se instala solo si no existe (`onlyifdoesntexist`): una actualización nunca lo reemplaza, y así ninguna restricción se levanta en silencio. Probado con un archivo restringido y con comentarios.
- **Si una versión futura necesita una propiedad nueva**: Voca Desktop tiene que tomar un valor seguro cuando falta (hoy lo hace: sin `Url` no hay Voca Cloud, y ninguna propiedad ausente habilita nada sin el consentimiento de `PrivacyService`). Si además hiciera falta escribirla, la migración debe agregar solo la propiedad que falta, nunca reemplazar valores existentes ni pasar a `true` algo que esté en `false`, y conservar el original como `appsettings.json.bak`. No se implementó porque 0.4.0 no agrega propiedades.

### Desinstalación

1. Cierra Voca de la carpeta instalada (con permiso, sin forzar).
2. Pide confirmación aclarando que los datos se conservan salvo que se pida lo contrario.
3. Elimina las claves de Chrome y Edge **solo si apuntan al manifiesto de esta instalación**; las de otras instalaciones se conservan y se informa.
4. Pregunta qué hacer con los datos, con **Conservar mis datos** como primera opción y predeterminada. En modo silencioso se conservan salvo `/DELETEUSERDATA`.
5. Elimina los archivos instalados, el manifiesto generado, la carpeta y la entrada de Aplicaciones instaladas.
6. Recuerda que la extensión se quita desde el navegador.

Borrado de datos, solo si se pidió:

- Lista cerrada: `Lyrics\youtube-music\*.lrc|.offset|.json|.tmp`, `window.txt`, `appearance.json`, `privacy.json`, `privacy.invalid.json`, `account.bin`, `account.bin.tmp` y los temporales `<32 hex>.tmp`; después las carpetas, solo si quedaron vacías.
- No sigue enlaces simbólicos ni puntos de reanálisis (ni la carpeta raíz, ni subcarpetas, ni archivos). No entra en subcarpetas que Voca no crea. Conserva todo lo demás y lo informa.
- No toca los `.lrc` originales vinculados desde otras carpetas (Voca guarda copias) ni `VOCA_LYRICS_DIRECTORY`.
- Aclara que borrar `account.bin` no elimina la cuenta ni garantiza la revocación de la sesión en el servidor: para eso, cerrar sesión en Voca antes.
- No elimina cuentas, valoraciones ni nada del servidor: el desinstalador no se conecta a internet.

| | |
| --- | --- |
| ![Confirmar](../images/installer/desinstalador-01-confirmar.png) | ![Datos](../images/installer/desinstalador-02-datos.png) |
| ![Final](../images/installer/desinstalador-03-final.png) | ![Datos borrados](../images/installer/desinstalador-04-datos-borrados.png) |

### Seguridad y privacidad

- Sin conexiones de red: el instalador no usa descargas ni APIs de red; los enlaces (sitio, documentos legales, descarga de .NET para la modalidad dependiente, tienda) se abren solo con un clic. Una prueba vigila las conexiones TCP de Setup durante una instalación real: cero.
- Sin telemetría, publicidad, comprobación de actualizaciones ni servicios habilitados. No cambia elecciones de privacidad ni restricciones.
- No incluye credenciales, tokens, claves privadas, configuración de desarrollo ni datos personales (validado en cada compilación).
- Permisos de archivos: los heredados de `%LOCALAPPDATA%\Programs`, que solo el usuario y el sistema pueden escribir.
- El host nativo sigue validando por su cuenta el protocolo, el tamaño de los mensajes y el origen lógico (ver [Chrome Web Store](../chrome-web-store.md#worker-y-mensajes-nativos)); el navegador aplica `allowed_origins`.

## .NET 10: autocontenido

Se generaron los dos paquetes con `installer/scripts/Comparar-Runtime.ps1` (13 de diciembre de 2026, Windows 11 Pro 26300 x64, SSD, .NET SDK 10.0.402, runtime 10.0.13, Inno Setup 6.7.4; instalación silenciosa en `%TEMP%`; inicio = tiempo hasta que Voca muestra su ventana, con `privacy.json` ya elegido y todo desactivado, 5 ejecuciones):

| | Autocontenido | Dependiente del runtime |
| --- | --- | --- |
| Instalador (comprimido) | 43,8 MB | 2,6 MB |
| Instalado | 137 MB, 252 archivos | 5,8 MB, 13 archivos |
| Tiempo de instalación | 5,3 s | 0,9 s |
| Inicio, primera vez | 1,34 s | 0,89 s |
| Inicio, mediana | 0,83 s | 0,73 s |
| Requisitos previos | Ninguno | .NET Desktop Runtime 10 x64, cuya instalación pide elevación |
| Experiencia | Siguiente, Siguiente, Instalar. | Si falta el runtime, Voca no abre y hay que ir a la página de Microsoft e instalarlo como administrador. |
| Seguridad del runtime | Las correcciones de .NET llegan con una versión nueva de Voca. | Las aplica Windows Update o Microsoft. |
| Mantenimiento | Publicar Voca en cada parche de seguridad de .NET que afecte a WPF o a lo que Voca usa. | Ninguno extra. |

Los tiempos de inicio son de un solo equipo y sirven como orden de magnitud, no como medición de rendimiento.

**Decisión: autocontenido.** La primera instalación es el momento más frágil: sin el runtime, Voca no abre y la extensión muestra `!`, y conseguirlo exige permisos de administrador, justo lo que el instalador por usuario evita. Los 41 MB adicionales y medio segundo más en el primer arranque son un costo aceptable. La contracara es de mantenimiento y queda como obligación del proceso de publicación:

- Revisar cada mes los [avisos de seguridad de .NET](https://github.com/dotnet/announcements/issues) y las versiones de servicio de .NET 10. Si alguno afecta al runtime incluido, actualizar el SDK, volver a compilar y publicar una versión de Voca. El runtime incluido figura en `Voca-Setup-<v>-x64.json` (`runtime.windowsDesktop`) y en la página de requisitos.
- Sin trimming ni archivo único: WPF no admite trimming de forma segura y no se validó.
- La modalidad dependiente queda disponible (`-Runtime FrameworkDependent`) con detección del runtime y enlace a la descarga oficial de Microsoft, por si el tamaño pasa a ser un problema.

## Firma digital

Preparada y **no aplicada**: no hay certificado. El instalador 0.4.0 actual está **sin firma** y el script lo informa. Consecuencias: SmartScreen muestra «Windows protegió su PC» (hay que elegir «Más información» > «Ejecutar de todas formas»), el navegador puede advertir la descarga y la reputación no se acumula. Aceptable solo para pruebas cerradas. No se desactivó ningún control de Windows.

Con un certificado (OV en token/HSM o un servicio de firma en la nube), alcanza con definir las variables `VOCA_SIGN_*` antes de compilar: se firman `Voca.exe`, `Voca.dll`, el instalador y el desinstalador, con sello de tiempo, y se verifica cada firma. Opciones y costos en el [análisis anterior](#decisiones-que-siguen-pendientes). **Pendiente del responsable**: qué opción, a nombre de quién y con qué presupuesto.

## Integración con Voca.Web

`web/src/config/distribution.ts` tiene un canal `installer` (URL, versión, tamaño y SHA-256) en `null`, y `Download.tsx` muestra el flujo nuevo solo cuando están los cuatro: botón de descarga, versión, tamaño, SHA-256 con instrucción de verificación, requisitos (Windows 10 1809 / 11 x64, runtime incluido, sin administrador), compatibilidad con Chrome y Edge, el ZIP como «Paquete ZIP (avanzado)» y los pasos:

1. Descargar Voca Desktop.
2. Ejecutar el instalador.
3. Agregar la extensión desde Chrome Web Store.
4. Aceptar o rechazar la divulgación de la extensión.
5. Elegir las preferencias de privacidad del escritorio.
6. Abrir YouTube Music.

Mientras tanto la web sigue igual, con la descarga 0.3.0. Al publicar: subir el instalador al release de la versión, comprobar que la URL descarga el mismo SHA-256 y copiar los valores de `artifacts/installer/Voca-Setup-<v>-x64.json`. No se inventan URL de releases ni de la tienda.

## Validación

Hecha el 13 de diciembre de 2026 en Windows 11 Pro 26300 x64, usuario sin privilegios de administrador:

- `tests/installer.test.mjs`: 9 pruebas, todas pasan (29 en total con las de la extensión y el registro).
- `tests/installer/Probar-Instalador.ps1`: 42 comprobaciones con instalaciones y desinstalaciones reales de la variante de prueba, todas pasan: instalación limpia en ruta con espacios y Unicode, manifiesto y claves en ambas vistas, sin conexiones de red, First Run Experience en la versión instalada, cierre sin elegir que no autoriza nada, modo local sin conexiones, actualización desde 0.3.9 con Voca abierta (cierre ordenado), conservación de carpeta, datos y restricciones de `appsettings.json`, bloqueo de versión anterior, registros huérfanos y de otra instalación, recuperación ante una falla con registro y manifiesto restaurados, rechazo de la carpeta de datos, desinstalación selectiva del registro, conservación predeterminada de datos y borrado explícito sin seguir enlaces ni tocar `VOCA_LYRICS_DIRECTORY`. Las claves reales de Chrome y Edge, `%LOCALAPPDATA%\Voca` y la instalación pública quedaron intactas.
- El instalador público se ejecutó en este equipo hasta «Listo para instalar» y se canceló, para las capturas y para ver la detección de la instalación de desarrollo. No se instaló.

**No se probó** (pendiente):

- Windows 10 y un Windows 11 limpio. Solo se usó este equipo de desarrollo.
- La conexión real con Chrome o Edge a través del instalador público: primera ejecución, consentimiento, reproducción, pausas, saltos, cambios de canción, varias pestañas, cierre, recuperación, actualización y desinstalación con YouTube Music. Requiere un usuario de Windows o una máquina virtual de prueba (instalar el público en el usuario habitual reemplazaría su registro de desarrollo) y la extensión con su identidad oficial: la de la tienda cuando se publique, o, antes, el ZIP de tienda cargado en un perfil aislado con la clave pública oficial en `manifest.key`, sin ampliar los orígenes del instalador.
- Edge con la extensión de Chrome Web Store.
- Un equipo sin .NET instalado (la modalidad autocontenida no lo necesita, pero no se comprobó en uno así) y la modalidad dependiente sin runtime.

## Herramientas evaluadas

| Herramienta | Resultado |
| --- | --- |
| **Inno Setup 6.7** | **Elegida.** Gratuita, instalación por usuario sin elevación, Pascal Script para el registro y la recuperación, desinstalador, modo oscuro, firma con `signtool`. Genera un `.exe`, no un MSI. |
| WiX Toolset (MSI) | Mejor para despliegue corporativo, pero curva alta, particularidades en MSI por usuario y cuota de mantenimiento comercial desde la versión 6. |
| MSIX | Descartada: el registro virtualizado oculta `NativeMessagingHosts` a Chrome y Edge, y exige firma. |
| Velopack o Squirrel | Descartadas: se actualizan consultando un servidor (solicitud automática nueva) y usan rutas con versión. |
| winget | Canal adicional posible más adelante; necesita este instalador. |

## Decisiones que siguen pendientes

- **Firma de código.** Opciones: Artifact Signing de Azure (suscripción mensual baja; confirmar disponibilidad para personas físicas en Argentina), certificado OV (pago anual, clave en hardware), EV (más caro, suele exigir organización). Sin firma, advertencias en cada descarga.
- **Edge.** Si se atiende con la extensión de Chrome Web Store (sin publicación propia) o con Edge Add-ons, que asignaría otro ID y requeriría agregarlo como segundo origen en una actualización del instalador.
- **ZIP.** Si sigue ofreciéndose en la web como alternativa avanzada (la web ya lo contempla).
- **Alojamiento.** Releases de GitHub, como hoy, u otro origen.
