# Voca Windows Installer · propuesta

Análisis para la etapa siguiente a Privacy Hardening. **No está implementado.** Hoy Voca Desktop se distribuye como un ZIP que hay que descomprimir en una carpeta definitiva y registrar con `scripts/Registrar-Voca.ps1`.

## Qué tiene que resolver

| Necesidad | Situación actual |
| --- | --- |
| Registrar Native Messaging | `Registrar-Voca.ps1` escribe el manifiesto junto a `Voca.exe` y la clave `HKCU\Software\<navegador>\NativeMessagingHosts\ar.voca.desktop`. Requiere PowerShell y, a veces, `Unblock-File`. |
| Chrome y Edge | El modo tienda registra solo Chrome. Edge se registra solo en modo local, con el ID de desarrollo. |
| .NET Desktop Runtime 10 | No se detecta. Si falta, el navegador no puede iniciar el host y el icono muestra `!` sin explicación. |
| Actualización | Manual: cerrar Voca, reemplazar archivos, recargar la extensión. |
| Desinstalación | No existe. Las claves del registro quedan huérfanas si se borra la carpeta. |
| Ruta estable | El navegador guarda la ruta absoluta. Mover la carpeta rompe la conexión. |

## Decisiones propuestas

### Instalación por usuario, sin elevación

- Destino: `%LOCALAPPDATA%\Programs\Voca`.
- Native Messaging se registra en `HKCU`, que es lo que ya hace el script y lo que Chrome y Edge leen para el usuario actual. No hace falta `HKLM` ni permisos de administrador.
- Los datos (`%LOCALAPPDATA%\Voca`) también son por usuario: una instalación por equipo no aportaría nada y obligaría a pedir elevación.

### Manifiesto de Native Messaging

Un solo archivo `ar.voca.desktop.json` instalado junto a `Voca.exe`, con ruta absoluta al ejecutable instalado, y dos claves:

```text
HKCU\Software\Google\Chrome\NativeMessagingHosts\ar.voca.desktop  = <carpeta>\ar.voca.desktop.json
HKCU\Software\Microsoft\Edge\NativeMessagingHosts\ar.voca.desktop = <carpeta>\ar.voca.desktop.json
```

`allowed_origins`:

- `chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/`, el ID oficial de Chrome Web Store. Edge puede instalar extensiones desde Chrome Web Store y conserva ese ID, así que el mismo origen sirve para los dos.
- Si más adelante se publica en Edge Add-ons, esa tienda asigna otro ID: se agrega como segundo origen en una actualización del instalador. Hasta entonces no se inventa.
- El ID de desarrollo (`jpopblnfnakijaigpjeleoibppebpegi`) **no** se incluye en el instalador público. El flujo de desarrollo sigue con `Registrar-Voca.ps1`.

El instalador debe generar el manifiesto en el momento de instalar (la ruta depende del usuario) y verificar, como hace el script, que el ID derivado de la clave pública de `scripts/chrome-web-store.json` coincide con el Item ID.

### .NET Desktop Runtime 10

Dos opciones:

| Opción | A favor | En contra |
| --- | --- | --- |
| **A. Dependiente del runtime, con detección** (recomendada para empezar) | Instalador chico (pocos MB). El runtime se actualiza con Windows Update o con el instalador de Microsoft. | Hay que detectar y guiar la instalación. Instalar el runtime pide elevación. |
| B. Autocontenido (`--self-contained`) | Sin requisitos previos, sin elevación en ningún paso. | 150 MB o más descomprimido. Las correcciones de seguridad de .NET obligan a publicar una versión nueva de Voca. |

Para la opción A, la detección confiable es buscar una carpeta `10.*` en `%ProgramFiles%\dotnet\shared\Microsoft.WindowsDesktop.App` (o consultar `dotnet --list-runtimes` si existe). Si falta, el instalador lo explica y ofrece abrir la página oficial de descarga de Microsoft o ejecutar el instalador del runtime (`windowsdesktop-runtime-10.x-win-x64.exe /install /quiet /norestart`), que es el único paso que pide elevación. No conviene incluir el runtime dentro del instalador de Voca: lo engorda y queda desactualizado.

