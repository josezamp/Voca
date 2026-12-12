using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Voca;

internal enum LyricAlignment { Left, Center, Right }

// Preferencias visuales de las letras. Son globales: no dependen de la canción ni de su desfase.
// Los colores se guardan como #RRGGBB y la opacidad del fondo va aparte, de 0 a 1.
internal sealed record AppearanceSettings(
    string ThemeId, string FontFamily, double FontSize, int FontWeight, LyricAlignment TextAlignment,
    string ActiveLyricColor, string InactiveLyricColor, string BackgroundColor, double BackgroundOpacity, double LineSpacing)
{
    public const double MinFontSize = 14, MaxFontSize = 40, MinLineSpacing = 0.8, MaxLineSpacing = 2;
    // Grosores OpenType que ofrece el panel: fina, normal, seminegrita y negrita.
    public static readonly int[] Weights = [300, 400, 600, 700];

    public static bool TryColor(string? text, out string color)
    {
        color = "";
        var hex = text?.Trim().TrimStart('#') ?? "";
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _)) return false;
        color = "#" + hex.ToUpperInvariant();
        return true;
    }

    // Deja cada valor dentro de sus límites. Lo que falta o no es válido toma el valor del tema, o el de Voca Classic.
    public AppearanceSettings Normalize(Func<string, bool>? fontExists = null)
    {
        var theme = AppearanceThemes.Find(ThemeId) ?? AppearanceThemes.Classic;
        var fallback = theme.Settings;
        var font = FontFamily?.Trim() ?? "";
        return new(
            theme.Id,
            font.Length is > 0 and <= 100 && fontExists?.Invoke(font) != false ? font : fallback.FontFamily,
            double.IsFinite(FontSize) ? Math.Round(Math.Clamp(FontSize, MinFontSize, MaxFontSize)) : fallback.FontSize,
            Array.IndexOf(Weights, FontWeight) >= 0 ? FontWeight : fallback.FontWeight,
            Enum.IsDefined(TextAlignment) ? TextAlignment : fallback.TextAlignment,
            TryColor(ActiveLyricColor, out var active) ? active : fallback.ActiveLyricColor,
            TryColor(InactiveLyricColor, out var inactive) ? inactive : fallback.InactiveLyricColor,
            TryColor(BackgroundColor, out var background) ? background : fallback.BackgroundColor,
            double.IsFinite(BackgroundOpacity) ? Math.Round(Math.Clamp(BackgroundOpacity, 0, 1), 2) : fallback.BackgroundOpacity,
            double.IsFinite(LineSpacing)
                ? Math.Round(Math.Clamp(LineSpacing, MinLineSpacing, MaxLineSpacing) * 20) / 20 : fallback.LineSpacing);
    }
}

internal sealed record AppearanceTheme(string Id, string Name, AppearanceSettings Settings);

// Catálogo de temas predefinidos. Voca Classic reproduce la apariencia anterior a las preferencias.
internal static class AppearanceThemes
{
    public const string DefaultFont = "Segoe UI";

    public static readonly AppearanceTheme Classic = Theme("classic", "Voca Classic", "#242231", "#FAF8FF", "#BEB7CA");

    public static readonly IReadOnlyList<AppearanceTheme> All =
    [
        Classic,
        Theme("midnight", "Midnight", "#101014", "#FFFFFF", "#8B8B98"),
        Theme("lavender", "Lavender", "#292039", "#D8B4FE", "#A396BC"),
        Theme("ocean", "Ocean", "#10232E", "#7DD3FC", "#7198AB"),
        Theme("karaoke", "Karaoke", "#111111", "#FDE047", "#BDBDBD", size: 28, weight: 700, alignment: LyricAlignment.Center),
        // Sin fondo: la ventana agrega una sombra a los versos cuando el fondo es muy transparente.
        Theme("floating", "Floating", "#111111", "#FFFFFF", "#C8C8D0", opacity: 0)
    ];

