# Voca

Voca muestra letras sincronizadas en una ventana flotante de Windows mientras la música suena en el navegador. Hoy funciona con YouTube Music en Chrome y Edge.

## Objetivo

A largo plazo Voca será una plataforma comunitaria: las personas podrán aportar letras, corregirlas, valorar sincronizaciones y construir juntas una biblioteca musical. La primera etapa, **Voca Cloud**, crea el catálogo compartido sobre el que se apoyarán las siguientes. El plan completo está en [ROADMAP.md](ROADMAP.md).

## Principios

- Voca funciona sin cuenta y sin conexión a Voca Cloud. El servidor mejora la experiencia, nunca es obligatorio.
- La aplicación sigue siendo liviana y minimalista.
- La arquitectura admite nuevos reproductores y proveedores de letras sin rehacer lo existente.
- No se guardan hábitos de reproducción ni historiales individuales. Ver [docs/privacy.md](docs/privacy.md).
- Nada de lo que la persona importa en su PC se publica sin una acción explícita, que todavía no existe.
- Cada etapa implementa solo su alcance.

## Qué hace hoy

Verificado en el código y en las pruebas automáticas (`tests/`):

| Funcionalidad | Dónde |
| --- | --- |
| App de escritorio WPF para Windows | `desktop/` |
| Extensión para Chrome y Edge con adaptador de YouTube Music | `browser/` |
| Detección de la pista, posición, velocidad y estado por Native Messaging | `browser/youtube-music.ts`, `desktop/NativeInput.cs`, `desktop/Playback.cs` |
| Letras sincronizadas con desplazamiento tipo teleprompter | `desktop/LyricsWindow.xaml.cs` |
| Búsqueda en LRCLIB y selección de versiones | `desktop/Lrclib.cs`, `desktop/SearchWindow.xaml.cs` |
| Elección automática cuando la coincidencia es confiable (título, artista y duración a ±2 s) | `desktop/Lrclib.cs` (`AutoMatch`), `desktop/LyricsWindow.xaml.cs` |
| Importación de archivos `.lrc` | `desktop/Lyrics.cs` (`LocalLyrics.Import`) |
| Ajuste de ±0,5 s por video, persistente | `desktop/Lyrics.cs` (`AdjustDelay`) |
| Letra elegida y desfase guardados por video | `%LOCALAPPDATA%\Voca\Lyrics\youtube-music` |
| Modo solo letra e interfaz minimalista | `desktop/LyricsWindow.xaml` |
| Temas y personalización visual de las letras, persistentes | `desktop/Appearance.cs`, `desktop/AppearanceWindow.xaml`, [docs/appearance.md](docs/appearance.md) |
| Consulta opcional a Voca Cloud con respaldo directo en LRCLIB | `desktop/VocaCloud.cs`, `server/` |
| Cuenta opcional: inicio de sesión en el navegador, sesión renovable y perfil | `desktop/Account.cs`, `desktop/AccountWindow.xaml`, `server/Features/Accounts`, `server/Features/Identity`, [docs/architecture/voca-accounts.md](docs/architecture/voca-accounts.md) |

## Componentes

- **Voca Desktop**: ventana de letras, búsqueda, preferencias locales.
- **Extensión del navegador**: lee el reproductor y envía el estado al escritorio.
- **Voca.Api (Voca Cloud)**: catálogo de grabaciones y referencias a letras. Ver [docs/architecture/voca-cloud.md](docs/architecture/voca-cloud.md).
- **Voca Accounts**: identidad opcional dentro de Voca.Api. Ver [docs/architecture/voca-accounts.md](docs/architecture/voca-accounts.md).
