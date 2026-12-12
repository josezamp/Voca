using System.Windows;
using System.Windows.Media;

namespace Voca;

// Traduce las preferencias a recursos de WPF. La ventana los consume con DynamicResource, así que
// reemplazarlos alcanza para redibujar sin tocar los controles uno por uno.
internal static class AppearanceResources
{
    public const string Background = "LyricsBackground", Border = "LyricsBorder", ChromeBacking = "ChromeBacking",
        Active = "LyricActive", Inactive = "LyricInactive", Font = "LyricsFont", Weight = "LyricActiveWeight",
        Alignment = "LyricsAlignment";

    // Con el fondo por debajo de este valor los versos llevan sombra para leerse sobre el escritorio.
    private const double ShadowBelow = 0.6;
    // Opacidad mínima detrás del encabezado y el pie: los controles se leen aunque el fondo sea transparente.
    private const double MinChromeOpacity = 0.86;

    public static void Apply(ResourceDictionary resources, AppearanceSettings settings)
    {
        resources[Background] = BackgroundBrush(settings);
        resources[Border] = Solid("#514C63", 0.35 + 0.65 * Math.Clamp(settings.BackgroundOpacity / 0.98, 0, 1));
        resources[ChromeBacking] = ChromeBrush(settings);
        resources[Active] = Solid(settings.ActiveLyricColor);
        resources[Inactive] = Solid(settings.InactiveLyricColor);
        resources[Font] = new FontFamily(settings.FontFamily);
        resources[Weight] = FontWeight.FromOpenTypeWeight(settings.FontWeight);
        resources[Alignment] = ToTextAlignment(settings.TextAlignment);
    }

    public static bool NeedsShadow(AppearanceSettings settings) => settings.BackgroundOpacity < ShadowBelow;

    public static TextAlignment ToTextAlignment(LyricAlignment alignment) => alignment switch
    {
        LyricAlignment.Center => TextAlignment.Center,
        LyricAlignment.Right => TextAlignment.Right,
        _ => TextAlignment.Left
    };

    public static Color ToColor(string hex, double opacity = 1)
    {
        int rgb = Convert.ToInt32(hex.TrimStart('#'), 16);
        return Color.FromArgb((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    public static Brush Solid(string hex, double opacity = 1)
    {
        var brush = new SolidColorBrush(ToColor(hex, opacity));
        brush.Freeze();
        return brush;
    }

    private static Brush BackgroundBrush(AppearanceSettings settings)
    {
        var classic = AppearanceThemes.Classic.Settings;
        if (settings.BackgroundColor != classic.BackgroundColor) return Solid(settings.BackgroundColor, settings.BackgroundOpacity);
        // El color de Voca Classic conserva su degradado. Con la opacidad original, también los alfa exactos.
        bool original = settings.BackgroundOpacity == classic.BackgroundOpacity;
        byte alpha = (byte)Math.Round(settings.BackgroundOpacity * 255);
        var brush = new LinearGradientBrush(
            Color.FromArgb(original ? (byte)0xFB : alpha, 0x24, 0x22, 0x31),
            Color.FromArgb(original ? (byte)0xF9 : alpha, 0x16, 0x15, 0x1F), new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        return brush;
    }

    // Se dibuja sobre el fondo: el alfa se calcula para que ambos sumen MinChromeOpacity.
    private static Brush ChromeBrush(AppearanceSettings settings)
    {
        double opacity = settings.BackgroundOpacity;
        return opacity >= MinChromeOpacity
            ? Brushes.Transparent
            : Solid(settings.BackgroundColor, 1 - (1 - MinChromeOpacity) / (1 - opacity));
    }
}

internal static class AppearanceFonts
{
    private static readonly Lazy<IReadOnlyList<string>> Installed = new(() =>
        Fonts.SystemFontFamilies.Select(family => family.Source).Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToArray());

    public static IReadOnlyList<string> Names => Installed.Value;

    // La fuente predeterminada no necesita recorrer las instaladas, que es lo habitual al iniciar.
    public static bool Exists(string name) =>
        name.Equals(AppearanceThemes.DefaultFont, StringComparison.OrdinalIgnoreCase) ||
        Names.Contains(name, StringComparer.OrdinalIgnoreCase);
}
