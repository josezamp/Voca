# Voca Privacy Hardening

Etapa 4 de los controles de privacidad, preparada para la versión 0.4.0. No agrega funciones: corrige casos en los que el comportamiento real no coincidía con lo que Voca informa. Complementa [Voca Privacy Controls](privacy-controls.md) y la [auditoría de la extensión](../chrome-web-store.md).

Estado: implementado y cubierto por pruebas automáticas con proveedores simulados. Falta validarlo con el binario y el paquete reales (ver [riesgos y pendientes](#riesgos-y-pendientes)).

## Hallazgos corregidos

Cada hallazgo se confirmó en el código antes de modificarlo.

| # | Hallazgo confirmado en 0.3.0 | Corrección en 0.4.0 |
| --- | --- | --- |
| 1 | Con Voca Cloud desactivado por preferencia, la sesión guardada se restauraba al abrir, se renovaba, consultaba el perfil y reintentaba sin conexión. «Todo desactivado» no era un modo local. | `PrivacyService.Session` exige Voca Cloud activado. `AccountSession` deja la sesión en pausa y no hace ninguna solicitud por su cuenta. |
| 2 | El canal de OpenID Connect (descubrimiento, canje, renovación) usaba un cliente HTTP propio, fuera de `PrivacyGate`. | `VocaAccountBackend` recibe un `PrivacyGate` como canal de la biblioteca. |
| 3 | La extensión habilitaba la lectura en memoria antes de que IndexedDB confirmara la escritura, y no manejaba errores de apertura, lectura o escritura. | La lectura se habilita solo tras `oncomplete` y una relectura. Los errores dejan la extensión inactiva y la pantalla lo dice. |
| 4 | Decisiones simultáneas (aceptar y retirar) podían resolverse en cualquier orden. | Cola de decisiones con número de revisión: gana la última, y una aceptación superada no habilita nada. |
| 5 | Cualquier objeto con `accepted` y la versión vigente valía como aceptación. | Validación estricta: versión entera vigente, decisión booleana, fecha legible. Lo demás no es aceptación. |
| 6 | Al cortarse el puerto, `relay.js` seguía reenviando con la autorización anterior, y cualquier mensaje distinto de `stop` contaba como autorización. | La autorización vale solo para el puerto vigente. Al cortarse, el relay deja de leer y espera una nueva. Solo acepta `snapshot` y `stop`. |
| 7 | La página podía activar el adaptador del mundo `MAIN` emitiendo los eventos DOM que usaba el relay. | La lectura y su decisión se mudaron al mundo aislado. El script de `MAIN` es una sonda pasiva sin estado. |
| 8 | Un `privacy.json` anterior al campo `disclosure` con las tres opciones elegidas se tomaba como aceptación de la divulgación 1. Uno con `disclosure: null` y opciones elegidas valía tal cual. | Sin versión de divulgación verificable no hay consentimiento: todo se detiene y se vuelve a preguntar. |
| 9 | Un archivo dañado se reemplazaba al primer cambio, sin copia. Una versión de formato futura se aceptaba si era mayor que cero. | El archivo dañado se copia a `privacy.invalid.json` antes de escribir. Una versión de formato distinta de la vigente es inválida. |
| 10 | Los textos decían que desactivar Voca Cloud no afectaba la cuenta, y no avisaban que cerrar sesión se conecta al servidor. | Textos del asistente y de **Privacidad** alineados con el comportamiento. Aviso y confirmación antes de la revocación. |
| 11 | El User-Agent estaba escrito a mano (`Voca/0.3.0`) en cada cliente. | Se arma con la versión del ensamblado. |

## Modo local

Con Voca Cloud, la búsqueda automática y LRCLIB desactivados (o sin elegir), el escritorio no hace ninguna solicitud por su cuenta:

- Ninguna a Voca.Api ni a LRCLIB (ya era así).
- La sesión no se restaura ni se renueva, no se consulta el perfil y no hay reintentos de autenticación.
- No se consultan valoraciones ni el catálogo.

Siguen funcionando las letras guardadas, **Vincular .lrc**, los ajustes de sincronización y la apariencia.

![Modo local](../images/privacy/privacidad-07-modo-local.png)

### Sesión en pausa

`PrivacyService` separa dos capacidades:

| Capacidad | Condición | Qué habilita |
| --- | --- | --- |
| `Session` | Voca Cloud permitido y activado | Lo automático: restaurar, renovar, perfil, reintentos, iniciar sesión |
| `Account` | Voca Cloud no restringido por el equipo y con una elección vigente | Lo que la persona pide: cerrar la sesión guardada, eliminar la cuenta |

`AccountSession` recibe la política (`() => privacy.Session`) y `Program.cs` la conecta a `PrivacyService.Changed`:

- Al desactivar Voca Cloud, `Pause()` cancela reintentos y el inicio de sesión en curso, descarta el token de acceso en memoria y pasa a `AccountState.Paused`. **No borra `account.bin`.**
- Cada paso automático comprueba la política antes de salir y de nuevo al volver. Si una renovación estaba en vuelo cuando se desactivó, el token rotado se guarda (para no perder la sesión) pero no se usa.
- Al reactivar Voca Cloud, la sesión se retoma sola.
- El menú oculta el grupo de la cuenta mientras está en pausa, y **Mi cuenta** se cierra.

### Acciones voluntarias que necesitan conexión

Desactivar un servicio no borra la cuenta ni las credenciales, así que la persona puede seguir administrándolas. Esas acciones avisan antes:

| Acción | Conexión | Aviso |
| --- | --- | --- |
| **Cerrar sesión** con Voca Cloud desactivado | Una solicitud de revocación a Voca.Api | Confirmación previa en **Privacidad**. Si se cancela, no sale nada. |
| **Eliminar cuenta** | La hace el navegador, no Voca | El texto aclara que se abre el navegador y que pide la contraseña. |

![Sesión en pausa y aviso antes de cerrar sesión](../images/privacy/privacidad-08-sesion-en-pausa.png)

La solicitud de revocación va marcada con `PrivacyGate.Requested`. La compuerta de `accountHttp` (`PrivacyGate.Accounts`) solo deja pasar con Voca Cloud desactivado las solicitudes marcadas, y solo si `Account` vale. Ninguna otra ruta marca solicitudes.

## Estados del consentimiento

`PrivacyService.Consent` clasifica lo que hay en `privacy.json`:

| Estado | Cuándo | Efecto |
| --- | --- | --- |
| `New` | Instalación nueva sin elecciones | Todo detenido, asistente de bienvenida |
| `Unverified` | Instalación anterior sin elecciones, o elecciones sin versión de divulgación (`disclosure` ausente o `null`) | Elecciones descartadas en memoria, todo detenido, el asistente explica que no puede comprobar qué información se vio |
| `Current` | Tres elecciones con la divulgación vigente | Valen |
| `Expired` | Elecciones con otra versión de la divulgación | Dejan de valer, se vuelve a preguntar |
| `Invalid` | Archivo ilegible, formato desconocido, origen inválido | Todo apagado, aviso, el archivo no se pisa sin copia |
| `Incomplete` | Alguna elección con la divulgación vigente, pero no las tres | Lo elegido vale, lo demás sigue detenido |

![Preferencias anteriores sin constancia](../images/privacy/primera-ejecucion-05-sin-constancia.png)

Versiones independientes, cada una con su propio ciclo:

| Versión | Dónde | Valor | Sube cuando |
| --- | --- | --- | --- |
| Producto | `desktop/Voca.Desktop.csproj`, `browser/manifest.json` | 0.4.0 | Cada entrega |
| Divulgación del escritorio | `PrivacyService.DisclosureVersion` | 2 | Cambia qué datos se usan, a quién van o para qué |
| Divulgación de la extensión | `DISCLOSURE` en `browser/background.js` | 1 | Cambia qué lee la extensión o a dónde lo pasa |
| Formato de `privacy.json` | `PrivacyStore.Version` | 1 | Cambia la estructura del archivo |
| Política de Privacidad, Términos | `web/src/config/legal.ts` | 1.0.0 (borradores) | Los aprueba el responsable |

La divulgación del escritorio pasó de 1 a 2 porque cambió para qué sirve una opción: Voca Cloud ahora también decide si la sesión se restaura y renueva. Quienes eligieron con la 1 ven el asistente otra vez. La de la extensión no cambió: lee lo mismo y lo pasa al mismo lugar.

`appsettings.json` no puede quitar el requisito de consentimiento, ni válido ni dañado: `PrivacyLimits.Load` devuelve siempre `RequireConsent`.

## Consentimiento de la extensión

`browser/background.js`:

- `transact` resuelve solo en `oncomplete` y rechaza ante error de apertura, `onabort` o `onerror`.
- `save` escribe y relee. `persist` devuelve `saved`, `cleared` o `failed`: si no puede guardar, descarta la base (lo que borra cualquier aceptación anterior) y reintenta; como último recurso borra el registro.
- `decide` encola las decisiones. Un retiro llama primero a `block()`: `stop` a todas las pestañas, estado en memoria borrado, `idle` a Voca Desktop y canal nativo cerrado. Recién después persiste.
- Una aceptación habilita solo si quedó `saved` y sigue siendo la última decisión.
- `publish` descarta todo mensaje de reproducción sin aceptación vigente.
- La respuesta a la pantalla es `{ accepted, stored }`. `disclosure.js` muestra un texto distinto para cada caso y nunca afirma que se guardó si no fue así. Ante `failed` sugiere desactivar o quitar la extensión desde el navegador.

Datos corruptos (registro con forma inesperada, versión no entera, fecha ilegible) no cuentan como aceptación y se reemplazan en la próxima decisión.

## Relay y frontera con la página

- `browser/relay.js` (mundo aislado) es quien lee. `allowed` solo lo enciende el mensaje `snapshot` del puerto vigente. `start()` agrega las escuchas del elemento multimedia y un intervalo de 1 s; `stop()` quita todo y borra el estado.
- Al desconectarse el puerto (worker reiniciado, extensión recargada, desactivada o actualizada), `stop()` corre antes de cualquier reintento. La reconexión no reutiliza la autorización. Si el contexto de la extensión quedó invalidado, no reintenta.
- `browser/youtube-music.ts` (mundo `MAIN`) responde `voca-probe` con `voca-probe-result`. No tiene estado, temporizadores ni escuchas de reproducción. El relay acepta la respuesta solo de forma sincrónica durante su propio pedido.
- No hay secretos en eventos DOM: no hacen falta, porque ningún evento de la página cambia `allowed`.
- Sin permisos nuevos. El perfil del manifiesto no cambió salvo la versión.

Se descartó inyectar la sonda con `chrome.scripting` (pide un permiso nuevo) y guardar una marca de retiro en otra API de almacenamiento (más superficie para un caso extremo).

## Pruebas

- `node --test tests/browser.test.mjs`: IndexedDB simulada con inyección de fallas (apertura, lectura, escritura, transacción abortada, borrado), decisiones concurrentes, registros corruptos, retiro con y sin persistencia, corte y reconexión del puerto, mensajes desconocidos, eventos sintéticos de la página.
- `dotnet run --project tests/wpf/SearchChecks.csproj`: `tests/wpf/HardeningChecks.cs` cubre los estados del consentimiento, el modo local con sesión guardada (contadores de los proveedores simulados en cero), pausa y reanudación, renovación en vuelo, reintentos, el canal de OpenID Connect y los textos de la ventana.

Todo con proveedores simulados y carpetas temporales. No se usan credenciales ni datos reales.

## Riesgos y pendientes

- **Datos falsos de la página.** La página puede responder a la sonda con datos inventados de su propio reproductor. No activa nada y los datos se validan (relay, worker, escritorio), pero podría hacer que Voca busque la letra de otra canción si las búsquedas están activadas.
- **Falla total del almacenamiento al retirar.** Si no se puede guardar el rechazo, ni descartar la base, ni borrar el registro, y después el worker se reinicia, la aceptación anterior puede volver a leerse. La extensión queda detenida mientras el worker vive y la pantalla ofrece desactivarla o quitarla. No se probó con un navegador real en esa condición.
- **Token rotado en pausa.** Una renovación que ya había salido cuando se desactivó Voca Cloud termina en el servidor. No hay forma de retirarla; no sale ninguna solicitud posterior.
- **`privacy.invalid.json`.** Conserva una sola copia (la última) y no se borra sola.
- **Validación real pendiente.** Observar la red con el binario 0.4.0 en modo local; recargar, desactivar y actualizar el paquete real con YouTube Music abierto. Ver la [lista de publicación](../legal/release-checklist.md).
- **Textos legales.** Los borradores de `/privacy` describen el comportamiento nuevo, sin aprobar.
