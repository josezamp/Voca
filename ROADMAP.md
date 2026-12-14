# Roadmap

Voca crece por etapas. Cada una deja la app usable sin cuenta y sin servidor, y prepara la siguiente sin adelantarla.

Las etapas funcionales 1 a 3 están implementadas. Ratings pasó las pruebas locales con SQLite y SQL Server. Queda pendiente su despliegue. Las etapas 4 a 9 son una propuesta de orden: hay que confirmarlas antes de empezar cada una.

| # | Etapa | Estado | Alcance |
| --- | --- | --- | --- |
| 1 | **Voca Cloud** | Implementada | Catálogo de grabaciones por identificador externo, referencias a letras de LRCLIB, versiones identificables por hash, consulta opcional desde el escritorio con respaldo directo en LRCLIB. |
| 2 | **Voca Accounts** | Implementada, sin abrir al público | Cuentas opcionales con verificación de correo, inicio de sesión desde el navegador (OpenID Connect con PKCE), sesiones renovables y perfil. La app sigue funcionando sin iniciar sesión. El registro público espera el proveedor de correo y los textos legales. |
| 3 | **Voca Ratings** | Validada en pruebas locales | Valoraciones de 1 a 5 estrellas de una versión concreta (`LyricsVersion.Id`) para una grabación concreta (`TrackLyrics`), ranking bayesiano y «Recomendada», asociaciones verificadas por moderación y reportes de problemas. Se probó la API en SQLite temporal y SQL Server LocalDB con las migraciones, incluido el cliente de escritorio. Falta aplicar `Ratings` en el entorno de destino. Valorar requiere una cuenta, así que en la práctica depende de que se abra el registro. |
| 4 | Contribuciones | Propuesta | Publicación explícita de letras propias, de dominio público o autorizadas (`LyricsSourceType.Community` y `Official`) y correcciones. |
| 5 | Moderación y reputación | Propuesta | Revisión de aportes, denuncias y reputación de quienes contribuyen. |
| 6 | Voca Studio | Propuesta | Editor para sincronizar letras línea por línea. |
| 7 | Sincronización colaborativa | Propuesta | Varias personas mejoran la misma sincronización. |
| 8 | Insignias y ranking | Propuesta | Reconocimiento a la comunidad y rankings de versiones. |
| 9 | Portal web y nuevos reproductores | Propuesta | Biblioteca navegable en la web e integración con Spotify, Apple Music u otros. |

## Qué deja preparado la etapa 1

- Identidades internas estables para pistas, letras y versiones. Las valoraciones de la etapa 3 se vinculan a `LyricsVersion.Id`.
- `TrackLyrics.Status` distingue coincidencias automáticas de asociaciones verificadas. Desde la etapa 3 lo asigna la moderación.
- `LyricsSourceType` ya contempla `Community` y `Official` para la etapa 4.
- `TrackSource` admite otros proveedores musicales agregando un validador en `TrackSourceProviders`.
- `ILyricsProvider` admite otros proveedores de letras registrando una implementación.
- No hay tablas de contribuciones. Las crea la etapa que las necesita.

## Qué deja preparado la etapa 2

- `VocaUser.Id` es el identificador estable de cada persona. Las valoraciones y los reportes de la etapa 3 ya se vinculan a él; las contribuciones, preferencias e insignias futuras harán lo mismo.
- Roles `User`, `Moderator` y `Administrator`, y políticas de autorización `user`, `moderator` y `administrator`. La etapa 3 usa `moderator` para verificar asociaciones y leer reportes. No se crea ningún moderador ni administrador.
- Los endpoints del catálogo siguen siendo anónimos.
- Abstracción de correo (`IAccountEmailSender`) para conectar Conecta u otro proveedor sin tocar el resto.

## Qué deja preparado la etapa 3

