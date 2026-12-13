# Voca.Web

Web oficial de Voca con la landing, una demostración interactiva de la ventana de letras y documentos legales bilingües. Es un sitio estático. No usa la API, ni una base de datos, ni cuentas.

El proyecto vive en `web/` y es independiente del escritorio (`desktop/`), la extensión (`browser/`) y la API (`server/`). No forma parte de `Voca.slnx`.

## Ejecución local

Hace falta Node.js 22.12 o posterior.

```powershell
cd web
npm install
npm run dev
```

El sitio queda en `http://localhost:5273`.

| Comando             | Qué hace                                 |
| ------------------- | ---------------------------------------- |
| `npm run dev`       | Servidor de desarrollo con recarga.      |
| `npm run typecheck` | Verifica los tipos sin generar archivos. |
| `npm run lint`      | ESLint.                                  |
| `npm run format`    | Prettier sobre todo el proyecto.         |
| `npm run build`     | Verifica tipos y genera `dist/`.         |
| `npm run preview`   | Sirve `dist/` para revisarlo.            |

`BrowserRouter` resuelve la navegación en el cliente. En IIS, `public/web.config` redirige a HTTPS y reescribe las rutas legales a sus propios archivos HTML. Las rutas desconocidas pasan por el controlador de errores que entrega `index.html`.

## Despliegue

El sitio está publicado en `https://voca.lacasadelplan.com.ar`, en IIS detrás de Cloudflare. Los pasos están en [docs/deployment/voca-web.md](../docs/deployment/voca-web.md).

## Dependencias

| Paquete                                                                                    | Uso                                                                                 |
| ------------------------------------------------------------------------------------------ | ----------------------------------------------------------------------------------- |
| React 19, React DOM                                                                        | Interfaz.                                                                           |
| Vite 8, `@vitejs/plugin-react`                                                             | Desarrollo y empaquetado.                                                           |
| TypeScript 6.0                                                                             | Tipos. Se queda en 6.0 porque `typescript-eslint` 8 todavía no admite TypeScript 7. |
| Tailwind CSS 4, `@tailwindcss/vite`                                                        | Estilos. La configuración está en `src/styles/index.css` (`@theme`).                |
| React Router 8                                                                             | Rutas.                                                                              |
| Motion 15                                                                                  | Animaciones de entrada y menú móvil. Se carga aparte con `LazyMotion`.              |
| Lucide React                                                                               | Iconos.                                                                             |
| `@fontsource-variable/inter`, `@fontsource-variable/bricolage-grotesque`                   | Tipografías servidas desde el propio sitio, sin pedidos a terceros.                 |
| ESLint 10, `typescript-eslint`, `eslint-plugin-react-hooks`, `eslint-plugin-react-refresh` | Análisis estático.                                                                  |
| Prettier, `prettier-plugin-tailwindcss`                                                    | Formato.                                                                            |

No se incluyó `eslint-plugin-jsx-a11y`: su última versión no admite ESLint 10.

## Arquitectura

```
web/
  index.html            Metadatos SEO y Open Graph
  og/                   Fuente de la imagen de Open Graph
  public/               favicon.svg, og-image.png, robots.txt, web.config
  src/
    main.tsx, App.tsx   Arranque, proveedores y rutas
    config/             Datos del sitio, rutas y distribución
    locales/            Diccionarios es y en
    themes/             Temas de la demostración
    styles/             Tailwind, tokens de la landing y estilos de Live Preview
    hooks/              useOnScreen, usePrefersReducedMotion
    components/         Piezas compartidas: Logo, ButtonLink, Reveal, SoonTag...
    layouts/            Header, Footer, SiteLayout, LegalLayout
    pages/              LandingPage, NotFoundPage
    features/
      i18n/             Proveedor y hook de idioma
      landing/          Secciones de la landing
      live-preview/     Demostración interactiva
        engine/         Motor de sincronización, sin React
        songs/          Canción de demostración en .lrc
```

No hay carpeta `assets/`: las tipografías llegan por npm y el logo es un SVG en `components/Logo.tsx`.

## Identidad visual

