# Historial de cambios

Versiones de Voca Desktop y de la extensión, que comparten número. Voca.Api y Voca.Web se versionan aparte. Las versiones de la divulgación, del formato de `privacy.json` y de los documentos legales son independientes de este número (ver [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md#estados-del-consentimiento)).

## Voca.Api · etapa 7.2.1, sin publicar

- Se quitaron de los logs los eventos de actividad de cuentas, catálogo, valoraciones y moderación. Las fallas de correo e inicialización conservan avisos generales.
- La API restringe las categorías de diagnóstico en todos los ambientes. Un error 500 del manejador central deja un tipo de falla y el mismo código aleatorio que recibe el cliente. Se omiten las rutas, las excepciones y el contexto de la solicitud.
- Se añadieron pruebas de los eventos recibidos por los proveedores y se ajustó el borrador de privacidad en ambos idiomas. Siguen pendientes la verificación de la infraestructura y la aprobación de los documentos.

## Voca.Api · etapa 7.1, sin publicar

- Ratings valida el token después de inicializar OpenIddict, manteniendo los límites por cuenta y por IP.
- El alta queda cerrada por defecto. Para abrirla se necesitan habilitación explícita, correo, inicialización y documentos válidos. El registro JSON ahora exige `acceptTerms` y `termsVersion`.
- La aceptación corresponde solo a los términos. Una nueva versión o una constancia incompleta requieren revisar los términos en el navegador. Los códigos y tokens anteriores sin versión vigente dejan de servir. Se mantiene la baja con contraseña.
- Se actualizó la explicación de la última aceptación en el borrador de privacidad en ambos idiomas. Los documentos siguen sin aprobación ni vigencia.

## 0.4.0 · sin publicar

Voca Privacy Hardening. Corrige diferencias entre lo que Voca informa y lo que hace. No agrega funciones, permisos, telemetría ni publicidad.

### Voca Desktop

- **Modo local.** Con Voca Cloud, la búsqueda automática y LRCLIB desactivados, Voca no hace ninguna solicitud por su cuenta. Antes, una sesión guardada se restauraba, se renovaba y consultaba el perfil aunque Voca Cloud estuviera desactivado.
- **Sesión en pausa.** Desactivar Voca Cloud deja la sesión guardada en pausa sin borrarla. Se retoma al volver a activarlo.
- **Aviso antes de conectarse.** Cerrar sesión con Voca Cloud desactivado pide confirmación, porque envía una solicitud para invalidar la sesión en el servidor.
- El canal de OpenID Connect pasa por la misma compuerta que el resto de las solicitudes.
- **Preferencias anteriores.** Un `privacy.json` sin la versión de la divulgación ya no cuenta como aceptación: Voca vuelve a preguntar.
- **Archivos dañados.** Un `privacy.json` dañado se copia a `privacy.invalid.json` antes de reemplazarlo. Una versión de formato desconocida se trata como inválida.
- La divulgación del escritorio pasa a la versión 2. **Al actualizar, el asistente vuelve a pedir la elección** y hasta entonces no se consulta ningún servicio.
- Textos del asistente y de **Privacidad** ajustados al comportamiento real.
- El User-Agent toma la versión del ensamblado (`Voca/0.4.0`).

### Extensión

- La lectura se habilita recién cuando la aceptación quedó guardada y verificada. Si no se puede guardar, la extensión sigue inactiva y lo informa.
- Retirar la aceptación detiene la lectura antes de guardar. Si el retiro no se puede guardar, la extensión sigue detenida, lo dice y sugiere desactivarla o quitarla.
- Validación estricta del registro guardado y decisiones simultáneas procesadas en orden.
- Una pestaña que pierde el contacto con la extensión deja de leer y espera una autorización nueva.
- La lectura se mudó al mundo aislado de la extensión: la página ya no puede activarla con eventos propios.
- **Store Assets Hardening (6.1).** Fichas, divulgación y capturas de privacidad en ambos idiomas. Se aclara qué se lee en cada pestaña de YouTube Music, qué sesión recibe Desktop y qué datos pueden quedar visibles en el catálogo compartido. Las elecciones de privacidad se conservan.
- **Extensión en español e inglés.** El resumen y los textos del botón salen de `_locales`, según el idioma del navegador (inglés por defecto). Permite una ficha de Chrome Web Store en cada idioma.
- Sin permisos nuevos. Mismo ID de Chrome Web Store (`hjgmcgedhgcahdnnefepliobgclidfif`). La divulgación de la extensión sigue en la versión 1: no vuelve a preguntar a quien ya aceptó.

### Instalador de Windows

- **Nuevo instalador** `Voca-Setup-0.4.0-x64.exe` (Inno Setup): por usuario, sin permisos de administrador ni PowerShell, en `%LOCALAPPDATA%\Programs\Voca`, en español e inglés.
- Incluye .NET Desktop Runtime 10 (publicación autocontenida, sin trimming).
- Registra Native Messaging en Chrome y Edge con el único origen `chrome-extension://hjgmcgedhgcahdnnefepliobgclidfif/`. Pregunta antes de reemplazar el registro de otra instalación de Voca y reemplaza solo los registros huérfanos. Si falla, intenta recuperar el manifiesto y los valores anteriores, verifica el resultado e informa cualquier recuperación parcial.
- Actualiza sobre la misma carpeta, cierra Voca de forma ordenada, conserva `appsettings.json` y bloquea versiones anteriores.
- Desinstalación desde Aplicaciones instaladas: borra solo el registro propio y conserva los datos salvo pedido explícito.
- **Etapa 5.1.** Rechaza rutas redirigidas, compartidas o superpuestas con datos. Cancela la actualización si no puede retirar el manifiesto o comprobar el cierre de Voca. El borrado opcional valida los identificadores y temporales de Desktop y conserva los nombres desconocidos.
- La instalación no se conecta a internet ni modifica datos o elecciones de privacidad.
- `scripts/Empaquetar-Instalador.ps1` toma la versión de `Voca.Desktop.csproj`, valida identidad y contenido, genera `SHA256SUMS.txt` reproducible y firma si hay certificado configurado. Hoy se genera **sin firma**.
- Voca.Web preparada para mostrar el instalador (versión, tamaño, SHA-256, requisitos) cuando esté publicado. Hasta entonces la descarga no cambia.

### Ficha de Chrome Web Store

- Nueva carpeta [store/](store/README.md) con las fichas en inglés y en español, cinco capturas por idioma generadas con la ventana real de Voca Desktop y una canción de demostración original, mosaico pequeño, marquesina y propuesta de prácticas de privacidad. Sin cargar en el panel.

### Documentación

- Nuevo: [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md), [docs/deployment/windows-installer.md](docs/deployment/windows-installer.md), [installer/README.md](installer/README.md) y [docs/chrome-web-store-review.md](docs/chrome-web-store-review.md).
- Borradores de la Política de Privacidad actualizados en ambos idiomas, sin aprobar.

### Pendiente antes de publicar

- Validación con el binario y el paquete reales, y autorización para publicar. Ver [docs/legal/release-checklist.md](docs/legal/release-checklist.md).
- Firma del instalador y pruebas en Windows 10 y 11 limpios con Chrome y Edge.
- Aprobar la política de privacidad y la ficha, y cargar las imágenes y la propuesta de privacidad en el panel.
- Al publicar el release en GitHub, actualizar `version` y la URL de descarga en `web/src/config/distribution.ts`, que siguen apuntando a 0.3.0.

## 0.3.0

Última versión publicada (etiqueta `v0.3.0`). El detalle de esta versión y de las anteriores está en el historial de Git y en los releases de GitHub.
