using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Voca;

internal sealed record AppearanceOption(string Label, object Value);

internal sealed record ColorSwatch(string Hex, Brush Brush);

// Tarjeta de un tema: muestra sus colores, su alineación y su grosor en miniatura.
internal sealed class ThemeCard(AppearanceTheme theme, ICommand select) : INotifyPropertyChanged
{
    private bool isSelected;

    public string Id => theme.Id;
    public string Name => theme.Name;
    public ICommand SelectCommand => select;
    public Brush Background { get; } = AppearanceResources.Solid(theme.Settings.BackgroundColor, theme.Settings.BackgroundOpacity);
    public Brush Active { get; } = AppearanceResources.Solid(theme.Settings.ActiveLyricColor);
    public Brush Inactive { get; } = AppearanceResources.Solid(theme.Settings.InactiveLyricColor);
    public FontWeight Weight { get; } = FontWeight.FromOpenTypeWeight(theme.Settings.FontWeight);
    public double SampleSize { get; } = Math.Round(theme.Settings.FontSize * 0.62);
    public TextAlignment Alignment { get; } = AppearanceResources.ToTextAlignment(theme.Settings.TextAlignment);
    public HorizontalAlignment BarAlignment { get; } = theme.Settings.TextAlignment switch
    {
        LyricAlignment.Center => HorizontalAlignment.Center,
        LyricAlignment.Right => HorizontalAlignment.Right,
        _ => HorizontalAlignment.Left
    };

    public bool IsSelected
    {
        get => isSelected;
        set
        {
            if (isSelected == value) return;
            isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

// Un color editable: muestra, código hexadecimal y paleta rápida.
internal sealed class ColorSetting : INotifyPropertyChanged
{
    private readonly Func<string> read;
    private readonly Action<string> write;
    private string typed = "";

    public ColorSetting(string label, Func<string> read, Action<string> write)
    {
        Label = label;
        this.read = read;
        this.write = write;
        PickCommand = new ParameterCommand(value => { if (value is ColorSwatch swatch) Hex = swatch.Hex; });
    }

    public string Label { get; }
    public ICommand PickCommand { get; }
    public IReadOnlyList<ColorSwatch> Palette => SharedPalette;
    public Brush Brush => AppearanceResources.Solid(read());

    // Mientras se escribe se conserva el texto tal cual; solo un código completo cambia el color.
    public string Hex
    {
        get => AppearanceSettings.TryColor(typed, out var color) && color == read() ? typed : read();
        set
        {
            typed = value ?? "";
            if (AppearanceSettings.TryColor(typed, out var color) && color != read()) write(color);
        }
    }

    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hex)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Brush)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static readonly IReadOnlyList<ColorSwatch> SharedPalette = BuildPalette();

    // Una fila de grises y cuatro tonos de ocho matices, además de los colores de los temas.
    private static ColorSwatch[] BuildPalette()
    {
        var colors = new List<string> { "#FFFFFF", "#FAF8FF", "#D4D4D8", "#BEB7CA", "#8B8B98", "#52525B", "#242231", "#000000" };
        foreach (var (saturation, lightness) in new[] { (0.9, 0.85), (0.9, 0.68), (0.75, 0.5), (0.45, 0.16) })
            for (int hue = 0; hue < 8; hue++)
                colors.Add(FromHsl(hue * 45 + 10, saturation, lightness));
        return colors.Select(hex => new ColorSwatch(hex, AppearanceResources.Solid(hex))).ToArray();
    }

    private static string FromHsl(double hue, double saturation, double lightness)
    {
        double chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation, sector = hue / 60;
        double x = chroma * (1 - Math.Abs(sector % 2 - 1)), m = lightness - chroma / 2;
        var (r, g, b) = (int)sector switch
        {
            0 => (chroma, x, 0d), 1 => (x, chroma, 0d), 2 => (0d, chroma, x),
            3 => (0d, x, chroma), 4 => (x, 0d, chroma), _ => (chroma, 0d, x)
        };
        static int Channel(double value) => (int)Math.Round(Math.Clamp(value, 0, 1) * 255);
        return $"#{Channel(r + m):X2}{Channel(g + m):X2}{Channel(b + m):X2}";
    }
}

internal sealed class ParameterCommand(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute(parameter);
}

// Estado del panel de apariencia. No guarda una copia: lee y propone cambios sobre AppearanceService,
// que avisa a la ventana de letras. Así la vista previa y el panel nunca se desfasan.
internal sealed class AppearanceViewModel : INotifyPropertyChanged, IDisposable
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-AR");
    private readonly AppearanceService service;
    private bool applied, disposed;
    private string error = "";

