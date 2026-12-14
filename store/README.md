# Voca Store Assets

Material de la ficha de Chrome Web Store del elemento `hjgmcgedhgcahdnnefepliobgclidfif`. Nada de esta carpeta se publica solo. Cargarlo en el panel, guardar el borrador o enviarlo a revisión lo decide el responsable.

| Ruta | Contenido |
| --- | --- |
| [listing/en.md](listing/en.md) | Ficha por defecto en inglés: resumen, descripción, capturas e imágenes promocionales. |
| [listing/es.md](listing/es.md) | Ficha en español. |
| [privacy-practices.md](privacy-practices.md) | Propuesta para la pestaña de prácticas de privacidad. |
| `images/en/`, `images/es/` | Cinco capturas por idioma, de 1280 × 800. |
| `images/promo-440x280.png`, `images/marquee-1400x560.png` | Mosaico pequeño y marquesina, iguales en todos los idiomas. |
| [demo/](demo) | Canción de demostración original, una por idioma, escrita para las capturas. |
| [scripts/Generar-Ficha.ps1](scripts/Generar-Ficha.ps1) | Genera todas las imágenes. |
| [scripts/capturar-divulgacion.mjs](scripts/capturar-divulgacion.mjs) | Captura la pantalla de divulgación del paquete de tienda y verifica los textos localizados. |

## Idiomas

La extensión trae `_locales/en` y `_locales/es`, con `default_locale` en `en`. Por eso el panel ofrece una ficha por defecto en inglés y una traducción al español, cada una con su descripción y sus capturas. El resumen de la ficha es `extensionDescription`, que sale del paquete: para cambiarlo hay que cambiar `_locales` y volver a subir el ZIP. El nombre `Voca` no se traduce. Voca Desktop está solo en español, y la ficha en inglés y sus capturas lo aclaran.

## Contenido y marcas

- **Capturas reales.** Son la ventana de Voca Desktop compilada desde este repositorio y la pantalla de divulgación del ZIP de tienda, sin retoques de interfaz. Solo se agregan el fondo y el texto de cada captura.
- **Sin material de terceros.** La letra, el título y el artista («Voca Demo») son originales del proyecto. No aparecen la interfaz, las portadas ni el logotipo de YouTube Music.
- **Marca de Google.** «YouTube Music™» se menciona solo para decir con qué funciona, con el símbolo ™ y la atribución al final de la descripción, como pide la [guía de marca](https://developer.chrome.com/docs/webstore/branding). La ficha no sugiere afiliación ni respaldo.
- **Imágenes promocionales** sin texto, salvo la marca Voca, como recomienda la [guía de imágenes](https://developer.chrome.com/docs/webstore/images).

## Regenerar las imágenes

Requisitos:

- Windows con el escritorio desbloqueado. Cada ventana se fotografía sobre un fondo negro y otro blanco para recuperar su transparencia.
- `artifacts/installer/payload/self-contained/Voca.exe` de la versión del repositorio, que genera `scripts/Empaquetar-Instalador.ps1`. Otra compilación se indica con `-Desktop`.
- Node.js 24 y un Chromium sin marca que acepte `--load-extension`, como el de Playwright en `%LOCALAPPDATA%\ms-playwright`. Otro se indica con `-Chromium` o `VOCA_CHROMIUM`. El script no descarga nada.

```powershell
pwsh -STA -File store\scripts\Generar-Ficha.ps1
```

Para actualizar solo las capturas 04 y 05 de cada idioma, agregá `-PrivacyOnly`. Usá un ejecutable compilado con los textos actuales del asistente. La versión 0.4.0 por sí sola no distingue las compilaciones locales anteriores. Por ejemplo, para generar las capturas sin reemplazar el instalador existente, desde la raíz del repositorio en PowerShell 7 ejecutá

```powershell
dotnet publish desktop/Voca.Desktop.csproj -c Release -r win-x64 --self-contained true -o artifacts/store/desktop
pwsh -NoProfile -STA -File store\scripts\Generar-Ficha.ps1 -Desktop (Resolve-Path artifacts/store/desktop/Voca.exe).Path -PrivacyOnly
```

La captura 04 muestra el asistente de Desktop y resume los servicios opcionales al costado. La 05 muestra la divulgación de la extensión. El script verifica que los textos y controles se carguen sin desborde horizontal a 360 y 1180 píxeles. Después de capturar, prueba rechazar, aceptar y retirar en el perfil temporal.

Durante unos segundos aparecen ventanas de Voca arriba a la izquierda: no muevas el puntero sobre ellas. Voca usa una carpeta de datos temporal con la canción de demostración. No toca `%LOCALAPPDATA%\Voca` ni el registro, y no consulta servicios en línea. Chromium usa un perfil temporal que se borra al terminar. El resultado depende de las fuentes y del escalado de pantalla del equipo. Las imágenes versionadas se hicieron con Segoe UI al 125 %.

`node --test tests/store-assets.test.mjs` comprueba los tamaños y el formato de las imágenes (PNG RGB de 8 bits, sin transparencia), los textos de las fichas y la propuesta de privacidad.

## Campos del panel

| Campo | Valor propuesto | Estado |
| --- | --- | --- |
| Category | Entertainment | Propuesta |
| Language | English, por defecto, y Español | Sale de `_locales` |
| Homepage URL | `https://voca.lacasadelplan.com.ar` | Origen del sitio (`web/src/config/site.ts`) |
| Support URL | Vacío: la tienda ofrece su propio espacio de soporte | Decisión del responsable |
| Official URL | Requiere verificar el dominio en Google Search Console | Pendiente |
| Mature content | No | Propuesta |
| YouTube video | Ninguno | Opcional |
| Privacy policy URL | `https://voca.lacasadelplan.com.ar/privacy` | **Bloqueante:** borrador sin aprobar |

## Antes de enviar a revisión

- [ ] Aprobar y publicar la política de privacidad y los términos, y alinear la sección de la extensión con [privacy-practices.md](privacy-practices.md).
- [ ] Volver a compilar el instalador con los nuevos textos de Desktop, firmarlo, publicarlo y actualizar la descarga del sitio, porque la ficha manda a buscar Voca Desktop ahí.
- [ ] Confirmar que la versión del borrador sea menor que 0.4.0. Con autorización, subir el ZIP 0.4.0 con `_locales` y comprobar en el panel que aparecen las fichas en inglés y en español.
- [ ] Revisar la divulgación previa a la instalación, el uso de metadatos en el catálogo compartido, las categorías de datos y cada certificación con el formulario real.
- [ ] Revisar las capturas en el panel, que las reduce a 640 × 400.
- [ ] Completar las [instrucciones para revisores](../docs/chrome-web-store-review.md) con la URL y el SHA-256 verificados del instalador publicado.
