# Voca Appearance

Personalización visual de las letras. Se abre desde el menú del logo, opción **Apariencia**. Las preferencias son globales, funcionan sin conexión y no tocan la letra ni el desfase guardados por canción.

## Qué incluye

- **Seis temas**: Voca Classic (predeterminado, idéntico a la apariencia anterior), Midnight, Lavender, Ocean, Karaoke y Floating.
- **Tipografía**: fuente instalada en el sistema, tamaño (14 a 40 px), grosor (fina, normal, seminegrita, negrita), alineación y espaciado entre líneas (0,80× a 2,00×).
- **Colores**: letra activa, letras secundarias y fondo. Cada uno se elige de una paleta o con su código `#RRGGBB`.
- **Transparencia**: opacidad del fondo de 0 a 100 %.
- **Acciones**: Restablecer, Cancelar y Aplicar.

Cualquier cambio sobre un tema deja la configuración marcada como personalizada, por ejemplo «Midnight · personalizado». Volver a elegir la tarjeta del tema recupera sus valores.

## Comportamiento

- Cada cambio se ve de inmediato en la ventana de letras. El panel no es modal: la reproducción, la sincronización, la búsqueda y el desfase siguen funcionando mientras está abierto.
- **Aplicar** guarda las preferencias y cierra el panel.
- **Cancelar**, la X, Esc o cerrar el panel de cualquier otra forma restauran lo último guardado.
- **Restablecer** muestra Voca Classic sin guardarlo. Después se confirma con Aplicar o se descarta con Cancelar.
- La opacidad afecta solo al fondo. El texto y los controles conservan su opacidad. Cuando el fondo baja del 86 %, el encabezado y el pie reciben una franja propia para que los botones, el título y el estado se sigan leyendo.
- Cuando el fondo baja del 60 %, los versos llevan una sombra para leerse sobre el escritorio. Es el caso de Floating.
- En el modo solo letra se aplican la fuente, el tamaño, el grosor, la alineación, el espaciado y los colores. El fondo sigue oculto, como antes. El ojo, el puntero y Esc recuperan los controles igual que siempre.

## Persistencia

Las preferencias se guardan en `%LOCALAPPDATA%\Voca\appearance.json`, junto a `window.txt`. Con `VOCA_LYRICS_DIRECTORY`, el archivo queda en esa carpeta.

```json
{
  "version": 1,
  "themeId": "ocean",
  "fontFamily": "Segoe UI",
  "fontSize": 26,
  "fontWeight": 600,
  "textAlignment": "left",
  "activeLyricColor": "#7DD3FC",
  "inactiveLyricColor": "#7198AB",
  "backgroundColor": "#10232E",
  "backgroundOpacity": 0.98,
  "lineSpacing": 1
}
```

- Si el archivo no existe, está dañado o tiene otro formato, Voca usa Voca Classic. Una instalación anterior no necesita migración.
- Una propiedad faltante o inválida toma el valor del tema indicado en `themeId`, o el de Voca Classic si el tema no existe.
- Los números fuera de rango se acotan a sus límites.
- Una fuente que ya no está instalada vuelve a Segoe UI.
- Las propiedades desconocidas se ignoran.
- El archivo se escribe solo al pulsar Aplicar, con un archivo temporal y un reemplazo atómico.

## Arquitectura

| Responsabilidad | Tipo | Archivo |
| --- | --- | --- |
| Modelo de preferencias y validación | `AppearanceSettings` | `desktop/Appearance.cs` |
| Catálogo de temas | `AppearanceThemes` | `desktop/Appearance.cs` |
| Persistencia | `AppearanceStore` | `desktop/Appearance.cs` |
| Estado vigente, vista previa, guardar y revertir | `AppearanceService` | `desktop/Appearance.cs` |
| Aplicación de recursos visuales | `AppearanceResources`, `AppearanceFonts` | `desktop/AppearanceResources.cs` |
| ViewModel | `AppearanceViewModel`, `ThemeCard`, `ColorSetting` | `desktop/AppearanceViewModel.cs` |
| Vista | `AppearanceWindow` | `desktop/AppearanceWindow.xaml` |

