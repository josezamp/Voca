# Roadmap

Voca crece por etapas. Cada una deja la app usable sin cuenta y sin servidor, y prepara la siguiente sin adelantarla.

Las etapas 1 y 2 están implementadas. La etapa 3 tiene nombre y dirección acordados. Las etapas 4 a 9 son una propuesta de orden: hay que confirmarlas antes de empezar cada una.

| # | Etapa | Estado | Alcance |
| --- | --- | --- | --- |
| 1 | **Voca Cloud** | Implementada | Catálogo de grabaciones por identificador externo, referencias a letras de LRCLIB, versiones identificables por hash, consulta opcional desde el escritorio con respaldo directo en LRCLIB. |
| 2 | **Voca Accounts** | Implementada, sin abrir al público | Cuentas opcionales con verificación de correo, inicio de sesión desde el navegador (OpenID Connect con PKCE), sesiones renovables y perfil. La app sigue funcionando sin iniciar sesión. El registro público espera el proveedor de correo y los textos legales. |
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
- No hay tablas de valoraciones ni contribuciones. Las crea la etapa que las necesita.

## Qué deja preparado la etapa 2

- `VocaUser.Id` es el identificador estable de cada persona. Las valoraciones, contribuciones, denuncias, preferencias e insignias futuras se vinculan a él; ninguna de esas tablas existe todavía.
- Roles `User`, `Moderator` y `Administrator`, y políticas de autorización `user`, `moderator` y `administrator` listas para proteger endpoints. Hoy ningún endpoint exige moderación ni administración y no se crea ningún administrador.
- Los endpoints del catálogo siguen siendo anónimos.
- Abstracción de correo (`IAccountEmailSender`) para conectar Conecta u otro proveedor sin tocar el resto.

## Pendientes para abrir el registro al público

| Pendiente | Efecto hasta resolverlo |
| --- | --- |
| Contrato de Conecta (endpoint, credenciales, formato). No existe en el repositorio y no se inventó. | Sin proveedor de correo real, el registro y la recuperación de contraseña quedan cerrados fuera de Development. |
| Términos y política de privacidad definitivos (`Accounts:TermsUrl`, `Accounts:PrivacyUrl`, `Accounts:TermsVersion`). | En Production el registro permanece cerrado. No se simula una aceptación. |
| Certificados de firma y cifrado de tokens en el servidor. | En Production la API no inicia sin ellos. Ver [docs/deployment/voca-api.md](docs/deployment/voca-api.md). |
| Designación del primer administrador. | No hay credenciales predeterminadas: se asigna el rol a mano en la base cuando haga falta. |
| Qué pasa con los aportes de una cuenta eliminada. | Hoy eliminar la cuenta borra todo. Cuando existan valoraciones o contribuciones, cada etapa decide si se borran o se desvinculan. |