    public static AppearanceTheme? Find(string? id) => All.FirstOrDefault(theme => theme.Id == id);

    // Personalizada: algún valor difiere del tema que se eligió como base.
    public static bool IsCustom(AppearanceSettings settings) => Find(settings.ThemeId)?.Settings != settings;

    private static AppearanceTheme Theme(string id, string name, string background, string active, string inactive,
        double size = 21, int weight = 600, LyricAlignment alignment = LyricAlignment.Left, double opacity = 0.98) =>
        new(id, name, new(id, DefaultFont, size, weight, alignment, active, inactive, background, opacity, 1));
}

// Guarda las preferencias en un JSON propio, junto a window.txt. Un archivo ausente, dañado o incompleto
// nunca impide abrir Voca: lo que no se puede leer vuelve al valor predeterminado.
internal sealed class AppearanceStore(string file, Func<string, bool>? fontExists = null)
{
    public AppearanceSettings Load()
    {
        try
        {
            if (!File.Exists(file) || new FileInfo(file).Length > 64 * 1024) return AppearanceThemes.Classic.Settings;
            if (JsonNode.Parse(File.ReadAllText(file)) is not JsonObject root) return AppearanceThemes.Classic.Settings;
            string Text(string name) => root[name] is JsonValue value && value.TryGetValue(out string? text) ? text ?? "" : "";
            double Number(string name) => root[name] is JsonValue value && value.TryGetValue(out double number) ? number : double.NaN;
            double weight = Number("fontWeight");
            return new AppearanceSettings(
                Text("themeId"), Text("fontFamily"), Number("fontSize"),
                double.IsFinite(weight) ? (int)Math.Clamp(weight, 0, 1000) : 0,
                Enum.TryParse<LyricAlignment>(Text("textAlignment"), true, out var alignment) ? alignment : (LyricAlignment)(-1),
                Text("activeLyricColor"), Text("inactiveLyricColor"), Text("backgroundColor"),
                Number("backgroundOpacity"), Number("lineSpacing")).Normalize(fontExists);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return AppearanceThemes.Classic.Settings;
        }
    }

    public void Save(AppearanceSettings settings)
    {
        var json = new JsonObject
        {
            ["version"] = 1,
            ["themeId"] = settings.ThemeId,
            ["fontFamily"] = settings.FontFamily,
            ["fontSize"] = settings.FontSize,
            ["fontWeight"] = settings.FontWeight,
            ["textAlignment"] = settings.TextAlignment.ToString().ToLowerInvariant(),
            ["activeLyricColor"] = settings.ActiveLyricColor,
            ["inactiveLyricColor"] = settings.InactiveLyricColor,
            ["backgroundColor"] = settings.BackgroundColor,
            ["backgroundOpacity"] = settings.BackgroundOpacity,
            ["lineSpacing"] = settings.LineSpacing
        };
        var folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder);
        var temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temporary, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, file, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

// Única fuente de la apariencia vigente. El panel propone cambios con Preview, la ventana los dibuja al
// recibir Changed, y solo Commit los escribe en disco.
internal sealed class AppearanceService
{
    private readonly AppearanceStore? store;
    private readonly Func<string, bool>? fontExists;

    public AppearanceService(AppearanceStore? store = null, Func<string, bool>? fontExists = null)
    {
        this.store = store;
        this.fontExists = fontExists;
        Saved = Current = store?.Load() ?? AppearanceThemes.Classic.Settings;
    }

    public AppearanceSettings Saved { get; private set; }
    public AppearanceSettings Current { get; private set; }
    public event Action? Changed;

    public void Preview(AppearanceSettings settings)
    {
        settings = settings.Normalize(fontExists);
        if (settings == Current) return;
        Current = settings;
        Changed?.Invoke();
    }

    public void Commit()
    {
        store?.Save(Current);
        Saved = Current;
    }

    public void Revert() => Preview(Saved);
}