Si el tamaño no resulta un problema en las pruebas, B simplifica todo el flujo y es una alternativa razonable.

### Instalación limpia

1. Comprobar Windows 10 u 11 x64.
2. Detectar el runtime (opción A).
3. Copiar los archivos a `%LOCALAPPDATA%\Programs\Voca`.
4. Generar `ar.voca.desktop.json` y escribir las dos claves de `HKCU`.
5. Registrar la desinstalación en `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Voca`.
6. Al terminar, ofrecer abrir la ficha de la extensión (cuando exista una pública) o las instrucciones.

Sin acceso directo obligatorio: Voca la inicia el navegador. Un acceso directo a `Voca.exe` abriría una ventana sin reproductor conectado, así que es preferible no crearlo, o que abra las instrucciones.

No se agrega telemetría de instalación ni comprobación de actualizaciones en segundo plano: sería una solicitud automática nueva, que el modo local no admite sin una opción propia.

### Actualización

- Mismo `AppId` y misma carpeta: el instalador nuevo reemplaza al anterior.
- `Voca.exe` está en uso mientras el navegador lo tenga abierto. El instalador tiene que detectarlo (Restart Manager o un mutex con nombre que Voca cree al iniciar) y pedir cerrar la ventana de Voca. El navegador la vuelve a iniciar al hacer clic en el icono.
- Volver a escribir el manifiesto y las claves en cada actualización, por si cambió el origen permitido.
- No tocar `%LOCALAPPDATA%\Voca`.

### Conservación de datos

Los datos viven fuera de la carpeta de instalación y el instalador no los toca nunca:

```text
%LOCALAPPDATA%\Voca\Lyrics\youtube-music\   letras, ajustes, procedencia
%LOCALAPPDATA%\Voca\privacy.json            elecciones de privacidad
%LOCALAPPDATA%\Voca\account.bin             sesión cifrada con DPAPI
%LOCALAPPDATA%\Voca\appearance.json, window.txt
```

`appsettings.json` junto a `Voca.exe` es configuración de la instalación (dirección de Voca Cloud, restricciones del equipo). En una actualización hay que conservarlo si fue modificado, porque puede contener restricciones administrativas: reemplazarlo en silencio las levantaría.

