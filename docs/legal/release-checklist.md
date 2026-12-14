# Lista de publicación de Voca Legal

Completar por versión y por ambiente. Guardar responsable, evidencia, fecha y resultado de cada control. No usar como autorización para publicar ni para abrir el registro.

## Antes de aprobar los textos

- [x] El responsable confirmó su nombre como persona física, domicilio, país y correo de contacto.
- [ ] Revisar si el domicilio declarado requiere más detalle. Probar recepción y respuesta del correo para privacidad, derechos, moderación e infracciones de autor. No exigir publicar datos personales en GitHub.
- [ ] Confirmar con asesoría la licencia propuesta, titularidad del software y dependencias, uso de letras y plataformas, derecho del consumo, alcance internacional, menores, transferencias, bases de tratamiento, avisos obligatorios e inscripción de bases si corresponde.
- [ ] Preparar atención de derechos, acreditación proporcionada de identidad, registro de pedidos y escalamiento. Validar los plazos argentinos de acceso (10 días corridos) y rectificación, actualización y supresión (5 días hábiles) y sus excepciones según la [AAIP](https://www.argentina.gob.ar/aaip/datospersonales/derechos) y la [Ley 25.326](https://www.argentina.gob.ar/normativa/nacional/ley-25326-64790/actualizacion).
- [ ] Cotejar la [matriz](data-matrix.md) con el binario distribuido y el entorno efectivo. Confirmar LRCLIB, GitHub, alojamiento, subencargados y países. Identificar el proveedor de correo solo al contratarlo y revisar avisos antes de habilitarlo.
- [ ] Repetir las [pruebas de minimización](../architecture/logging-data-minimization.md) en el entorno de destino con datos ficticios. Verificar que ni el recolector ni sus exportaciones añadan rutas, consultas, cabeceras, secretos o identificadores de actividad. Inventariar también los registros históricos.
- [ ] Verificar por separado logs de aplicación, autenticación, IIS y Cloudflare, IP, campos, destinos, acceso, exportaciones y borrado. Revisar tratamiento de URLs con tokens o correos y excepciones. Definir retención de catálogo, reportes y respaldos, y probar una restauración sin resucitar bajas.
- [ ] Revisar en navegador limpio ambos dominios, cookies, almacenamiento, scripts inyectados, desafíos, medición y formularios. Confirmar configuración de [Cloudflare Web Analytics](https://developers.cloudflare.com/web-analytics/data-metrics/data-origin-and-collection/), destinos y retención. Evaluar si exige aviso, consentimiento previo o cambios según territorios antes de continuar. No inferir exención por ausencia de cookies.
- [ ] Confirmar medidas de seguridad y acceso humano reales, finalidades, ausencia de venta, publicidad personalizada o usos crediticios, y proceso de notificación de cambios. Completar todos los datos pendientes en ambos idiomas.
- [x] Los borradores de `/privacy`, en ambos idiomas, incorporan el archivo `privacy.json` y el borrado desde **Privacidad** (#local) y la desactivación de Voca Cloud, la búsqueda automática y LRCLIB (#cloud, #providers). Falta la revisión y aprobación del punto siguiente. Ver los [controles de privacidad](../architecture/privacy-controls.md).
- [x] Los borradores de `/privacy`, en ambos idiomas, incorporan los cambios de Privacy Hardening (0.4.0): modo local, sesión en pausa con Voca Cloud desactivado, aviso previo a la revocación, aceptación de la extensión guardada antes de leer y preferencias sin versión verificable. Los Términos no cambiaron. Falta la revisión y aprobación del punto siguiente. Ver [Privacy Hardening](../architecture/privacy-hardening.md).
- [ ] Completar la información que los borradores todavía declaran pendiente: retención de catálogo, reportes, registros y respaldos; infraestructura real (IIS, Cloudflare, campos, destinos, acceso); proveedores, países y garantías de transferencia (LRCLIB, Cloudflare, GitHub, correo); y derechos de autor sobre las letras y licencia del software.
- [ ] Revisar párrafo por párrafo y aprobar expresamente las dos traducciones. Asignar fechas reales y versión independiente, actualizar `web/src/config/legal.ts` y [archivar ambas versiones](README.md). Conservar autorización y archivos sin sobrescribir.

## Web e IIS

- [ ] Ejecutar desde la raíz `npm --prefix web ci`, `npm --prefix web run typecheck`, `npm --prefix web run lint`, `npm --prefix web run format:check` y `npm --prefix web run build`. Probar la salida con `npm --prefix web run preview` y en IIS de prueba con URL Rewrite.
- [ ] Verificar acceso anónimo, enlaces desde portada, pie de página y entre documentos, regreso, recarga con ancla, idioma persistido, almacenamiento bloqueado, teclado, contraste, zoom, impresión, tablet, móvil y controles de la demo.
- [ ] Comprobar que ya no haya avisos de borrador, campos pendientes ni noindex y que ambas URL estén en sitemap.xml. Distinguir documentos aprobados de las rutas que aún no tienen página.
- [ ] Solo con autorización, respaldar la publicación anterior y publicar el contenido completo de `web/dist` según la [guía de IIS](../deployment/voca-web.md). Invalidar en Cloudflare la portada, ambas rutas, HTML, robots y sitemap que estén en caché.
- [ ] Repetir en origen y por Cloudflare las pruebas siguientes. Comparar también la versión y el texto final tras ejecutar JavaScript en ES y EN, sin recursos rotos, login ni intersticiales. Verificar redirección HTTP a HTTPS conservando ruta y consulta.
- [ ] Si falla, restaurar el build anterior completo e invalidar caché. No activar cuentas ni enviar a tienda. Si ya existieran aceptaciones de la nueva versión, coordinar la reversión con el responsable y preservar evidencias.

```powershell
$origin = 'https://voca.lacasadelplan.com.ar'
foreach ($slug in 'privacy','terms') {
    $url = "$origin/$slug"
    $page = Invoke-WebRequest -Uri $url -UseBasicParsing -MaximumRedirection 0
    $title = if ($slug -eq 'privacy') { 'Política de Privacidad' } else { 'Términos de Uso' }
    $html = [Text.Encoding]::UTF8.GetString($page.RawContentStream.ToArray())
    if ($page.StatusCode -ne 200 -or !$html.Contains("<title>$title · Voca</title>") -or
        !$html.Contains('rel="canonical" href="' + $url + '"') -or !$html.Contains('id="contact"') -or
        $html.Contains('noindex') -or $html.Contains('Borrador sin vigencia')) { throw "Revisar $url" }
}
```

## Chrome Web Store

- [ ] Confirmar el propósito único de sincronizar letras y justificar acceso a la actividad del reproductor. Mostrar de forma destacada en ficha e interfaz los datos leídos, origen, destino local, requisitos de Windows y Desktop y consultas automáticas de Desktop a Cloud y LRCLIB. Incluir que Cloud, la búsqueda automática y LRCLIB vienen desactivados, que se eligen en el asistente de primera ejecución y que se cambian desde **Privacidad** en Voca Desktop.
- [ ] Demostrar divulgación y consentimiento afirmativo e informado antes de instalar. Revisar el flujo de primera ejecución y los cambios de prácticas. La extensión abre una pantalla de divulgación al instalarse y no lee el reproductor ni abre Voca Desktop hasta la aceptación (ver [auditoría](../chrome-web-store.md#divulgación-y-consentimiento)). Voca Desktop muestra aparte un asistente de primera ejecución y no consulta a Voca.Api ni a LRCLIB hasta una elección explícita (ver [controles de privacidad](../architecture/privacy-controls.md)). Falta comprobarlo con el paquete real y validar que el texto de la pantalla coincide con la ficha y la política aprobada. El enlace legal, la casilla de registro y la simple advertencia de permisos no prueban por sí solos el cumplimiento de [Disclosure Requirements](https://developer.chrome.com/docs/webstore/program-policies/disclosure-requirements).
- [ ] Validar [Limited Use](https://developer.chrome.com/docs/webstore/program-policies/limited-use) para datos crudos, derivados, agregados y extraídos de la página. Documentar necesidad de cada transferencia, reutilización de metadatos de la primera búsqueda en el catálogo público, revisión humana, moderación, seguridad y excepciones permitidas. Revisar especialmente el riesgo de asociar datos de reproducción y cuentas mediante registros.
- [ ] Aprobar la declaración afirmativa de `/privacy#limited-use` solo después de la auditoría operativa. Alinear ficha, interfaz, política enlazada desde el sitio y formulario de prácticas de privacidad, incluidas las categorías de actividad de navegación y contenido de sitios que correspondan. No declarar que todo queda en la PC.
- [ ] Comprobar permiso mínimo `nativeMessaging`, alcance `https://music.youtube.com/*`, ausencia de código remoto en el paquete, ID oficial, clave y origen permitido por el host. La identidad de desarrollo no garantiza conexión desde el paquete de tienda.
- [ ] Ejecutar `node --test tests/browser.test.mjs tests/chrome-store.test.mjs tests/chrome-registration.test.mjs tests/store-assets.test.mjs` y las pruebas de empaquetado de la versión de tienda. Probar instalación limpia con y sin host, pestañas, pausa, recuperación, desinstalación y YouTube Music real. Proporcionar al revisor pasos, descarga, soporte y capturas autorizadas. Revisar marca y derechos sobre las letras.
- [x] Asistente de primera ejecución implementado, con el consentimiento siempre requerido. Las instalaciones previas también eligen.
- [ ] Comprobar con una instalación limpia del paquete real, observando la red, que no sale ninguna solicitud a Voca.Api ni a LRCLIB antes de la elección ni al cerrar el asistente sin elegir. Repetir sobre una instalación previa.
- [x] Pantalla de divulgación y consentimiento implementada en la extensión, sin permisos nuevos.
- [ ] Instalar el paquete real en un perfil limpio y comprobar que la pantalla se abre sola, que antes de aceptar no hay mensajes al host nativo ni lectura del reproductor, que rechazar deja la extensión inactiva y que retirar la aceptación la detiene.
- [ ] Antes de cada entrega, revisar si cambió qué datos se leen o se envían, a quién o para qué. Si cambió, subir `PrivacyService.DisclosureVersion` en el escritorio y `DISCLOSURE` en la extensión para volver a preguntar, y actualizar la política. En 0.4.0 el escritorio pasó a la versión 2 (Voca Cloud ahora también decide si la sesión se restaura y renueva) y la extensión sigue en 1 (no cambió qué lee ni a dónde va).
- [x] Privacy Hardening implementado en 0.4.0: modo local sin solicitudes automáticas, consentimiento de la extensión persistido antes de leer, corte de lectura al desconectarse y migración restrictiva de preferencias anteriores. Pruebas automáticas en `tests/browser.test.mjs` y `tests/wpf/HardeningChecks.cs`.
- [ ] Con el binario y el paquete reales de 0.4.0, observando la red: con todo desactivado y una sesión guardada, abrir Voca y comprobar que no sale ninguna solicitud (ni a Voca.Api, ni a LRCLIB, ni de OpenID Connect); cerrar sesión y comprobar el aviso previo y la única solicitud de revocación.
- [ ] Con el paquete real de 0.4.0: recargar, desactivar y actualizar la extensión con YouTube Music abierto y comprobar que la pestaña deja de leer; comprobar que una página no puede activar la lectura con eventos propios; simular almacenamiento lleno o bloqueado y comprobar el aviso de la pantalla de divulgación.
- [ ] Subir 0.4.0 al mismo elemento `hjgmcgedhgcahdnnefepliobgclidfif` (no crear otro) solo con autorización. Confirmar en el panel que la versión del borrador actual es menor que 0.4.0.
- [ ] Ejecutar `dotnet run --project tests/wpf/SearchChecks.csproj` y comprobar en el binario distribuido que cada opción de **Privacidad** detiene sus consultas.
- [x] Ficha preparada en `store/` (Voca Store Assets): textos en inglés y en español, cinco capturas reales por idioma con una canción de demostración original, mosaico pequeño, marquesina y propuesta de prácticas de privacidad. `node --test tests/store-assets.test.mjs` valida formato, tamaños y textos.
- [ ] Revisar y aprobar los textos de [store/listing](../../store/listing/en.md) y la propuesta de [prácticas de privacidad](../../store/privacy-practices.md), incluidas las decisiones sobre **Website content**, **Web history** y **User activity**. Cotejar las etiquetas y las certificaciones con el formulario real del panel.
- [ ] Subir el ZIP con `_locales` y comprobar en el panel las fichas en inglés y en español, el resumen traducido y las capturas reducidas a 640 × 400.
- [ ] Verificar el dominio en Google Search Console si se quiere la URL oficial en la ficha.
- [ ] Obtener autorización separada antes de enviar a revisión o publicar.

## Instalador de Windows

- [x] Instalador por usuario implementado (`installer/Voca.iss`, `scripts/Empaquetar-Instalador.ps1`): Native Messaging para Chrome y Edge con el origen oficial, .NET incluido, actualización, desinstalación con conservación de datos por defecto. Pruebas en `tests/installer.test.mjs` y `tests/installer/Probar-Instalador.ps1`. Ver [Voca Windows Installer](../deployment/windows-installer.md).
- [ ] Repetir la [validación de la etapa 5.1](../deployment/windows-installer-hardening.md) en un usuario aislado con posibilidad de crear enlaces simbólicos. Confirmar la conservación de archivos ajenos y el aviso de reparación ante un cambio concurrente o una recuperación parcial.
- [ ] Decidir y contratar la firma de código (opción, titular, presupuesto). Compilar con `VOCA_SIGN_*` y comprobar que `Voca.exe`, `Voca.dll`, el instalador y el desinstalador tienen firma válida con sello de tiempo. Hasta entonces, el instalador es solo para pruebas.
- [ ] Probar en Windows 10 y Windows 11 limpios, con un usuario sin privilegios: instalación, primera ejecución, consentimiento, YouTube Music real (pausa, saltos, cambio de canción, varias pestañas, cierre y recuperación), actualización y desinstalación, en Chrome y en Edge con la extensión de tienda. No usar el usuario habitual de desarrollo: el instalador reemplazaría su registro.
- [ ] Observando la red durante la instalación y la primera ejecución, comprobar que no sale ninguna solicitud hasta la elección en el asistente de Voca Desktop.
- [ ] Compilar desde el commit que se publica, ejecutar `node --test tests/installer.test.mjs` y `.\tests\installer\Probar-Instalador.ps1`, y conservar `Voca-Setup-<v>-x64.json` y `SHA256SUMS.txt`.
- [ ] Solo con autorización: subir el instalador al release de GitHub, descargarlo desde la URL pública y comprobar el SHA-256. Recién entonces completar `installer` en `web/src/config/distribution.ts` y publicar la web.
- [ ] Revisar cada mes los avisos de seguridad de .NET 10: el runtime va incluido y sus correcciones requieren publicar una versión de Voca.
- [ ] Completar las URL pendientes de las [instrucciones para revisores](../chrome-web-store-review.md) antes de enviar a revisión.

## Voca.Api, habilitación posterior

- [x] Etapa 7.1 comprobada localmente el 14 de diciembre de 2026. La suite de API pasó 230 comprobaciones en SQLite temporal y las mismas 230 en SQL Server LocalDB con migraciones. Incluye Ratings, límites por cuenta e IP, alta cerrada, aceptación explícita, versión desactualizada, reaceptación, cancelación, PKCE, renovación y baja. Se usaron documentos ficticios y correo simulado. Ver [pruebas de términos](../../tests/api/TermsChecks.cs) y [Ratings](../../tests/api/RatingChecks.cs).
- [ ] Seguir la [guía de cuentas](../deployment/voca-api.md). Verificar contenido vigente, URL, versión exacta, avisos de cambio y retención de la última constancia con el responsable. Una prueba con versiones ficticias no aprueba documentos.
- [ ] En el ambiente de destino comprobar que el registro sigue cerrado, incluso después de configurar los documentos. Validar certificados, proxy, correo, roles, migraciones y el cierre independiente mediante `Accounts:RegistrationEnabled` antes de autorizar nuevas altas.
- [ ] Validar la transición de versiones con el cliente distribuido. Revisar formularios abiertos, sesión previa, reaceptación y cancelación, acceso anónimo y baja sin aceptar otra versión.
