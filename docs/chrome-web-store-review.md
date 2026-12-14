# Voca · instrucciones para la revisión de Chrome Web Store

Borrador para `hjgmcgedhgcahdnnefepliobgclidfif`. **No enviar a revisión sin autorización separada.** Antes de usar estos textos, verificar la [lista de publicación](legal/release-checklist.md#chrome-web-store), los enlaces legales y el contacto. Reemplazar los dos marcadores de cada idioma con la descarga pública del instalador firmado y su SHA-256 verificado. El hash del ZIP de la extensión no corresponde al instalador.

## Prueba en español

Usar Chrome 111 o posterior en Windows 10 (1809 o posterior) u 11 x64. Se necesita acceso a reproducción en YouTube Music. No hace falta una cuenta de Voca ni activar búsquedas en línea.

1. Descargar `Voca-Setup-0.4.0-x64.exe` desde [INSTALLER URL]. Comprobar la firma y comparar `Get-FileHash .\Voca-Setup-0.4.0-x64.exe -Algorithm SHA256` con [INSTALLER SHA-256]. Si algo no coincide o Windows bloquea la instalación, detener la prueba y contactar a soporte. Instalar por usuario, sin permisos de administrador. El instalador registra el host de Native Messaging para el ID de la tienda.
2. Instalar la extensión. La pantalla de divulgación se abre sola. Con **No aceptar** no lee el reproductor ni abre Desktop. Al hacer clic en el icono de Voca se puede volver al aviso. **Aceptar y continuar** habilita la lectura solo en las pestañas de YouTube Music.
3. Abrir https://music.youtube.com o recargar la pestaña si ya estaba abierta. Reproducir una canción. En el asistente de Voca Desktop dejar desactivados Voca Cloud, Búsqueda automática de letras y LRCLIB. Pulsar **Guardar y continuar**.
4. Guardar el siguiente contenido en un archivo de texto UTF-8 llamado `prueba.lrc`. En Desktop elegir **Vincular .lrc** y seleccionar el archivo.

```text
[00:00.00]Primera línea
[00:03.00]Segunda línea
[00:07.50]Tercera línea
```

5. Volver al inicio de la pista. A los tres segundos debe aparecer la segunda línea. Pausar y reanudar. Saltar al segundo ocho para ver la tercera. Cambiar de canción y volver a la anterior. Con varias pestañas, Voca prioriza la que reproduce y envía una sesión por vez, aunque esté en segundo plano.
6. Cerrar Desktop y reabrirlo desde el icono de la extensión. Si muestra `!`, revisar el consentimiento y la instalación del host. Desde las opciones de la extensión, **Retirar mi aceptación** detiene la lectura y desconecta el canal local.
7. Opcionalmente, con la extensión activa, en **Privacidad** habilitar LRCLIB y usar **Buscar letra** en otra canción. Para buscar automáticamente cuando falte una letra, habilitar también **Búsqueda automática de letras**. Voca Cloud es opcional. Al habilitar ambos servicios, la primera consulta puede dejar los metadatos en el catálogo compartido. El inicio de sesión, las valoraciones y los reportes no son necesarios.

Para desinstalar Desktop, usar Configuración → Aplicaciones → Voca → Desinstalar. Los datos se conservan de forma predeterminada.

## English · Test instructions

```text
Voca shows synced lyrics for YouTube Music in a floating window. Use Chrome 111+ on Windows 10 (1809+) or 11 x64 with access to YouTube Music playback. No Voca account or online lyrics service is required.

1. Download Voca Desktop from [INSTALLER URL]. Verify the signature and SHA-256 against [INSTALLER SHA-256]. Stop and contact support if verification fails or Windows blocks installation. Install for the current user. No admin rights are needed.
2. Install the extension. Decline to keep it inactive, then click its icon to return to the disclosure. Select "Accept and continue" to let it read the player and connect to Desktop.
3. Open or reload https://music.youtube.com and play a song. In the Spanish Desktop setup, keep all three services off and click "Guardar y continuar" (save and continue).
4. Save these three lines as prueba.lrc (UTF-8). Click "Vincular .lrc" (link file) and choose it.

[00:00.00]Primera línea
[00:03.00]Segunda línea
[00:07.50]Tercera línea

5. Restart the track. Line two appears at 3 seconds. Pause, resume and seek to 8 seconds for line three. Switch tracks and try a second music.youtube.com tab. Voca prioritizes playback and sends one session at a time, including background playback.
6. Close Desktop and click the extension icon to reopen it. If you see "!", check consent and the Desktop installation. In extension options, withdraw consent to stop reading and disconnect.
7. Optional: with consent, enable LRCLIB under Privacidad and use "Buscar letra" on a different track. Automatic search requires a separate setting. Voca Cloud is optional. With both services enabled, the first lookup may save track details in the shared catalog.

Privacy: https://voca.lacasadelplan.com.ar/privacy
Terms: https://voca.lacasadelplan.com.ar/terms
Support: contact address at https://voca.lacasadelplan.com.ar/privacy#contact
```