- Una valoración pertenece a una cuenta, una asociación y una versión. Las letras de la comunidad de la etapa 4 tendrán sus propias asociaciones y versiones, y se valoran con las mismas tablas y endpoints.
- El mismo cálculo de hash en el servidor y en el escritorio (`shared/ContentHash.cs`): el escritorio ya sabe demostrar qué versión tiene guardada sin enviar su texto.
- Metadatos locales por letra (`<video>.json`) con el origen y la identidad en Voca Cloud. Un archivo vinculado a mano queda marcado como local: es el punto de partida para una publicación explícita.
- Verificación manual por moderación y reportes con estado `open` o `closed`. La etapa 5 puede sumar la revisión de aportes y el cierre de reportes sobre esto. Hoy ningún endpoint cierra un reporte.
- Límites de solicitudes por cuenta, además de los límites por IP.
- El ranking es una consulta agrupada, sin tablas de estadísticas. Si el volumen lo pide, se puede materializar sin cambiar el contrato.

## Voca Legal

- **Etapa 1 implementada en la web, pendiente de aprobación y publicación.** Borradores bilingües independientes 1.0.0 en `/privacy` y `/terms`, archivo de textos aprobados, [matriz de datos](docs/legal/data-matrix.md) y [controles de lanzamiento](docs/legal/release-checklist.md). No habilita cuentas ni publica la extensión.
- **Etapa 7.1 de preparación para publicación · Legal Technical Hardening.** Implementada en la API, con altas cerradas. Se separan el aviso de privacidad y la aceptación de términos. La versión es obligatoria y se vuelve a pedir aceptación en el navegador si cambió o falta la constancia. Ratings conserva los límites por IP y cuenta. Ver [cuentas](docs/api/accounts.md) y [despliegue](docs/deployment/voca-api.md). Esta numeración corresponde al lanzamiento y es independiente de las etapas funcionales de la tabla.
- **Etapa 7.2.1 · Logging & Data Minimization.** Implementada en Voca.Api. Se quitaron los identificadores y los eventos de actividad individual de los logs. Los errores internos usan un código aleatorio por solicitud. Queda abierta la revisión de infraestructura de la etapa 7.2, incluidos IIS, Cloudflare, recolectores y registros históricos. Ver [controles y pruebas](docs/architecture/logging-data-minimization.md).
- **Pendientes.** Probar el correo del responsable, revisar domicilio, licencia, proveedores, medición de Cloudflare, retención y uso limitado. Faltan la revisión bilingüe, la aprobación expresa, el archivo y la validación de las URL públicas. Verificar en el entorno de destino la reaceptación, la migración de Ratings, la divulgación y el consentimiento de la extensión.

## Voca Privacy Controls