`AppearanceService` es la única fuente de la apariencia vigente. El panel propone cambios con `Preview`. La ventana de letras escucha `Changed`, reemplaza sus recursos y recalcula tamaños. El panel no toca ningún control de la ventana de letras.

Archivos existentes modificados:

- `desktop/LyricsWindow.xaml`: el fondo, los colores, la fuente, el grosor y la alineación usan `DynamicResource`. Se agregaron las franjas `HeaderBacking` y `FooterBacking`.
- `desktop/LyricsWindow.xaml.cs`: opción Apariencia en el menú, `ApplyAppearance`, tamaños escalados en `FitLyrics` y sombra según el fondo.
- `desktop/Program.cs`: crea el servicio con `appearance.json`.
- `tests/wpf/Program.cs`: pruebas de apariencia y menú con la opción nueva.

## Decisiones técnicas

- **Archivo propio en JSON**. `window.txt` es una lista posicional de números y `appsettings.json` es configuración de instalación de solo lectura. Las preferencias usan la misma carpeta y el mismo criterio de tolerancia que `window.txt`, en un formato que admite propiedades nuevas.
- **Voca Classic exacto**. Con el color y la opacidad de Classic se usa el degradado original (`#FB242231` a `#F916151F`). Las medidas del rollo se escalan desde las originales, así que con 21 px y espaciado 1,00× el resultado es el mismo que antes.
- **El grosor se aplica al verso activo**. Los versos secundarios siguen en grosor normal, como en Classic.
- **El espaciado es un multiplicador** sobre la separación original entre versos y el alto de línea.
- **La sombra se deriva de la opacidad** y no es una preferencia aparte.
- **Selector de color propio**: paleta de 40 colores y código hexadecimal. WPF no trae selector de color y no se agregaron dependencias.
- **Los estilos del panel están en su ventana**. La app no tiene `App.xaml`, así que el estilo de botón se repite en lugar de mover los estilos existentes.

## Pruebas realizadas

`dotnet run --project tests/wpf/SearchChecks.csproj` cubre, en ventanas reales:

- Voca Classic conserva degradado, colores, fuente, grosor y medidas del rollo.
- Los seis temas se seleccionan y se aplican en vivo sin cambiar el verso que se muestra.
- Karaoke centra y usa negrita grande. Floating deja el fondo en 0 %, sombrea los versos y mantiene visibles los controles.
- Floating en modo solo letra, recuperación con el puntero y con Esc.
- Tamaño, espaciado, grosor, alineación, fuente, colores y opacidad. La opacidad no cambia la opacidad de la ventana ni del texto.
- Un verso extenso se reparte en renglones dentro del ancho disponible.
- Cancelar y cerrar sin aplicar restauran y no escriben el archivo. Aplicar guarda. Restablecer se puede cancelar o aplicar.
- Reinicio con preferencias guardadas. La letra y el desfase por canción siguen intactos.
- Archivo ausente, dañado, incompleto, con valores inválidos y con una fuente no instalada.
- Las pruebas anteriores de búsqueda en LRCLIB, Voca Cloud, vínculo de `.lrc`, desfase, modo solo letra y menú siguen pasando.

También se ejecutaron `dotnet run --project tests/CoreChecks.csproj`, `.\tests\Check-Window.ps1` con el ejecutable publicado y `dotnet build Voca.slnx`. El panel y los temas se revisaron además en capturas generadas desde las ventanas.

## Limitaciones

- No se probó a mano con YouTube Music en el navegador, ni el redimensionado interactivo, ni monitores con distintos DPI. El panel usa unidades independientes del dispositivo y redondeo de diseño como el resto de la app.
- Con tamaños grandes, la ventana en su alto mínimo muestra menos versos. Conviene agrandarla.
- Los colores del encabezado, el pie y los botones no cambian con el tema. Un fondo muy claro elegido a mano reduce su contraste.
- El selector de color no tiene cuentagotas ni rueda de color. Cualquier color se puede escribir como `#RRGGBB`.
- En el modo solo letra el fondo no se dibuja, sea cual sea su opacidad.
- La lista de fuentes muestra los nombres con la fuente de la interfaz, sin vista previa por fuente.