La paleta parte de la que define el producto y de los colores reales de la ventana de escritorio (`desktop/LyricsWindow.xaml` y `desktop/VocaMenu.xaml`).

| Token                 | Valor                 | Uso                                                            |
| --------------------- | --------------------- | -------------------------------------------------------------- |
| `ink`                 | `#0B0B10`             | Fondo.                                                         |
| `surface`             | `#16161F`             | Superficies.                                                   |
| `accent`              | `#A78BFA`             | Enlaces y acentos.                                             |
| `accent-strong`       | `#7C3AED`             | Selección de texto.                                            |
| `lilac` / `lilac-ink` | `#CDB8FA` / `#261D37` | Botón principal. Son los del botón **Buscar letra** de la app. |
| `fg`                  | `#F5F5F7`             | Texto principal.                                               |
| `muted`               | `#92929F`             | Texto secundario.                                              |
| `focus`               | `#F5EEFF`             | Anillo de foco, igual que en la app.                           |

- **Tipografía**: Inter para el texto y Bricolage Grotesque para títulos y versos. La app usa Segoe UI; el tema Classic de la demostración conserva una sans neutra para parecerse a ella.
- **Logo**: mismo trazo y colores que el de `VocaMenu.xaml`. El favicon usa el mismo dibujo.
- **Criterios** (según [impeccable.style](https://impeccable.style/docs/)): el color marca estados y acciones; no hay halos, texto con degradado ni vidrio esmerilado decorativo; las tarjetas del bento tienen tamaños y tratamientos distintos; el movimiento solo explica un cambio.

## Live Preview

`<LivePreview />` (`src/features/live-preview`) reproduce la ventana de Voca con un reproductor simulado. No usa audio ni servicios externos.

```tsx
<LivePreview showThemePicker />            // maneja su propio tema
<LivePreview themeId={id} />               // tema controlado desde afuera
```

Cada instancia tiene su reloj, así que puede usarse varias veces en una página. Hoy aparece en el hero y en Personalización.

El motor (`engine/`) no depende de React:

- `lrc.ts` lee un `.lrc`: varias marcas por verso y etiquetas `[ti]`, `[ar]`, `[length]` y `[offset]`.
- `timeline.ts` calcula el verso activo (`activeLineIndex`), su avance (`lineProgress`) y aplica el desfase (`lyricPosition`). Como en la app, **−0,5 s** adelanta la letra y **+0,5 s** la atrasa. El límite es ±5 s.
- `clock.ts` (`SimClock`) calcula la posición con un reloj monotónico. No tiene temporizadores propios.

`usePlayback` conecta el reloj con React. Pide cuadros de animación solo mientras la demostración reproduce, está en pantalla y la pestaña está visible. En pausa o fuera de la vista no hace trabajo. Con `prefers-reduced-motion` no arranca sola.

La canción, el artista y la letra de `songs/` son ficticios y se escribieron para esta web. Para cambiarlos, editá `demo.es.lrc` y `demo.en.lrc`; las dos versiones deben declarar la misma duración en `[length]`.

## Temas

Los temas están en `src/themes/index.ts`. Cada uno es un conjunto de variables CSS `--pv-*` que se aplica solo al contenedor de la demostración, así que la landing no cambia.

Classic, Midnight, Lavender, Ocean, Karaoke y Floating también existen en Desktop. La demostración reproduce los valores de `desktop/Appearance.cs`. Ver [Apariencia](../docs/appearance.md).

Para agregar un tema:

1. Sumá su id a `ThemeId` en `src/themes/types.ts`.
2. Definilo en `src/themes/index.ts` con la función `theme`, sus colores y su muestra `swatch`.
3. Agregá nombre y descripción en `themes.<id>` de los dos diccionarios.

## Imagen de Open Graph

`public/og-image.png` (1200 × 630) es la vista previa que muestran las redes y los mensajeros al compartir el enlace. Su fuente es `og/og-image.html`, que no forma parte del sitio. Para regenerarla después de editar la fuente, con Edge:

```powershell
& "C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe" --headless=new --user-data-dir="$env:TEMP\voca-og" --hide-scrollbars --force-device-scale-factor=1 --window-size=1200,630 --screenshot="$PWD\public\og-image.png" "file:///$($PWD.Path.Replace('\','/'))/og/og-image.html"
```

Las etiquetas `og:image` y `twitter:image` de `index.html` llevan la URL absoluta del sitio. Las redes guardan la imagen en caché: un cambio puede tardar en verse.

## Internacionalización

Los textos están en `src/locales/es.ts` y `src/locales/en.ts`. `es.ts` define la forma del diccionario y `en.ts` debe cumplirla: si falta una clave, falla la verificación de tipos.

- El idioma inicial es español.
- La elección se guarda en `localStorage` con la clave `voca.locale`.
- `useI18n()` devuelve `t`, `locale` y `setLocale`.
- Al cambiar de idioma se actualizan `lang`, el título y la descripción del documento.

Para agregar un idioma, creá su diccionario y registralo en `src/locales/index.ts`.

## Descargas

`src/config/distribution.ts` es la única fuente de la sección de descargas: versión, plataforma, requisitos, comandos de instalación y enlaces. Los valores salen de `desktop/Voca.Desktop.csproj`, `browser/manifest.json` y `README.md`.

La descarga de Desktop apunta al ZIP de GitHub. Los canales de la extensión siguen en `null` mientras no haya publicación en las tiendas. Al publicar una versión nueva, actualizá `version` y su URL.

Los enlaces generales (repositorio, roadmap) están en `src/config/site.ts`.

## Documentos legales

La [Política de Privacidad](https://voca.lacasadelplan.com.ar/privacy) y los [Términos de Uso](https://voca.lacasadelplan.com.ar/terms) tienen rutas públicas sin autenticación. Mientras figure el aviso de borrador, están disponibles para revisión y carecen de vigencia. `src/layouts/LegalLayout.tsx` usa los diccionarios `legal.es.ts` y `legal.en.ts` mediante `useI18n()`. Para agregar una sección usá la misma clave estable en ambos archivos y actualizá la [matriz](../docs/legal/data-matrix.md).

El build ejecuta `prerender.mjs` después de Vite para producir las dos páginas en español, la comprobación de estructura bilingüe y `sitemap.xml`. El navegador cambia el idioma, los metadatos y el contenido sin cambiar la URL. Las fechas y versiones se administran en `src/config/legal.ts`. Los borradores se muestran sin vigencia, con `noindex` y fuera del sitemap. El build de documentos aprobados exige el archivo histórico correspondiente. Antes de publicar, seguí el [procedimiento de versiones](../docs/legal/README.md) y la [lista de validación](../docs/legal/release-checklist.md).

La única preferencia web persistida por la aplicación es el idioma. En el sitio público se observó medición de rendimiento agregada por Cloudflare, fuera del código de este proyecto.

## Rutas

Están implementadas `/`, `/privacy`, `/terms` y una página para rutas desconocidas. Las siguientes están previstas y todavía no se crearon:

| Ruta                  | Propósito              |
| --------------------- | ---------------------- |
| `/download`           | Descargas              |
| `/changelog`          | Historial de versiones |
| `/docs`               | Documentación          |
| `/community`          | Comunidad              |
| `/lyrics`             | Buscador de letras     |
| `/studio`             | Editor de letras       |
| `/profile`            | Perfil                 |
| `/login`, `/register` | Cuenta                 |

Para sumar una: agregá la ruta en `src/config/routes.ts`, creá la página en `src/pages/` y registrala en `src/App.tsx` dentro de `SiteLayout`.

## Roadmap de la web

1. **Descargas reales**: cargar los enlaces en `distribution.ts` cuando haya instalador o extensión publicada, y abrir `/download` y `/changelog`.
2. **Documentación** en `/docs`.
3. **Cuentas y comunidad** (`/login`, `/register`, `/profile`, `/community`), junto con las etapas Voca Accounts y Voca Ratings del [roadmap general](../ROADMAP.md).
4. **Letras** (`/lyrics`) y **Voca Studio** (`/studio`).

## Pendientes conocidos

- Falta una suite de navegador integrada al proyecto y pruebas unitarias del motor de `engine/`.
- El sitio se renderiza en el navegador. Si el SEO lo pide, conviene prerenderizar la landing.
