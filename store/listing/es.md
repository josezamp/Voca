# Ficha de Chrome Web Store · Español (es)

Texto para la pestaña **Store listing** con el idioma **Español** seleccionado. Es la traducción de la ficha por defecto, en inglés ([en.md](en.md)), porque el `default_locale` de la extensión es `en`. No publicar ni enviar a revisión sin la autorización del responsable. Ver [store/README.md](../README.md).

## Resumen

Sale del paquete, de `browser/_locales/es/messages.json` (`extensionDescription`). No se edita en el panel.

> Letras sincronizadas para YouTube Music™ en una ventana aparte, con la aplicación Voca Desktop para Windows.

## Descripción

Copiar el bloque tal cual, sin las comillas de código. El panel acepta texto plano.

```text
Voca muestra la letra sincronizada de lo que suena en YouTube Music™ en una ventana aparte de Windows, que queda visible encima de las demás aplicaciones.

CÓMO FUNCIONA
La extensión lee del reproductor de music.youtube.com el identificador del video, el título, el artista, la duración, la posición, la velocidad y el estado de reproducción, y se los pasa a Voca Desktop, una aplicación para Windows que se instala aparte. Voca Desktop muestra la letra y la sigue verso por verso, con pausas, saltos y cambios de canción.

REQUISITOS
• Windows 10 (versión 1809 o posterior) u 11, de 64 bits.
• Voca Desktop, desde voca.lacasadelplan.com.ar. El instalador no pide permisos de administrador.
• Sin Voca Desktop la extensión no puede mostrar letras y su icono muestra «!».

QUÉ PODÉS HACER
• Ver el verso actual y el siguiente, o solo la letra sobre un fondo transparente.
• Buscar versiones sincronizadas en LRCLIB o vincular tus propios archivos .lrc.
• Adelantar o atrasar la letra de a medio segundo, para cada canción.
• Elegir entre seis temas y ajustar la fuente, el tamaño, los colores y la transparencia.

PRIVACIDAD
• La extensión no lee nada hasta que aceptes su pantalla de divulgación. Podés retirar la aceptación desde sus opciones.
• Solo funciona en music.youtube.com. No lee el audio, tu cuenta de Google, contraseñas ni otras pestañas, y no hace solicitudes de red: entrega los datos a Voca Desktop dentro de tu equipo.
• Voca Desktop te pregunta por separado antes de consultar servicios en línea (Voca Cloud y LRCLIB). Hasta que elijas, no busca letras en línea.
• Sin publicidad y sin venta de datos.

YouTube Music es una marca comercial de Google LLC. Voca no está afiliada a Google ni a YouTube, ni cuenta con su respaldo.
```

## Capturas

Subir en este orden desde `store/images/es/`. Las genera `store/scripts/Generar-Ficha.ps1` con la ventana real de Voca Desktop y una canción de demostración original ([store/demo](../demo)).

| Archivo | Texto de la captura |
| --- | --- |
| `01-letras.png` | Letras sincronizadas para YouTube Music™, en una ventana aparte |
| `02-solo-letra.png` | Modo solo letra: el verso actual y el siguiente, sobre lo que estés haciendo |
| `03-apariencia.png` | Seis temas, y la fuente, los colores y la transparencia a tu gusto |
| `04-privacidad.png` | Voca no busca letras en línea hasta que elijas qué servicios usar |
| `05-divulgacion.png` | La extensión no lee nada hasta que aceptes |

El mosaico pequeño y la marquesina no se localizan: son los mismos para todos los idiomas (ver [en.md](en.md)).