- **Punto de partida.** Solo Voca Cloud se podía desactivar, editando `appsettings.json` o con `VOCA_CLOUD=off`.
- **Etapa 2 implementada, pendiente de validación en el binario distribuido.** Ventana **Privacidad** en Voca Desktop: interruptores de Voca Cloud, búsqueda automática y LRCLIB con efecto inmediato, restricciones administrativas que la preferencia no puede levantar, compuerta en todas las solicitudes del escritorio, resumen y borrado selectivo del almacenamiento local, accesos a la cuenta y a los documentos legales. `privacy.json` distingue lo elegido de lo que viene por defecto o de una instalación previa. Ver [docs/architecture/privacy-controls.md](docs/architecture/privacy-controls.md).
- **First Run Experience implementado, pendiente de validación en el binario distribuido.** Asistente de primera ejecución en Voca Desktop: ninguna consulta sale antes de una elección explícita, las opciones vienen desactivadas, cerrar el asistente no autoriza nada y las instalaciones anteriores también eligen. Los borradores legales ya lo describen.
- **Divulgación en la extensión implementada, pendiente de validación con el paquete real.** La extensión abre una pantalla de divulgación al instalarse y no lee el reproductor ni abre Voca Desktop hasta la aceptación, que se puede retirar. No suma permisos. Ver [docs/chrome-web-store.md](docs/chrome-web-store.md).
- **Versión de la divulgación registrada.** `privacy.json` guarda con qué versión de la divulgación eligió la persona. Si esa versión cambia, las elecciones anteriores dejan de valer y el asistente vuelve a preguntar.
- **Privacy Hardening (etapa 4) implementado para la versión 0.4.0, pendiente de validación con el paquete real.** Modo local sin solicitudes automáticas (la sesión guardada queda en pausa con Voca Cloud desactivado y el canal de OpenID Connect pasa por la compuerta), aceptación de la extensión habilitada solo tras confirmarse guardada, corte de lectura al desconectarse el relay, lectura movida al mundo aislado y preferencias anteriores sin versión de divulgación tratadas como sin consentimiento verificable. Ver [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md) y [CHANGELOG.md](CHANGELOG.md).
- **Voca Windows Installer (etapa 5) implementado para 0.4.0, sin publicar ni firmar.** Instalador Inno Setup por usuario y sin elevación, con .NET 10 incluido, registro automático de Native Messaging para Chrome y Edge con el origen oficial de Chrome Web Store, detección de instalaciones anteriores con recuperación, actualización con cierre ordenado de Voca, desinstalación que conserva los datos por defecto, SHA-256 reproducible y firma Authenticode preparada. Ver [docs/deployment/windows-installer.md](docs/deployment/windows-installer.md). Pendiente: certificado de firma, pruebas en Windows 10 y 11 limpios con la conexión real en Chrome y Edge, y publicación autorizada.
- **Etapa 5.1 de Windows Installer.** Borrado selectivo, comprobación del destino y recuperación verificada de Native Messaging en 0.4.0. Ver [pruebas y límites](docs/deployment/windows-installer-hardening.md). Se mantienen los requisitos de firma y validación en equipos limpios.
- **Voca Store Assets y ajustes de la etapa 6.1 implementados, sin cargar en el panel.** Ficha de Chrome Web Store en [store/](store/README.md): extensión localizada (`_locales` en inglés y español) para tener ficha en ambos idiomas, descripción con requisitos, privacidad y atribución de la marca, cinco capturas reales por idioma con una canción de demostración original, mosaico pequeño, marquesina y propuesta de prácticas de privacidad. La etapa 6.1 alinea la divulgación, las fichas y las capturas de privacidad con el manejo de varias pestañas y los servicios opcionales. Quedan pendientes la revisión del responsable, la aprobación y publicación de la política, el instalador actualizado y la autorización para cargar y enviar.

## Pendientes para abrir el registro al público

| Pendiente | Efecto hasta resolverlo |
| --- | --- |
| Contrato de Conecta (endpoint, credenciales, formato). No existe en el repositorio y no se inventó. | Sin proveedor de correo real, el registro y la recuperación de contraseña quedan cerrados fuera de Development. |
| [Documentos legales](docs/legal/README.md) vigentes y configuración de URLs y versión. | Las altas requieren `Accounts:RegistrationEnabled`, dos URL HTTPS válidas, versión y aceptación expresa. La configuración legal incompleta también impide sesiones personales. Ver [despliegue de la API](docs/deployment/voca-api.md). |
| Certificados de firma y cifrado de tokens en el servidor. | En Production la API no inicia sin ellos. Ver [docs/deployment/voca-api.md](docs/deployment/voca-api.md). |
| Designación del primer moderador o administrador. | No hay credenciales predeterminadas: se asigna el rol a mano en la base. El procedimiento está en [docs/deployment/voca-api.md](docs/deployment/voca-api.md). |
| Qué pasa con los aportes de una cuenta eliminada. | Resuelto para la etapa 3: las valoraciones se borran, los reportes quedan sin autor ni texto y las verificaciones quedan sin el dato de quién las hizo. Las contribuciones de la etapa 4 lo deciden cuando existan. |
