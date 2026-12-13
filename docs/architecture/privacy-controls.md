# Voca Privacy Controls

Centro de privacidad de Voca Desktop. Permite decidir qué servicios externos usa el escritorio y administrar lo que Voca guardó en la PC, sin editar archivos de configuración. Se abre desde el menú del logo, opción **Privacidad**.

La extensión del navegador no cambia: sigue sin hacer solicitudes de red y sin permisos nuevos. Todo lo que sale a internet sale del escritorio, y ahí se controla.

![Servicios externos](../images/privacy/privacidad-01-inicio.png)

## Piezas

| Pieza | Archivo | Qué hace |
| --- | --- | --- |
| `PrivacySettings` | `desktop/Privacy.cs` | Lo que la persona eligió. Cada opción es `bool?`: `null` significa «todavía no eligió». |
| `PrivacyLimits` | `desktop/Privacy.cs` | Restricciones administrativas leídas de `appsettings.json` y de variables de entorno. Solo restringen. |
| `PrivacyStore` | `desktop/Privacy.cs` | Lee y escribe `privacy.json` con versión de formato, recuperación y escritura atómica. |
| `PrivacyService` | `desktop/Privacy.cs` | Combina preferencias y restricciones en las capacidades efectivas que consulta el resto de la app. Avisa los cambios con `Changed`. |
| `PrivacyGate` | `desktop/Privacy.cs` | `DelegatingHandler` puesto en cada `HttpClient`. Rechaza la solicitud si el servicio no está permitido y cancela las que estén en curso cuando se desactiva. |
| `LyricsStorage` | `desktop/Privacy.cs` | Cuenta y borra, de forma selectiva, los archivos que Voca guardó en la carpeta de letras. |
| `FirstRunViewModel`, `FirstRunWindow` | `desktop/FirstRunViewModel.cs`, `desktop/FirstRunWindow.xaml` | El asistente de primera ejecución. |
| `PrivacyViewModel`, `PrivacyWindow` | `desktop/PrivacyViewModel.cs`, `desktop/PrivacyWindow.xaml` | La ventana. Reutiliza `AppearanceService` y `AccountService` para apariencia y cuenta. |

`Program.cs` crea un único `PrivacyService` y lo pasa a la ventana, a `LyricsSearch`, a `RatingWindow` y a los cuatro `PrivacyGate`.

## Archivo `privacy.json`

Se guarda en `%LOCALAPPDATA%\Voca\privacy.json`. Si está definida `VOCA_LYRICS_DIRECTORY`, se guarda en esa carpeta, igual que el resto de los archivos de usuario.

```json
{
  "version": 1,
  "origin": "new",
  "vocaCloud": true,
  "autoSearch": null,
  "lrclib": false,
  "confirmedAtUtc": "2026-12-12T15:04:05Z",
  "disclosure": 1
}
```

