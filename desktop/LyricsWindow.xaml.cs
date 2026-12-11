using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Voca;

internal partial class LyricsWindow : Window
{
    private readonly PlaybackClock clock = new();
    private readonly LocalLyrics library;
    private readonly LrclibClient client;
    private LyricsSearch? search;
    private SearchWindow? picker;
    private int delayMs;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private Lyrics lyrics = Lyrics.Empty;
    private string? loadError;
    private readonly string? boundsFile;
    // El navegador puede terminar el proceso sin cerrar la ventana: se guarda poco después de mover o redimensionar.
    private readonly DispatcherTimer boundsSaver = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool lyricsOnly;
    private static readonly DropShadowEffect LyricsShadow = CreateShadow();
    private const double CurrentSize = 24, CurrentLineHeight = 28, NextSize = 15, MinScale = 0.6;

    public LyricsWindow(LocalLyrics library, LrclibClient client, string? boundsFile = null)
    {
        InitializeComponent();
        this.library = library;
        this.client = client;
        this.boundsFile = boundsFile;
        var work = SystemParameters.WorkArea;
        Width = Math.Min(Width, work.Width);
        Left = work.Left + (work.Width - Width) / 2;
        Top = Math.Max(work.Top, work.Bottom - Height - 24);
        LoadBounds();
        SetLyricsOnly(lyricsOnly);
        timer.Tick += (_, _) => RenderLyrics();
        boundsSaver.Tick += (_, _) => { boundsSaver.Stop(); SaveBounds(); };
        SizeChanged += (_, _) => QueueSaveBounds();
        LocationChanged += (_, _) => QueueSaveBounds();
        Closing += (_, _) => { boundsSaver.Stop(); SaveBounds(); };
        Closed += (_, _) => { timer.Stop(); ReleaseSearch(); };
        Receive(PlaybackFrame.Idle);
    }

