# Prácticas de privacidad · propuesta para el panel

Propuesta para la pestaña **Privacy practices** del elemento `hjgmcgedhgcahdnnefepliobgclidfif`. Los valores están en inglés porque el formulario es uno solo para todos los idiomas. **La decide y la carga el responsable**: Claude no la cargó, y nada de esto autoriza a enviar la extensión a revisión.

Cada respuesta tiene que coincidir con la [política de privacidad](https://voca.lacasadelplan.com.ar/privacy), la [pantalla de divulgación](../browser/disclosure.html), la [matriz de datos](../docs/legal/data-matrix.md) y la [descripción de la ficha](listing/en.md). Si cambia el código o la política, revisar todo junto.

> Las etiquetas del panel se citan de memoria. La documentación pública de Chrome no publica el texto exacto de las casillas de datos ni de las certificaciones: hay que cotejarlas con el formulario antes de responder.

## Single purpose

```text
Voca shows synchronized lyrics for the song playing on YouTube Music™ in the Voca Desktop window on the user's Windows computer. The extension only reads the current track and playback position from music.youtube.com, after the user accepts its disclosure screen, and hands them to Voca Desktop through native messaging.
```

## Permission justification

**nativeMessaging**

```text
Sends the current track (video ID, title, artist, duration) and playback state (position, speed, playing or paused) to the Voca Desktop app on the same computer (native host "ar.voca.desktop"), which displays the synchronized lyrics. Clicking the toolbar icon uses the same channel to reopen the Voca window. The browser only lets this extension's official ID connect to that host.
```

**Host permission** (los scripts de contenido en `https://music.youtube.com/*`; el manifiesto no declara `host_permissions`)

```text
The content scripts run only on music.youtube.com, the only site Voca supports. A script in the isolated world waits for the user's acceptance and then follows the page's media element. A passive script in the page's main world only answers that script's request with the player's current video ID, title, artist, duration and position. No other site, tab, cookie or browsing data is accessed, and the extension makes no network requests.
```

## Remote code

Elegir **No, I am not using remote code**. Los cuatro scripts van en el paquete. No hay `eval`, `importScripts`, módulos remotos ni WASM, y `browser/store.mjs` lo verifica en cada empaquetado.

## Data usage

Según la [guía de datos de usuario](https://developer.chrome.com/docs/webstore/program-policies/user-data-faq), lo que se procesa en el propio equipo también se declara. El paso a Voca Desktop por Native Messaging es local, pero la extensión igual maneja esos datos.

| Tipo de datos | Propuesta | Motivo |
| --- | --- | --- |
| Website content | **Marcar** | Título, artista, duración e ID del video que suena, leídos de la página de YouTube Music. |
| Web history | **Marcar (decisión del responsable)** | La extensión no arma un historial. Pero el ID y el título de lo que suena describen qué contenido mira la persona en ese sitio, y Voca Desktop guarda las letras con el ID del video. Declararlo es la opción prudente. Si se deja sin marcar, dejar asentado por qué. |
| User activity | No marcar | No registra clics, teclas, puntero, desplazamiento ni tráfico de red. La posición y el estado son del reproductor, no de la persona. |
| Personally identifiable information | No marcar | La extensión no lee nombre, correo ni cuenta. Las cuentas de Voca viven en Voca Desktop y el inicio de sesión se hace en el navegador, fuera de la extensión. |
| Authentication information | No marcar | No lee contraseñas, cookies ni tokens. |
| Personal communications, Location, Health, Financial and payment information | No marcar | No los trata. |

Las tres certificaciones (no vender los datos a terceros fuera de los usos permitidos, no usarlos ni transferirlos para fines ajenos al propósito único, no usarlos para evaluar solvencia o préstamos) se cumplen con el código actual: **marcar las tres** después de cotejar su texto en el panel.

## Privacy policy

`https://voca.lacasadelplan.com.ar/privacy`

**Bloqueante.** La política 1.0.0 es un borrador sin aprobar (`approved: false` en `web/src/config/legal.ts`). Para enviar a revisión hace falta la versión aprobada y publicada, con la sección de la extensión (`#extension`) alineada con esta propuesta. La [política de uso limitado](https://developer.chrome.com/docs/webstore/program-policies/limited-use) también pide declarar en un sitio propio que el uso de los datos cumple esas restricciones: revisarlo junto con los textos legales.