- `version`: versión del formato. Hoy es 1.
- `origin`: `new` si la primera ejecución con este archivo fue una instalación limpia, `legacy` si ya había datos de Voca (ventana, apariencia, sesión o letras). Se escribe una sola vez.
- `vocaCloud`, `autoSearch`, `lrclib`: `true`, `false` o `null`. `null` es «sin elegir».
- `confirmedAtUtc`: cuándo la persona terminó el asistente o confirmó sus elecciones en la ventana. Falta si nunca lo hizo.
- `disclosure`: versión de la divulgación que la persona tenía delante cuando terminó de elegir. `null` mientras falte alguna elección. Ver [versión de la divulgación](#versión-de-la-divulgación).

El archivo no contiene identificadores de la persona, de la instalación ni de las canciones.

Reglas de lectura y escritura:

- Sin archivo: se crea en el acto con el origen detectado y las tres opciones en `null`, y se abre el asistente.
- Campo ausente: `null`. Campo con un tipo inválido: `false`.
- Sin el campo `disclosure` (archivos anteriores a ese campo): vale 1 si las tres opciones estaban elegidas, `null` si no. Con un valor ilegible: ninguna versión conocida, se vuelve a preguntar.
- Archivo ilegible, versión desconocida u origen inválido: recuperación restrictiva. Los tres servicios quedan apagados, la ventana lo avisa y el archivo dañado no se pisa hasta que la persona cambie algo.
- La escritura va a un archivo temporal en la misma carpeta y se mueve sobre el definitivo. Si falla, la preferencia vale para la sesión y la ventana avisa que no se pudo guardar.

## Precedencia

De mayor a menor:

1. Variables de entorno: `VOCA_CLOUD=off`, `VOCA_LRCLIB=off`, `VOCA_AUTO_SEARCH=off`.
2. `appsettings.json` junto a `Voca.exe`: `"VocaCloud": { "Enabled": false }`, `"Lrclib": { "Enabled": false }`, `"Privacy": { "AutoSearch": false }`.
3. Preferencia de la persona en `privacy.json`.
4. Sin elección: desactivado. Ver [First Run Experience](#first-run-experience).

Las dos primeras son restricciones administrativas. Solo pueden apagar: ninguna variable ni clave enciende algo que la persona apagó, y la persona no puede encender algo restringido. En la ventana, una opción restringida aparece bloqueada con la leyenda «Desactivado por la configuración de este equipo».

Si `appsettings.json` está dañado, Voca Cloud queda desactivado, como antes. Las restricciones de LRCLIB y de búsqueda automática de ese archivo no se pueden leer y no se aplican. Las variables de entorno sí.

## Capacidades efectivas

El código no consulta las preferencias sueltas, consulta estas propiedades de `PrivacyService`:

| Capacidad | Condición | Controla |
| --- | --- | --- |
| `Lrclib` | LRCLIB permitido y activado | Búsquedas y descargas directas en LRCLIB |
| `Community` | Voca Cloud permitido y activado | Ver valoraciones, valorar, reportar |
| `Catalog` | `Community` y `Lrclib` | Resolver una canción en el catálogo y pedir la actualización de una versión |
| `AutoSearch` | Búsqueda automática permitida y activada, y `Lrclib` | Buscar sola al empezar una canción sin letra |
| `Account` | Voca Cloud no restringido, y sin consentimiento pendiente sobre Voca Cloud | Iniciar sesión, renovar la sesión, perfil |

Dependencias entre opciones:

- **El catálogo depende de LRCLIB.** Al resolver una canción o actualizar una versión, es el servidor de Voca quien consulta a LRCLIB, y la letra elegida se descarga de LRCLIB. La API no tiene un modo que evite esa consulta, así que con LRCLIB desactivado el escritorio no consulta el catálogo. Valorar y reportar letras ya guardadas sigue disponible.
- **La búsqueda automática depende de LRCLIB.** Sin LRCLIB no hay dónde buscar.
- **La búsqueda manual no depende de la automática.** Con la automática desactivada, **Buscar letra** sigue funcionando: es una búsqueda que la persona autoriza cada vez.
- **La cuenta es un flujo aparte.** Desactivar Voca Cloud por preferencia no cierra la sesión. La sesión se detiene con **Cerrar sesión**. La ventana lo explica.

## Matriz de comportamiento

| Voca Cloud | Búsqueda automática | LRCLIB | Al empezar una canción sin letra | «Buscar letra» | Valoraciones y reportes | Letras guardadas y «Vincular .lrc» |
| --- | --- | --- | --- | --- | --- | --- |
| Sí | Sí | Sí | Consulta el catálogo y, si no responde, LRCLIB | Catálogo y LRCLIB | Disponibles | Funcionan |
| Sí | No | Sí | Nada | Catálogo y LRCLIB | Disponibles | Funcionan |
| No | Sí | Sí | Solo LRCLIB | Solo LRCLIB | Ocultos | Funcionan |
| No | No | Sí | Nada | Solo LRCLIB | Ocultos | Funcionan |
| Sí | Sí o No | No | Nada | Desactivado, con aviso | Disponibles para letras ya guardadas, sin «actualizar» | Funcionan |
| No | Sí o No | No | Nada | Desactivado, con aviso | Ocultos | Funcionan |

Mientras falte la elección inicial, todo se comporta como la última fila. En ningún caso se borra una letra, un ajuste o una preferencia por cambiar una opción.

Al desactivar una opción con una operación en curso, la búsqueda se cancela, la lista de candidatas pendientes se descarta y la ventana de búsqueda o de valoración abierta se cierra.

![LRCLIB desactivado](../images/privacy/privacidad-05-lrclib-desactivado.png)

![Ventana principal sin búsquedas](../images/privacy/privacidad-06-ventana-sin-busquedas.png)

## Puntos de salida

Todas las solicitudes del escritorio pasan por un `HttpClient` con `PrivacyGate`:

| Cliente | Destino | Se permite si | Operaciones |
| --- | --- | --- | --- |
| `lrclib` | LRCLIB | `Lrclib` | Búsqueda automática y manual, descarga de la letra elegida |
| `cloudHttp` | Voca.Api, catálogo | `Catalog` | Resolver canción |
| `ratingsHttp` | Voca.Api, valoraciones | `Community`; la ruta `/lyrics/refresh` exige `Catalog` | Ver valoraciones, valorar, quitar voto, reportar, actualizar versión |
| `accountHttp` | Voca.Api, cuenta | `Account` | Perfil, cambio de nombre visible |

Además de la compuerta, cada función comprueba la capacidad antes de intentar: `LyricsSearch` no arma la solicitud, el menú oculta lo que no se puede usar y `RatingWindow` explica qué hay que activar. La compuerta es la segunda barrera, por si una ruta nueva se olvida de preguntar.

Una solicitud bloqueada lanza `PrivacyBlockedException`. `VocaCloudClient` la trata como «sin respuesta» sin activar su pausa por fallas.

Límite conocido: el canal de OpenID Connect que canjea y renueva tokens usa su propio cliente HTTP y no pasa por `PrivacyGate`. Se controla por encima: sin `Account` la sesión no se restaura ni se ofrece **Iniciar sesión**.

No hay telemetría, publicidad ni rastreadores, y esta etapa no agrega ninguno.

## Almacenamiento local

![Almacenamiento local](../images/privacy/privacidad-02-almacenamiento.png)

La ventana muestra la cantidad de letras, el espacio usado, la cantidad de ajustes de sincronización, la ubicación y un botón para abrir la carpeta.

`LyricsStorage` solo considera archivos del primer nivel de la carpeta de letras cuyo nombre sea de Voca: `<22 hexadecimales>.lrc`, `.json` y `.offset` (ID de video codificado), y `<ID de 11 caracteres>.lrc` del formato 0.1. Cualquier otro archivo o subcarpeta se ignora.

| Acción | Borra | Conserva |
| --- | --- | --- |
| Eliminar letras descargadas | Los `.lrc` que empiezan con la marca `[voca-lrclib-id:` y su `.json` | Copias importadas, ajustes |
| Eliminar copias importadas | Los demás `.lrc` de Voca y su `.json` | Descargadas, ajustes y **el archivo original** que se vinculó, que nunca estuvo en esta carpeta |
| Eliminar ajustes | Los `.offset` | Las letras |
| Restablecer apariencia | Vuelve `appearance.json` a los valores iniciales | Tamaño y posición de la ventana |

Cada acción pide una confirmación propia dentro de la ventana, con la cantidad exacta de archivos y la aclaración de que no se puede deshacer. Ninguna toca `account.bin`, `privacy.json`, la sesión ni la cuenta del servidor.

![Confirmación](../images/privacy/privacidad-04-confirmacion.png)

Después de borrar, la ventana principal recarga la canción actual. Una letra recién borrada no se vuelve a descargar sola en esa misma canción.

## Cuenta y legal

![Cuenta e información legal](../images/privacy/privacidad-03-cuenta-y-legal.png)

La sección de cuenta no duplica **Mi cuenta**: muestra el estado y da acceso a consultar la cuenta (abre **Mi cuenta**), cerrar sesión y eliminar la cuenta (abre la página de Voca.Api en el navegador, como hasta ahora). Explica que borrar archivos de la PC no cambia nada en el servidor y que eliminar la cuenta no borra archivos de la PC. No habilita el registro.

La sección legal enlaza a `https://voca.lacasadelplan.com.ar/privacy` y `/terms`. No muestra versiones ni fechas: los textos son borradores sin aprobar (`web/src/config/legal.ts`) y el escritorio no tiene una fuente confiable de la versión vigente.

## First Run Experience

Voca no consulta ningún servicio externo hasta que la persona elige. Al abrir, si falta una elección, aparece el asistente de primera ejecución.

![Asistente de primera ejecución](../images/privacy/primera-ejecucion-01-bienvenida.png)

`PrivacyService` distingue tres estados por opción (`StateOf`):

| Estado | Significado |
| --- | --- |
| `Unset` | Instalación nueva y la persona no eligió |
| `Legacy` | La instalación ya existía antes de este control y la persona no eligió |
| `Explicit` | La persona eligió, activando o desactivando |

Un valor por defecto o una migración nunca se registran como elección: quedan en `null` hasta que la persona elija.

Cómo se impone:

- `PrivacyLimits.Load` devuelve siempre `RequireConsent`. Ninguna clave de `appsettings.json` ni variable de entorno lo desactiva. Con `RequireConsent`, una opción sin elegir vale como desactivada, y `PrivacyGate` rechaza la solicitud aunque alguna ruta se olvide de preguntar.
- `FirstRunPending` (falta una elección, o `privacy.json` estaba dañado) hace que `LyricsWindow` abra `FirstRunWindow` al cargarse.
- El asistente no escribe nada mientras se marcan opciones. **Guardar y continuar** llama a `Choose`, que guarda las tres decisiones juntas como explícitas, con `confirmedAtUtc`. Recién ahí `PrivacyService.Changed` habilita los servicios elegidos y empieza la búsqueda de la canción en curso.
- Cerrar el asistente no elige nada: todo sigue detenido, la ventana principal avisa «Todavía no elegiste qué puede consultar Voca» y el asistente vuelve en el próximo arranque. La persona también puede elegir desde **Privacidad**; al completar las tres opciones ahí, el asistente se cierra solo.
- La sesión de la cuenta tampoco se restaura hasta que haya una elección sobre Voca Cloud.

Qué muestra (`desktop/FirstRunViewModel.cs`, `desktop/FirstRunWindow.xaml`):

- Qué lee la extensión del reproductor y que eso queda dentro del equipo.
- Las tres opciones, con los mismos textos que la ventana de privacidad (`PrivacyCopy`), todas desactivadas. Nada viene premarcado. **Activar todo** solo marca: no guarda.
- Un resumen, antes de guardar, de qué va a consultar Voca con lo marcado.
- Enlaces a la Política de Privacidad y a los Términos de Uso, que se pueden abrir sin que eso cuente como elección.
- Las opciones restringidas por el equipo aparecen bloqueadas y se guardan como desactivadas.

![Opciones marcadas](../images/privacy/primera-ejecucion-02-opciones.png)

Instalaciones anteriores: ven el mismo asistente con otro encabezado («Voca ahora te pregunta antes»). Lo que antes se consultaba sin preguntar queda detenido hasta que elijan. Las letras guardadas, los ajustes y la apariencia no cambian.

![Instalación anterior](../images/privacy/primera-ejecucion-03-instalacion-anterior.png)

![Ventana principal en espera](../images/privacy/primera-ejecucion-04-ventana-en-espera.png)

Relación con la extensión:

- La extensión tiene su propia pantalla de divulgación: no lee el reproductor ni abre Voca Desktop hasta que la persona acepta ahí. Son dos decisiones separadas: la extensión pregunta por la lectura y el paso local al escritorio, y el asistente pregunta por las consultas a servicios externos. Ver [la auditoría de la extensión](../chrome-web-store.md#divulgación-y-consentimiento).

### Versión de la divulgación

`PrivacyService.DisclosureVersion` (hoy 1) identifica lo que Voca informa antes de pedir una elección: qué lee la extensión y qué recibe cada servicio, es decir los textos de `PrivacyCopy` y del asistente. Es un número interno del escritorio. No es la versión de la Política de Privacidad ni la de la divulgación de la extensión (`DISCLOSURE` en `browser/background.js`), que se llevan por separado.

- Se guarda en `privacy.json` recién cuando la persona termina de elegir las tres opciones, en el asistente o en **Privacidad**. Los dos muestran los mismos textos.
- Al abrir, si la versión guardada es distinta de la vigente, esas elecciones dejan de valer: todo queda como sin elegir, no sale ninguna consulta y el asistente vuelve a preguntar con el encabezado «Volvé a revisar tu privacidad» y las opciones sin marcar. El archivo no se modifica hasta la nueva elección, que guarda la versión vigente.
- Cuándo subirla: cuando cambie qué datos se leen o se envían, a quién, o para qué. Un cambio de redacción que no altera las prácticas no la sube.

## Pruebas

`dotnet run --project tests/wpf/SearchChecks.csproj` incluye `tests/wpf/PrivacyChecks.cs`, con proveedores simulados y carpetas temporales:

- Persistencia, origen nuevo o previo, escritura atómica, archivo dañado, campos inválidos.
- Precedencia de variables de entorno y `appsettings.json` sobre la preferencia.
- Consentimiento requerido: nada se permite hasta elegir o confirmar, y ninguna configuración lo desactiva.
- La compuerta no deja pasar solicitudes con el servicio apagado y cancela las que están en curso.
- Con cada servicio apagado, los contadores de solicitudes de los proveedores simulados quedan en cero, en búsqueda automática y manual.
- Sin servicios externos, las letras guardadas, la importación de `.lrc` y los ajustes siguen funcionando.
- Borrado selectivo: descargadas, importadas y ajustes por separado; el archivo original y los archivos ajenos quedan intactos.
- La ventana: interruptores, bloqueo administrativo, confirmaciones, cancelación, cuenta.
- La versión de la divulgación: se guarda al terminar de elegir, los archivos sin el campo cuentan como la primera, y una versión distinta o ilegible detiene todo y vuelve a preguntar.
- El asistente (`tests/wpf/FirstRunChecks.cs`): se abre solo en instalaciones nuevas y anteriores, sin opciones premarcadas; cero solicitudes mientras espera; cerrar no autoriza; **Activar todo** no guarda; al continuar se guardan elecciones explícitas y empieza la búsqueda; no reaparece; restricciones del equipo; archivo dañado; cierre al elegir desde Privacidad.
- El resto de la suite (búsqueda, sincronización, menú, cuenta, valoraciones, apariencia) sigue pasando con el servicio de privacidad conectado.