Actualizar a 0.4.0 no migra `privacy.json`: lo hace Voca al abrir, de forma restrictiva (ver [Privacy Hardening](../architecture/privacy-hardening.md#estados-del-consentimiento)).

### Desinstalación limpia

- Cerrar Voca si está abierta.
- Borrar la carpeta de instalación y la entrada de desinstalación.
- Borrar las claves `NativeMessagingHosts\ar.voca.desktop` de Chrome y de Edge **solo si apuntan a esta instalación**. Si apuntan a otra ruta (una instalación de desarrollo), dejarlas.
- Preguntar si también se borran los datos de `%LOCALAPPDATA%\Voca`, con la opción por defecto en **conservar**. Aclarar que borrar la sesión local no la revoca en el servidor ni elimina la cuenta, y que la extensión se quita aparte desde el navegador.
- Si `VOCA_LYRICS_DIRECTORY` redirige los datos, el desinstalador no los busca: lo informa.

### Instalaciones anteriores

Antes de escribir, leer las claves existentes de `HKCU`:

| Caso | Acción |
| --- | --- |
| No hay clave | Instalación limpia. |
| Apunta a la carpeta del instalador | Actualización. |
| Apunta a otra carpeta (ZIP manual o desarrollo) | Avisar que Chrome o Edge pasarán a usar la versión instalada y pedir confirmación. No borrar la carpeta anterior. |
| Apunta a un archivo que ya no existe | Reemplazar sin preguntar. |

Los datos de una instalación por ZIP ya están en `%LOCALAPPDATA%\Voca`, así que se conservan sin migración.

### Firma de código

Sin firma, SmartScreen muestra «Windows protegió su PC» y el navegador puede marcar la descarga. Opciones:

| Opción | Costo y requisitos | Observaciones |
| --- | --- | --- |
| Azure Trusted Signing (Artifact Signing) | Suscripción mensual baja. Requiere validar la identidad; la disponibilidad para personas físicas depende del país y hay que confirmarla para Argentina. | Certificados de vida corta, se integra con `signtool`. Reputación asociada a la identidad validada. |
| Certificado OV de una autoridad comercial | Pago anual. Desde 2023 la clave tiene que estar en hardware (token o HSM). | SmartScreen construye reputación con el tiempo. |
| Certificado EV | Más caro, mismo requisito de hardware. Suele exigir una organización registrada. | Reputación inmediata en la práctica, aunque Microsoft ya no lo garantiza. |
| Sin firma | Gratis. | Advertencias en cada descarga. Aceptable solo para pruebas cerradas. |

Hay que firmar `Voca.exe`, `Voca.dll` y el instalador, con sello de tiempo. La clave no se guarda en el repositorio. **Pendiente de decisión del responsable**: qué opción, a nombre de quién y con qué presupuesto.

### Integración con Voca.Web

- `web/src/config/distribution.ts` ya tiene `version` y `desktop.url`. La URL pasaría del ZIP al instalador (`Voca-Setup-<versión>-x64.exe`) en el release de GitHub.
- Publicar el SHA-256 junto a la descarga.
- La sección de descargas reemplaza los pasos de PowerShell por «descargar, instalar, agregar la extensión». El ZIP puede seguir disponible como alternativa avanzada.
- `extension.chromeWebStore.url` se completa cuando exista la ficha pública. Hasta entonces la web no puede ofrecer el flujo completo.

## Herramientas evaluadas

| Herramienta | A favor | En contra |
| --- | --- | --- |
| **Inno Setup** | Gratuito y maduro. Instalación por usuario sin elevación de serie (`PrivilegesRequired=lowest`). Registro, detección de versiones anteriores, desinstalador y cierre de aplicaciones en uso con pocas líneas. Script legible y versionable. Se integra con `signtool`. | Genera un `.exe`, no un MSI: menos cómodo para despliegue corporativo por directivas. Lógica propia en Pascal Script. |
| WiX Toolset (MSI) | Estándar para empresas, reparación y directivas de grupo. | Curva alta. Las instalaciones por usuario sin elevación en MSI tienen particularidades. Desde la versión 6 exige una cuota de mantenimiento para uso comercial. Encadenar el runtime requiere un bundle (Burn). |
| MSIX | Instalación y desinstalación limpias, actualizaciones integradas. | Exige firma sí o sí. El registro y el sistema de archivos están virtualizados: las claves de `NativeMessagingHosts` no quedan visibles para Chrome ni Edge sin soluciones frágiles. **Descartado.** |
| Velopack o Squirrel | Actualización automática muy simple. | Están pensados para aplicaciones que se actualizan solas consultando un servidor: es una solicitud automática nueva. Las rutas con versión complican la ruta estable que necesita el manifiesto nativo. |
| winget | Canal de distribución adicional. | No reemplaza al instalador: lo necesita. Se puede sumar después. |

## Recomendación

**Inno Setup, instalación por usuario, dependiente del runtime con detección (opción A), firmado.** Es la opción con menos piezas para lo que Voca necesita: copiar archivos, escribir dos claves de `HKCU`, generar un JSON y desinstalar limpio.

Entregables de la etapa:

1. `installer/Voca.iss` y `scripts/Empaquetar-Instalador.ps1` (publica Desktop, compila el instalador, calcula el SHA-256).
2. Lógica compartida con `Registrar-Voca.ps1` para derivar y verificar el ID a partir de la clave pública.
3. Mutex con nombre en `Voca.exe` para detectar la aplicación en uso.
4. Pruebas en máquina limpia: instalar, actualizar desde ZIP y desde instalador, desinstalar conservando y borrando datos, con y sin runtime, Chrome y Edge.
5. Actualización de `distribution.ts`, del README y de la ficha de Chrome Web Store con los pasos nuevos.

## Decisiones que necesita el responsable

- Firma de código: opción, titular y presupuesto.
- Runtime: dependiente (A) o autocontenido (B).
- Si Edge se atiende con la extensión de Chrome Web Store o con una publicación propia en Edge Add-ons.
- Si el ZIP sigue ofreciéndose en la web.
- Dónde se alojan los instaladores (releases de GitHub, como hoy, u otro origen).
