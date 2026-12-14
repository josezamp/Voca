# Ficha de Chrome Web Store · English (en, por defecto)

Texto para la pestaña **Store listing** con el idioma **English** seleccionado. Es la ficha por defecto, porque el `default_locale` de la extensión es `en`. La versión en español está en [es.md](es.md). No publicar ni enviar a revisión sin la autorización del responsable. Ver [store/README.md](../README.md).

## Resumen

Sale del paquete, de `browser/_locales/en/messages.json` (`extensionDescription`). No se edita en el panel.

> Synchronized lyrics for YouTube Music™ in a separate window, with the Voca Desktop app for Windows.

## Descripción

Copiar el bloque tal cual, sin las comillas de código. El panel acepta texto plano.

```text
Voca shows the synchronized lyrics of what is playing on YouTube Music™ in a separate Windows window that stays on top of your other apps.

HOW IT WORKS
The extension reads the video identifier, title, artist, duration, position, speed and playback state from the music.youtube.com player and hands them to Voca Desktop, a Windows app installed separately. Voca Desktop shows the lyrics and follows them line by line, through pauses, seeks and song changes.

REQUIREMENTS
• Windows 10 (version 1809 or later) or 11, 64-bit.
• Voca Desktop, from voca.lacasadelplan.com.ar. The installer does not require administrator rights.
• Without Voca Desktop the extension cannot show lyrics and its icon shows "!".
• The Voca Desktop interface is in Spanish.

WHAT YOU CAN DO
• See the current and the next line, or only the lyrics over a transparent background.
• Look up synchronized versions on LRCLIB or link your own .lrc files.
• Shift the lyrics earlier or later by half a second, for each song.
• Choose one of six themes and adjust the font, size, colors and transparency.

PRIVACY
• The extension reads nothing until you accept its disclosure screen. You can withdraw your acceptance from its options.
• It only works on music.youtube.com. It does not read the audio, your Google account, passwords or other tabs, and it makes no network requests: it hands the data to Voca Desktop on your computer.
• Voca Desktop asks you separately before using online services (Voca Cloud and LRCLIB). Until you choose, it does not look up lyrics online.
• No advertising and no sale of data.

YouTube Music is a trademark of Google LLC. Voca is not affiliated with, or endorsed by, Google or YouTube.
```

## Capturas

Subir en este orden desde `store/images/en/`. Las genera `store/scripts/Generar-Ficha.ps1` con la ventana real de Voca Desktop y una canción de demostración original ([store/demo](../demo)). Las capturas de Voca Desktop aclaran que su interfaz está en español.

| Archivo | Texto de la captura |
| --- | --- |
| `01-letras.png` | Synchronized lyrics for YouTube Music™ in a separate window |
| `02-solo-letra.png` | Lyrics-only mode: the current and next line, over whatever you are doing |
| `03-apariencia.png` | Six themes, plus your own font, colors and transparency |
| `04-privacidad.png` | Voca does not look up lyrics online until you choose which services to use |
| `05-divulgacion.png` | The extension reads nothing until you accept |

## Imágenes promocionales (todos los idiomas)

| Campo del panel | Archivo | Tamaño |
| --- | --- | --- |
| Store icon | Sale del paquete (`icons/128.png`) | 128 × 128 |
| Small promo tile | `store/images/promo-440x280.png` | 440 × 280 |
| Marquee promo tile | `store/images/marquee-1400x560.png` | 1400 × 560 |

Sin texto salvo la marca, como recomienda la [guía de imágenes](https://developer.chrome.com/docs/webstore/images).
