# Instalador de Voca para Windows

Instalador oficial de Voca Desktop: `Voca-Setup-<versión>-x64.exe`, hecho con [Inno Setup](https://jrsoftware.org/isinfo.php). Instala por usuario, sin permisos de administrador, registra Native Messaging en Chrome y Edge para la extensión oficial de Chrome Web Store e incluye .NET Desktop Runtime 10. Decisiones, flujos y validación: [docs/deployment/windows-installer.md](../docs/deployment/windows-installer.md).

## Estructura

```text
installer/
├── Voca.iss                      script del instalador (asistente, registro, actualización, desinstalación)
├── assets/                       icono e imágenes del asistente, generados desde web/public/favicon.svg
├── text/                         «Acerca de Voca» en español e inglés (página 2 del asistente)
└── scripts/
    ├── VocaInstaller.psm1        versión, identidad de tienda, herramientas, firma y validación del contenido
    ├── Generar-Recursos.ps1      vuelve a dibujar assets/ desde el logotipo oficial
    └── Comparar-Runtime.ps1      mide las modalidades autocontenida y dependiente del runtime
scripts/Empaquetar-Instalador.ps1 punto de entrada: publica, valida, compila, firma y calcula el SHA-256
tests/installer.test.mjs          pruebas estáticas y de artefactos (Node)
tests/installer/Probar-Instalador.ps1   instalación, actualización y desinstalación reales en un entorno aislado
```

## Requisitos para compilar

| Herramienta | Versión | Para qué |
| --- | --- | --- |
| Windows x64 | 10 u 11 | Compilar y probar. |
| .NET SDK | 10 | Publicar Voca Desktop (`dotnet publish`). |
| Inno Setup | 6.7.0 o posterior | Compilar el instalador. Se verificó con 6.7.4. |
| PowerShell | 7 o Windows PowerShell 5.1 | Scripts. El SHA-256 coincide entre ambos. |
| Windows SDK (`signtool.exe`) | cualquiera reciente | Solo para firmar. |
| Node.js | 24 | Solo para `tests/installer.test.mjs` y el ZIP de la extensión. |

El script **no descarga ni instala herramientas**. Busca Inno Setup en el registro y en las carpetas habituales; si está en otro lugar, indicá `-InnoSetup C:\ruta\ISCC.exe` o la variable `VOCA_ISCC`. La restauración de NuGet sí puede descargar los paquetes del runtime de .NET la primera vez, como cualquier `dotnet publish`.

**Licencia de Inno Setup.** Gratuito, también para uso comercial, con las condiciones de su [licencia](https://jrsoftware.org/files/is/license.txt): conservar los avisos de copyright y no presentarlo como propio. El instalador generado mantiene la información de Inno Setup en su ventana «Acerca de». No hay cuotas ni registro. (Revisado el 13 de diciembre de 2026 con la licencia incluida en 6.7.4.)

## Compilar

```powershell
.\scripts\Empaquetar-Chrome.ps1        # opcional: si existe, se valida que su versión coincida
.\scripts\Empaquetar-Instalador.ps1
```

Salida en `artifacts\installer\`:

| Archivo | Contenido |
| --- | --- |
| `Voca-Setup-<versión>-x64.exe` | Instalador. |
| `SHA256SUMS.txt` | `<sha256>  Voca-Setup-<versión>-x64.exe`, formato de `sha256sum`. |
| `Voca-Setup-<versión>-x64.json` | Versión, tamaño, SHA-256, firma, runtime incluido, ID y origen de la extensión, responsable, herramientas y la lista de archivos instalados con su SHA-256. |
| `payload\self-contained\` | La publicación que se empaquetó. |

El script informa versión, ruta, tamaño, SHA-256, modalidad de .NET, estado de firma y validaciones.

### De dónde sale cada valor

Ningún dato de producto se escribe a mano en el instalador:

| Valor | Fuente | Validación |
| --- | --- | --- |
| Versión | `<Version>` de `desktop/Voca.Desktop.csproj` | Igual a `browser/manifest.json`, al ZIP de Chrome si existe, a `Voca.dll` publicado y al recurso de versión del instalador. |
| ID de la extensión | `scripts/chrome-web-store.json` | Se deriva de la clave pública con el mismo cálculo que `Registrar-Voca.ps1` y tiene que coincidir con `itemId`. Se rechaza el ID de desarrollo. |
| Responsable (Publisher) | `operator.name` de `web/src/config/legal.ts` | Sin un nombre confirmado no compila. |
| Enlace de Chrome Web Store | `extension.chromeWebStore.url` de `web/src/config/distribution.ts` | `null` hoy: el asistente informa que la publicación está pendiente. Si se completa, tiene que ser `https://chromewebstore.google.com/detail/<nombre>/<itemId>`. |
| Fecha de los archivos | Último commit de Git (UTC) | Hace reproducible el SHA-256. |

### Validaciones del contenido

`Test-Payload` (en `VocaInstaller.psm1`) rechaza la compilación si falta `Voca.exe`, `Voca.dll`, `appsettings.json` o `Voca.runtimeconfig.json`; si `appsettings.json` difiere de `desktop/appsettings.json`; si la publicación no es la modalidad pedida o no usa .NET 10; si aparece algún archivo de datos o secretos (`*.pdb`, `*.pfx`, `*.pem`, `*.key`, `.env`, `appsettings.*.json`, `privacy.json`, `account.bin`, `window.txt`, `*.lrc`, manifiestos nativos, registros, enlaces); y si los archivos propios contienen el ID de desarrollo o patrones de claves privadas y tokens. Los patrones no reemplazan una revisión.

### Reproducibilidad

Con el mismo commit, la misma versión del SDK y de Inno Setup, el SHA-256 es idéntico entre ejecuciones y entre PowerShell 5.1 y 7 (verificado). `dotnet publish` es determinista (`Deterministic`, `ContinuousIntegrationBuild`) y los archivos entran con la fecha del último commit. Un commit nuevo cambia la fecha y, por lo tanto, el hash.

## Modalidad de .NET

Por defecto, **autocontenida** (`-Runtime SelfContained`). `-Runtime FrameworkDependent` genera el paquete dependiente del runtime en `artifacts\installer\evaluation\framework-dependent\`, solo para evaluación: detecta .NET Desktop Runtime 10 x64 y, si falta, ofrece la página oficial de Microsoft. Comparación y decisión en la [guía de despliegue](../docs/deployment/windows-installer.md#net-10-autocontenido).

Sin trimming ni archivo único: WPF no admite trimming de forma segura. Solo se limitan los recursos satélite a español e inglés (`SatelliteResourceLanguages=en;es`).

## Firma Authenticode

Sin configuración, el instalador queda **sin firma** y el script lo dice: `SIN FIRMA (solo pruebas)`. Windows SmartScreen va a mostrar «Windows protegió su PC» y el navegador puede advertir al descargarlo. No se simulan certificados.

Para firmar, definir antes de compilar (nada se guarda en el repositorio):

| Variable | Uso |
| --- | --- |
| `VOCA_SIGN_TIMESTAMP_URL` | Servicio de sello de tiempo RFC 3161 del proveedor. Obligatoria. |
| `VOCA_SIGN_CERT_SHA1` | Huella del certificado en el almacén del usuario. La clave privada puede estar en un token o HSM. |
| `VOCA_SIGN_DLIB` y `VOCA_SIGN_DLIB_METADATA` | Alternativa para un servicio de firma en la nube compatible con `signtool /dlib` (por ejemplo, Artifact Signing de Azure). |
| `VOCA_SIGNTOOL` | Ruta de `signtool.exe`, si no está en el Windows SDK. |

Con firma, el script firma `Voca.exe` y `Voca.dll` antes de empaquetar, Inno Setup firma el instalador y el desinstalador (`SignedUninstaller=yes`), y se verifica con `Get-AuthenticodeSignature` que cada firma sea válida y tenga sello de tiempo. La contratación del certificado o del servicio está fuera de esta etapa.

## Parámetros del instalador

Además de los de [Inno Setup](https://jrsoftware.org/ishelp/index.php?topic=setupcmdline) (`/SILENT`, `/VERYSILENT`, `/DIR=`, `/LANG=es|en`, `/LOG=`):

| Parámetro | Efecto |
| --- | --- |
| `/REPLACENATIVEHOST` | En modo silencioso, reemplaza el registro de Chrome o Edge que apunta a **otra** instalación válida de Voca. Sin él, se conserva. En modo interactivo se pregunta. |
| `/ALLOWDOWNGRADE` | Permite instalar una versión anterior sobre una más nueva. Sin él, se bloquea. |
| `/DELETEUSERDATA` (desinstalador) | En modo silencioso, borra los datos propios de Voca. Sin él, se conservan. En modo interactivo se pregunta, con «Conservar» como opción predeterminada. |

Usá una ruta absoluta de una unidad local fija, sin enlaces ni puntos de reanálisis. La instalación nueva requiere una carpeta vacía o inexistente. Para actualizar usá la ubicación registrada. Se rechazan las rutas que se superponen con los datos, incluso si solo cambia la capitalización. El borrado opcional reconoce los formatos de Desktop y conserva nombres dudosos. Ver [controles y límites de la etapa 5.1](../docs/deployment/windows-installer-hardening.md).

Una falla antes de copiar o una cancelación devuelve un código de error de Inno Setup. Después de copiar, `10` indica fallo de registro con recuperación verificada y `11` indica recuperación parcial. Consultá el archivo de `/LOG=`, cerrá Voca y repetí la instalación en su ubicación original. Si otro programa cambió la asociación, verificá qué instalación querés registrar antes de autorizar un reemplazo.

## Pruebas

```powershell
node --test tests/installer.test.mjs
.\tests\installer\Probar-Instalador.ps1
```

- `tests/installer.test.mjs`: sin elevación ni HKLM, AppId fijo, únicas escrituras de registro, host y origen, ausencia del ID de desarrollo, red y descargas, privacidad, versión de una sola fuente, mensajes en ambos idiomas, identidad de tienda y, si existe el instalador, SHA-256, información de compilación y contenido.
- `tests/installer/Probar-Instalador.ps1`: compila la **variante de prueba** (mismo `.iss` y misma publicación, con otro AppId, otra raíz del registro bajo `HKCU\Software\VocaInstallerTests` y otra carpeta de datos en `%TEMP%`) y ejecuta instalaciones y desinstalaciones reales, sin elevación. No toca las claves reales de Chrome y Edge, `%LOCALAPPDATA%\Voca` ni la instalación pública: lo comprueba al principio y al final. Mientras corre aparece unos segundos «Voca (prueba del instalador)» en Aplicaciones instaladas. Resultados en `artifacts\installer\test\resultados.json`; `-KeepFiles` conserva los registros de Setup.

La variante de prueba se genera en `artifacts\installer\test\` con `testVariant: true`. Solo esta variante admite la simulación de errores. El arnés necesita poder crear enlaces simbólicos sin elevación, por ejemplo con el modo de desarrollador ya habilitado. Nunca se distribuye.

## Regenerar los recursos gráficos

```powershell
powershell.exe -NoProfile -File .\installer\scripts\Generar-Recursos.ps1
```

Dibuja con WPF el rectángulo y el trazo de `web/public/favicon.svg` sobre la paleta de Voca Desktop (`#242231`, `#16151F`, acento `#CDB8FA`). Los PNG y el ICO se versionan.
