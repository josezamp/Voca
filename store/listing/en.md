# Ficha de Chrome Web Store · English (en, por defecto)

Texto para la pestaña **Store listing** con el idioma **English** seleccionado. Es la ficha por defecto, porque el `default_locale` de la extensión es `en`. La versión en español está en [es.md](es.md). No publicar ni enviar a revisión sin la autorización del responsable. Ver [store/README.md](../README.md).

## Resumen

Sale del paquete, de `browser/_locales/en/messages.json` (`extensionDescription`). No se edita en el panel.

> Synced lyrics for YouTube Music™ in a floating window. Requires Voca Desktop for Windows.

## Descripción

Copiar el bloque tal cual, sin las comillas de código. El panel acepta texto plano.

```text
Follow along with YouTube Music™ lyrics in a floating window while you use other apps. Voca Desktop shows the current and next lines and stays in sync when you pause, skip ahead or switch songs.

WHAT YOU NEED
• Chrome 111 or later and Windows 10 (1809 or later) or 11, x64.
• Install Voca Desktop separately from voca.lacasadelplan.com.ar. No administrator rights or Voca account required. The extension alone cannot display lyrics. The Voca Desktop interface is in Spanish.

WHAT THE EXTENSION READS
• Until you accept, the extension does not read the player or open Voca Desktop. Your browser saves your choice. You can withdraw consent in the extension options.
• Only on music.youtube.com, it reads the player in each tab, including background tabs. It reads the video identifier, title, artist, duration, position, speed and playback state.
• It sends one session at a time to Voca Desktop over a local connection (the nativeMessaging permission) to sync the lyrics. It prioritizes a playing tab. Position, speed and playback state stay on your PC.
• The extension makes no network requests and does not read audio, passwords or browsing history. No ads or sale of data.

USING VOCA
• Play a song. Reload any tab that was open when you installed the extension. If you see “!” on the Voca icon, click it to review your consent or retry the connection to Desktop.
• Link your own .lrc files or use saved lyrics. Adjust the timing for each song in half-second steps.
• Switch to lyrics-only mode or choose from six themes and customize the font, colors and transparency.

OPTIONAL ONLINE SEARCHES IN DESKTOP
Voca Cloud, automatic search and LRCLIB are off by default. Choose them separately when you first open Voca Desktop and change them under Privacidad (Privacy).
• If you enable LRCLIB, it receives the title and artist or your search text, plus the lyrics ID when you download a version. Enable automatic search as well to look up songs that have no local lyrics.
• If you enable both Voca Cloud and LRCLIB, Desktop queries the catalog with the video ID, title, artist and available duration. The first search may save these details in the shared catalog where other people can see them. The server also queries LRCLIB.

YouTube Music is a trademark of Google LLC. Voca is not affiliated with, or endorsed by, Google or YouTube.
```

## Capturas

Subir en este orden desde `store/images/en/`. Las genera `store/scripts/Generar-Ficha.ps1` con la ventana real de Voca Desktop y una canción de demostración original ([store/demo](../demo)). Las capturas de Voca Desktop aclaran que su interfaz está en español.

| Archivo | Texto de la captura |
| --- | --- |
| `01-letras.png` | Synchronized lyrics for YouTube Music™ in a separate window |
| `02-solo-letra.png` | Lyrics-only mode: the current and next line, over whatever you are doing |
| `03-apariencia.png` | Six themes, plus your own font, colors and transparency |
| `04-privacidad.png` | Choose where to look for lyrics |
| `05-divulgacion.png` | The extension asks before reading the player |

## Imágenes promocionales (todos los idiomas)

| Campo del panel | Archivo | Tamaño |
| --- | --- | --- |
| Store icon | Sale del paquete (`icons/128.png`) | 128 × 128 |
| Small promo tile | `store/images/promo-440x280.png` | 440 × 280 |
| Marquee promo tile | `store/images/marquee-1400x560.png` | 1400 × 560 |

Sin texto salvo la marca, como recomienda la [guía de imágenes](https://developer.chrome.com/docs/webstore/images).