    public void Receive(PlaybackFrame frame)
    {
        if (clock.Frame.Id != frame.Id)
        {
            ReleaseSearch();
            loadError = null;
            lyrics = Lyrics.Empty;
            delayMs = 0;
            try
            {
                if (frame.Id is not null)
                {
                    lyrics = library.Load(frame.Id);
                    delayMs = library.ReadDelay(frame.Id);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            { loadError = "No se pudo leer el .lrc vinculado."; }
        }
        clock.Update(frame);
        if (frame.Id is not null && lyrics.Count == 0 && loadError is null &&
            search is null && frame.Title.Length > 0 && frame.Title != frame.Id)
            _ = GetSearch().RunAsync(frame.Title, frame.Artist, frame.DurationSeconds, debounce: true);
        Track.Text = frame.Id is null ? "YouTube Music" : string.Join(" · ", new[] { frame.Title, frame.Artist }.Where(s => s.Length > 0));
        FindButton.IsEnabled = ImportButton.IsEnabled = frame.Id is not null;
        Footer.DataContext = frame;
        Status.Text = frame.State switch
        {
            "playing" => "En reproducción", "paused" => "En pausa", "waiting" => "Cargando audio", _ => "En espera"
        };
        Refresh();
    }

    private void Refresh()
    {
        DelayControls.Visibility = lyrics.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        DelayLabel.Text = (delayMs / 1000d).ToString("+0.0;-0.0;0.0", CultureInfo.GetCultureInfo("es-AR")) + " s";
        timer.IsEnabled = clock.Frame.State == "playing" && lyrics.Count > 0;
        RenderLyrics();
    }

    private void RenderLyrics()
    {
        var (current, next) = lyrics.At(clock.PositionMs - delayMs);
        if (lyrics.Count == 0 && Header.Visibility != Visibility.Visible) (current, next) = ("", "");
        else if (clock.Frame.Id is null) current = "Reproducí un tema en YouTube Music";
        else if (lyrics.Count == 0)
        {
            current = loadError ?? (search?.Results.Length > 0 ? "Elegí una versión en Buscar letra" : "Buscá una letra o vinculá un .lrc");
            next = search?.Message ?? "";
        }
        if (Current.Text == current && NextLine.Text == next) return;
        Current.Text = current;
        NextLine.Text = next;
        FitLyrics();
    }

    private void LyricsAreaSizeChanged(object sender, SizeChangedEventArgs e) => FitLyrics();

    // Las líneas largas se ajustan al ancho. Si aun así no entran en el alto disponible,
    // se reduce la letra hasta MinScale; al agrandar la ventana vuelve al tamaño normal.
    private void FitLyrics()
    {
        double width = LyricsArea.ActualWidth, height = LyricsArea.ActualHeight;
        if (width <= 0 || height <= 0) return;
        for (var scale = 1.0; ; scale -= 0.05)
        {
            scale = Math.Max(scale, MinScale);
            Current.FontSize = CurrentSize * scale;
            Current.LineHeight = CurrentLineHeight * scale;
            NextLine.FontSize = NextSize * scale;
            LyricsPanel.Measure(new Size(width, double.PositiveInfinity));
            if (LyricsPanel.DesiredSize.Height <= height || scale <= MinScale) break;
        }
    }

    private void LoadBounds()
    {
        if (boundsFile is null) return;
        try
        {
            if (!File.Exists(boundsFile)) return;
            var values = File.ReadAllText(boundsFile).Split(';')
                .Select(v => double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
            // window.txt: izquierda;arriba;ancho;alto y, desde el modo solo letra, un quinto valor 0 o 1.
            if (values.Length is not (4 or 5) || values.Any(v => !double.IsFinite(v))) return;
            lyricsOnly = values.Length == 5 && values[4] == 1;
            var (left, top, width, height) = (values[0], values[1], values[2], values[3]);
            var work = SystemParameters.WorkArea;
            Width = Math.Clamp(width, MinWidth, Math.Max(MinWidth, work.Width));
            Height = Math.Clamp(height, MinHeight, Math.Max(MinHeight, work.Height));
            // Solo se recupera la posición si la ventana queda visible en los monitores actuales.
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (screen.Contains(new Point(left + 40, top + 15)) && screen.Contains(new Point(left + Width - 40, top + 15)))
            {
                Left = left;
                Top = top;
            }
            else
            {
                Left = work.Left + (work.Width - Width) / 2;
                Top = Math.Max(work.Top, work.Bottom - Height - 24);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            // Un archivo dañado no impide abrir la ventana con el tamaño por defecto.
        }
    }

    private void QueueSaveBounds()
    {
        if (boundsFile is null || !IsLoaded) return;
        boundsSaver.Stop();
        boundsSaver.Start();
    }

    private void SaveBounds()
    {
        if (boundsFile is null || WindowState != WindowState.Normal) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(boundsFile)!);
            File.WriteAllText(boundsFile, string.Join(";", new[] { Left, Top, Width, Height, lyricsOnly ? 1 : 0 }
                .Select(v => Math.Round(v).ToString(CultureInfo.InvariantCulture))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private LyricsSearch GetSearch()
    {
        if (search is null)
        {
            search = new LyricsSearch(client);
            search.Changed += RenderLyrics;
        }
        return search;
    }

    private void ReleaseSearch()
    {
        picker?.Close();
        if (search is null) return;
        search.Changed -= RenderLyrics;
        search.Dispose();
        search = null;
    }

    private void FindClick(object sender, RoutedEventArgs e)
    {
        var track = clock.Frame;
        if (track.Id is null) return;
        if (picker is not null) { picker.Activate(); return; }
        var session = GetSearch();
        picker = new SearchWindow(track, session, lyrics.LrclibId) { Owner = this };
        picker.Closed += (_, _) => picker = null;
        picker.Chosen += result =>
        {
            if (clock.Frame.Id != track.Id) return;
            try
            {
                lyrics = library.SelectResult(track.Id, result.Id, result.SyncedLyrics!);
                loadError = null;
                ReleaseSearch();
                Refresh();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            { MessageBox.Show(this, ex.Message, "Guardar letra"); }
        };
        picker.Show();
        if (!session.Started && !string.IsNullOrWhiteSpace(track.Title) && track.Title != track.Id)
            _ = session.RunAsync(track.Title, track.Artist, track.DurationSeconds);
    }

    private void EarlierClick(object sender, RoutedEventArgs e) => AdjustDelay(-500);
    private void LaterClick(object sender, RoutedEventArgs e) => AdjustDelay(500);

    private void AdjustDelay(int deltaMs)
    {
        if (clock.Frame.Id is not { } id || lyrics.Count == 0) return;
        try
        {
            delayMs = library.AdjustDelay(id, deltaMs);
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        { MessageBox.Show(this, ex.Message, "Guardar desfase"); }
    }

    private void ImportClick(object sender, RoutedEventArgs e)
    {
        var track = clock.Frame;
        if (track.Id is null) return;
        var picker = new OpenFileDialog { Filter = "Letra sincronizada (*.lrc)|*.lrc", Title = "Vincular letra a " + track.Title };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var imported = library.Import(track.Id, picker.FileName);
            if (clock.Frame.Id == track.Id)
            {
                lyrics = imported;
                loadError = null;
                ReleaseSearch();
                Refresh();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(this, ex.Message, "Vincular letra", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void LyricsOnlyClick(object sender, RoutedEventArgs e)
    {
        SetLyricsOnly(!lyricsOnly);
        SaveBounds();
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !lyricsOnly) return;
        SetLyricsOnly(false);
        LyricsOnlyButton.Focus();
        SaveBounds();
        e.Handled = true;
    }

    private void SetLyricsOnly(bool enabled)
    {
        lyricsOnly = enabled;
        EyeSlash.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        LyricsOnlyButton.ToolTip = enabled ? "Mantener los controles visibles" : "Mostrar solo la letra (Esc para volver)";
        System.Windows.Automation.AutomationProperties.SetName(LyricsOnlyButton, enabled ? "Mantener los controles visibles" : "Mostrar solo la letra");
        SetChromeVisible(!enabled);
    }

    private void RevealChrome(object sender, MouseEventArgs e)
    {
        if (lyricsOnly) SetChromeVisible(true);
    }

    private void HideChrome(object sender, MouseEventArgs e)
    {
        if (lyricsOnly) SetChromeVisible(false);
    }

    private void SetChromeVisible(bool visible)
    {
        // Hidden conserva el lugar de los versos y saca los controles del recorrido de teclado y mouse.
        Panel.Visibility = Header.Visibility = Track.Visibility = Footer.Visibility = Grip.Visibility =
            visible ? Visibility.Visible : Visibility.Hidden;
        LyricsPanel.Effect = visible ? null : LyricsShadow;
        RenderLyrics();
    }

    private static DropShadowEffect CreateShadow()
    {
        var shadow = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 0, BlurRadius = 8, Opacity = 0.95 };
        shadow.Freeze();
        return shadow;
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
