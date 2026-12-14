# Ficha de Chrome Web Store · Español (es)

Texto para la pestaña **Store listing** con el idioma **Español** seleccionado. Es la traducción de la ficha por defecto, en inglés ([en.md](en.md)), porque el `default_locale` de la extensión es `en`. No publicar ni enviar a revisión sin la autorización del responsable. Ver [store/README.md](../README.md).

## Resumen

Sale del paquete, de `browser/_locales/es/messages.json` (`extensionDescription`). No se edita en el panel.

> Letras sincronizadas para YouTube Music™ en una ventana flotante. Requiere Voca Desktop para Windows.

## Descripción

Copiar el bloque tal cual, sin las comillas de código. El panel acepta texto plano.

```text
Seguí la letra de YouTube Music™ en una ventana flotante mientras usás otras aplicaciones. Voca Desktop muestra el verso actual y el siguiente, y sigue las pausas, los saltos y los cambios de canción.

QUÉ NECESITÁS
• Chrome 111 o posterior y Windows 10 (1809 o posterior) u 11, x64.
• Instalá Voca Desktop por separado desde voca.lacasadelplan.com.ar. No requiere permisos de administrador ni una cuenta de Voca. La extensión sola no muestra letras.

QUÉ DATOS USA LA EXTENSIÓN
• Hasta que aceptes, la extensión no lee el reproductor ni abre Voca Desktop. El navegador guarda tu decisión. Podés retirar tu aceptación desde las opciones de la extensión.
• Solo en music.youtube.com, lee el reproductor de cada pestaña, incluso en segundo plano. Lee el identificador del video, el título, el artista, la duración, la posición, la velocidad y el estado de reproducción.
• Envía una sola sesión por vez a Voca Desktop por un canal local (permiso nativeMessaging) para sincronizar la letra. Da prioridad a la que está sonando. La posición, la velocidad y el estado se quedan en tu PC.
• La extensión no hace solicitudes de red ni lee el audio, contraseñas o el historial de navegación. No hay publicidad ni venta de datos.

CÓMO USAR VOCA
• Reproducí una canción. Si la pestaña ya estaba abierta al instalar la extensión, recargala. Si ves «!» en el icono de Voca, hacé clic para revisar tu aceptación o reintentar la conexión con Desktop.
• Vinculá tus propios archivos .lrc o usá las letras guardadas. Podés ajustar la sincronización de cada canción de a medio segundo.
• Activá el modo solo letra o elegí entre seis temas y personalizá la fuente, los colores y la transparencia.

BÚSQUEDAS OPCIONALES EN DESKTOP
Voca Cloud, la búsqueda automática y LRCLIB vienen desactivados. Elegís cada opción al abrir Voca Desktop por primera vez y podés cambiarla en Privacidad.
• Con LRCLIB activo, el servicio recibe el título y el artista o lo que escribas al buscar, y el identificador de la letra al descargarla. Si además activás la búsqueda automática, Desktop busca cuando falta una letra local.
• Si activás Voca Cloud y LRCLIB, Desktop consulta el catálogo con el identificador del video, el título, el artista y la duración disponible. La primera búsqueda puede guardar esos datos en el catálogo compartido, visible para otras personas. El servidor también consulta LRCLIB.

YouTube Music es una marca comercial de Google LLC. Voca no está afiliada a Google ni a YouTube, ni cuenta con su respaldo.
```

## Capturas

Subir en este orden desde `store/images/es/`. Las genera `store/scripts/Generar-Ficha.ps1` con la ventana real de Voca Desktop y una canción de demostración original ([store/demo](../demo)).

| Archivo | Texto de la captura |
| --- | --- |
| `01-letras.png` | Letras sincronizadas para YouTube Music™, en una ventana aparte |
| `02-solo-letra.png` | Modo solo letra: el verso actual y el siguiente, sobre lo que estés haciendo |
| `03-apariencia.png` | Seis temas, y la fuente, los colores y la transparencia a tu gusto |
| `04-privacidad.png` | Elegí dónde buscar letras |
| `05-divulgacion.png` | La extensión espera tu permiso para leer el reproductor |

El mosaico pequeño y la marquesina no se localizan: son los mismos para todos los idiomas (ver [en.md](en.md)).
