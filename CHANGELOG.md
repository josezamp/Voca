# Historial de cambios

Versiones de Voca Desktop y de la extensión, que comparten número. Voca.Api y Voca.Web se versionan aparte. Las versiones de la divulgación, del formato de `privacy.json` y de los documentos legales son independientes de este número (ver [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md#estados-del-consentimiento)).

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
- Sin permisos nuevos. Mismo ID de Chrome Web Store (`hjgmcgedhgcahdnnefepliobgclidfif`). La divulgación de la extensión sigue en la versión 1: no vuelve a preguntar a quien ya aceptó.

### Documentación

- Nuevo: [docs/architecture/privacy-hardening.md](docs/architecture/privacy-hardening.md) y la propuesta de instalador en [docs/deployment/windows-installer.md](docs/deployment/windows-installer.md).
- Borradores de la Política de Privacidad actualizados en ambos idiomas, sin aprobar.

### Pendiente antes de publicar

- Validación con el binario y el paquete reales, y autorización para publicar. Ver [docs/legal/release-checklist.md](docs/legal/release-checklist.md).
- Al publicar el release en GitHub, actualizar `version` y la URL de descarga en `web/src/config/distribution.ts`, que siguen apuntando a 0.3.0.

## 0.3.0

Última versión publicada (etiqueta `v0.3.0`). El detalle de esta versión y de las anteriores está en el historial de Git y en los releases de GitHub.
