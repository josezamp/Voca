# Roadmap

Voca crece por etapas. Cada una deja la app usable sin cuenta y sin servidor, y prepara la siguiente sin adelantarla.

La etapa 1 está definida e implementada. Las etapas 2 y 3 tienen nombre y dirección acordados. Las etapas 4 a 9 son una propuesta de orden: hay que confirmarlas antes de empezar cada una.

| # | Etapa | Estado | Alcance |
| --- | --- | --- | --- |
| 1 | **Voca Cloud** | Implementada | Catálogo de grabaciones por identificador externo, referencias a letras de LRCLIB, versiones identificables por hash, consulta opcional desde el escritorio con respaldo directo en LRCLIB. |
| 2 | **Voca Accounts** | Próxima | Cuentas opcionales. La app sigue funcionando sin iniciar sesión. |
| 3 | **Voca Ratings** | Planificada | Valoraciones de una versión concreta (`LyricsVersion.Id`) para una grabación concreta (`TrackLyrics`). Asociaciones verificadas. |
| 4 | Contribuciones | Propuesta | Publicación explícita de letras propias, de dominio público o autorizadas (`LyricsSourceType.Community` y `Official`) y correcciones. |
| 5 | Moderación y reputación | Propuesta | Revisión de aportes, denuncias y reputación de quienes contribuyen. |
| 6 | Voca Studio | Propuesta | Editor para sincronizar letras línea por línea. |
| 7 | Sincronización colaborativa | Propuesta | Varias personas mejoran la misma sincronización. |
| 8 | Insignias y ranking | Propuesta | Reconocimiento a la comunidad y rankings de versiones. |
| 9 | Portal web y nuevos reproductores | Propuesta | Biblioteca navegable en la web e integración con Spotify, Apple Music u otros. |

## Qué deja preparado la etapa 1

- Identidades internas estables para pistas, letras y versiones. Las valoraciones de la etapa 3 se vinculan a `LyricsVersion.Id`.
- `TrackLyrics.Status` distingue coincidencias automáticas de asociaciones verificadas. Hoy ningún endpoint asigna `Verified`.
- `LyricsSourceType` ya contempla `Community` y `Official` para la etapa 4.
- `TrackSource` admite otros proveedores musicales agregando un validador en `TrackSourceProviders`.
- `ILyricsProvider` admite otros proveedores de letras registrando una implementación.
- No hay tablas de usuarios, valoraciones ni contribuciones. Las crea la etapa que las necesita.
