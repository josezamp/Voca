# Seguridad del instalador de Windows · etapa 5.1

Revisión del 14 de diciembre de 2026 sobre la versión 0.4.0, aún sin publicar. Se confirmaron los tres hallazgos de la etapa 5 en `installer/Voca.iss`. Se mantienen la instalación por usuario, el consentimiento independiente de Desktop y el origen único `chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/`.

## Borrado opcional

Antes bastaba una extensión de letra o la longitud de un temporal. Ahora se conservan los datos por defecto. Solo una elección explícita o `/DELETEUSERDATA` en modo silencioso permite quitar los siguientes archivos.

| Ubicación bajo la raíz habitual | Nombres reconocidos |
| --- | --- |
| Raíz | `window.txt`, `appearance.json`, `privacy.json`, `privacy.invalid.json`, `account.bin`, `account.bin.tmp` |
| `Lyrics\youtube-music` | ID de 22 dígitos hexadecimales que decodifica a 11 caracteres ASCII de `[A-Za-z0-9_-]`, con `.lrc`, `.json` o `.offset` |
| `Lyrics\youtube-music` | ID histórico de 11 caracteres del mismo alfabeto, solo con `.lrc` |
| Ambas | 32 dígitos hexadecimales seguidos de `.tmp`, formato de los temporales de escritura atómica |

Son las convenciones de `LyricsStorage`, `LocalLyrics`, `PlaybackFrame.ValidId` y los almacenes de preferencias y sesión. No se recorren subcarpetas ajenas ni se siguen enlaces. Solo se quitan carpetas vacías. Se conservan los originales externos importados y se omite el borrado si la raíz se superpone con `VOCA_LYRICS_DIRECTORY` o la ruta resulta dudosa. No hay solicitudes al servidor.

## Destino

La comparación de texto permitía redirecciones. Ahora se normalizan los componentes y se rechazan rutas relativas, raíces de unidad, puntos de reanálisis y ubicaciones que Windows no puede verificar. Se abre el antecesor existente más próximo y se comprueba su [nombre final en Windows](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew). Se verifican permisos sin crear archivos. Se excluyen las dos raíces de datos, sus descendientes y sus antecesores.

La primera instalación exige una carpeta nueva o vacía. La actualización exige la ubicación registrada y controla los enlaces, subdirectorios y ejecutables desconocidos en la publicación plana. Se repiten los controles en la preparación y al comenzar la copia, también en modo silencioso.

## Native Messaging y recuperación

Antes se podía continuar tras fallar la lectura o la retirada del manifiesto y se anunciaba una restauración sin comprobarla. Ahora se revisan las decisiones al cambiar la carpeta, los valores o los manifiestos alternativos. Setup guarda los bytes en memoria, los coteja, retira el manifiesto propio y confirma su ausencia. Redirige las asociaciones elegidas al archivo aún ausente y verifica ambas vistas del registro. Después pide cerrar exclusivamente el ejecutable de esa ubicación y vuelve a consultar los procesos antes de copiar.

El manifiesto nuevo se publica desde un temporal verificado, sin reemplazar un archivo aparecido mientras tanto. Ante error o cancelación se intenta recuperar el estado original, se comparan bytes y valores y se registran los fallos. Se conservan cambios concurrentes detectados, valores ajenos y subclaves. Solo se elimina una [clave vacía](https://jrsoftware.org/inno-setup/documentation/topic_isxfunc_regdeletekeyifempty.htm).

Antes de copiar rigen los códigos de error de Inno Setup. Tras la copia, el código 10 indica fallo con recuperación verificada y el 11 indica recuperación parcial. Los binarios nuevos pueden permanecer instalados. Revisá el log de Setup, cerrá Voca y repetí el instalador en la ubicación original. Confirmá qué instalación debe usar cada navegador antes de autorizar un reemplazo.

## Validación local

Se compiló `Voca.slnx` sin errores. Se observó la advertencia CS8602 en `tests/api/RatingChecks.cs:96`. Se ejecutaron los dos scripts de empaquetado y se verificaron la suma del EXE frente al JSON y a `SHA256SUMS.txt`, los 248 archivos del paquete y el estado Authenticode sin firma. La compilación usó SDK 11.0.101, Desktop Runtime 10.0.16 autocontenido e Inno Setup 6.7.4.

| Prueba | Aprobadas | Fallidas |
| --- | ---: | ---: |
| `node --test tests/installer.test.mjs` con el EXE generado | 12 | 0 |
| `node --test tests/browser.test.mjs tests/chrome-store.test.mjs tests/chrome-registration.test.mjs` | 21 | 0 |
| `tests/installer/Probar-Instalador.ps1` | 72 | 0 |
| `dotnet run --project tests/CoreChecks.csproj` | 16 | 0 |
| `dotnet run --project tests/wpf/SearchChecks.csproj` | 206 | 0 |
| Comprobación adicional de `tests/store-assets.test.mjs` | 5 | 0 |

La variante aislada usa un AppId propio, una rama temporal de HKCU y datos de prueba. Incluye bloqueos reales de lectura y borrado, una actualización con Voca abierta, cambios concurrentes del registro y de un manifiesto externo, cancelación y fallos simulados de escritura, generación y restauración. Se probaron rutas Unicode, enlaces simbólicos, junctions, nombres ajenos e ID inválidos. El resultado por caso se guarda en `artifacts/installer/test/resultados.json`.

## Límites

- Un archivo manual cuyo nombre coincide exactamente con una convención de Desktop puede resultar indistinguible de una copia gestionada, en especial en el formato histórico. Ante la duda, conservá los datos.
- Se admiten rutas absolutas en unidades fijas locales. Se rechazan alias no verificables y también redirecciones legítimas. El instalador solo conoce las variables de entorno disponibles al ejecutarse.
- Las comprobaciones acotan las carreras entre lecturas y escrituras. No hay una transacción atómica entre Windows, el registro y los procesos. El respaldo en memoria se pierde ante un corte de energía o una terminación forzada.
- Siguen pendientes la firma, las pruebas en Windows 10 y 11 limpios con los navegadores reales y la autorización de publicación. Ver la [lista de entrega](../legal/release-checklist.md).