    public AppearanceViewModel(AppearanceService service, IReadOnlyList<string> fonts)
    {
        this.service = service;
        Fonts = fonts;
        var select = new ParameterCommand(card => { if (card is ThemeCard chosen) SelectTheme(chosen.Id); });
        Themes = AppearanceThemes.All.Select(theme => new ThemeCard(theme, select)).ToArray();
        ActiveColor = new("Letra activa", () => Look.ActiveLyricColor, color => Change(Look with { ActiveLyricColor = color }));
        InactiveColor = new("Letras secundarias", () => Look.InactiveLyricColor, color => Change(Look with { InactiveLyricColor = color }));
        BackgroundColor = new("Fondo", () => Look.BackgroundColor, color => Change(Look with { BackgroundColor = color }));
        ResetCommand = new RelayCommand(Reset);
        ApplyCommand = new RelayCommand(() => { if (Apply()) CloseRequested?.Invoke(); });
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke());
        service.Changed += Refresh;
        Refresh();
    }

    private AppearanceSettings Look => service.Current;

    public event Action? CloseRequested;
    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<ThemeCard> Themes { get; }
    public IReadOnlyList<string> Fonts { get; }
    public IReadOnlyList<AppearanceOption> Weights { get; } =
        [new("Fina", 300), new("Normal", 400), new("Semi", 600), new("Negrita", 700)];
    public IReadOnlyList<AppearanceOption> Alignments { get; } =
        [new("Izquierda", LyricAlignment.Left), new("Centro", LyricAlignment.Center), new("Derecha", LyricAlignment.Right)];
    public ColorSetting ActiveColor { get; }
    public ColorSetting InactiveColor { get; }
    public ColorSetting BackgroundColor { get; }
    public ICommand ResetCommand { get; }
    public ICommand ApplyCommand { get; }
    public ICommand CancelCommand { get; }

    public bool IsCustom => AppearanceThemes.IsCustom(Look);
    public string ThemeStatus => (AppearanceThemes.Find(Look.ThemeId)?.Name ?? "") + (IsCustom ? " · personalizado" : "");

    public string FontFamily
    {
        get => Look.FontFamily;
        set { if (!string.IsNullOrWhiteSpace(value)) Change(Look with { FontFamily = value }); }
    }

    public double FontSize
    {
        get => Look.FontSize;
        set => Change(Look with { FontSize = value });
    }

    public string FontSizeText => Look.FontSize.ToString("0", Culture) + " px";

    public object? FontWeight
    {
        get => Look.FontWeight;
        set { if (value is int weight) Change(Look with { FontWeight = weight }); }
    }

    public object? TextAlignment
    {
        get => Look.TextAlignment;
        set { if (value is LyricAlignment alignment) Change(Look with { TextAlignment = alignment }); }
    }

    public double LineSpacing
    {
        get => Look.LineSpacing;
        set => Change(Look with { LineSpacing = value });
    }

    public string LineSpacingText => Look.LineSpacing.ToString("0.00", Culture) + "×";

    public double BackgroundOpacityPercent
    {
        get => Math.Round(Look.BackgroundOpacity * 100);
        set => Change(Look with { BackgroundOpacity = value / 100 });
    }

    public string BackgroundOpacityText => BackgroundOpacityPercent.ToString("0", Culture) + " %";

    public string Error
    {
        get => error;
        private set
        {
            error = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
        }
    }

    // Elegir un tema reemplaza todos los valores, incluso los personalizados sobre ese mismo tema.
    public void SelectTheme(string id)
    {
        if (AppearanceThemes.Find(id) is { } theme) Change(theme.Settings);
    }

    public void Reset() => Change(AppearanceThemes.Classic.Settings);

    public bool Apply()
    {
        try
        {
            service.Commit();
            applied = true;
            Error = "";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Error = "No se pudieron guardar las preferencias. Revisá el acceso a la carpeta de Voca.";
            return false;
        }
    }

    // Cerrar el panel sin aplicar deja la apariencia como estaba guardada.
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        service.Changed -= Refresh;
        if (!applied) service.Revert();
    }

    private void Change(AppearanceSettings settings)
    {
        applied = false;
        service.Preview(settings);
    }

    private void Refresh()
    {
        foreach (var card in Themes) card.IsSelected = card.Id == Look.ThemeId;
        ActiveColor.Refresh();
        InactiveColor.Refresh();
        BackgroundColor.Refresh();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
