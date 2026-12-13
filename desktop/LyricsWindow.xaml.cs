using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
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
    private readonly VocaCloudClient? cloud;
    private LyricsSearch? search;
    private SearchWindow? picker;
    // autoPick: la búsqueda automática de este tema todavía puede elegir sola. autoLoading: sesión cuya letra se está descargando.
    private bool autoPick;
    private LyricsSearch? autoLoading;
    private int delayMs;
    private bool following;
    private Lyrics lyrics = Lyrics.Empty;
    private string? loadError;
    private readonly string? boundsFile;
    // El navegador puede terminar el proceso sin cerrar la ventana: se guarda poco después de mover o redimensionar.
    private readonly DispatcherTimer boundsSaver = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private bool lyricsOnly;
    private static readonly DropShadowEffect LyricsShadow = CreateShadow();
    private const double CurrentSize = 24, CurrentLineHeight = 28, NextSize = 15, MinScale = 0.6;
    // Teleprompter: todas las líneas comparten tamaño para que el rollo no salte al cambiar de verso.
    private const double RollSize = 21, RollLineHeight = 27, RollGap = 7, GlideMs = 650;
    private const int PastCount = 2, LaterCount = 5;
    private Lyrics? rolled;
    private int rolledIndex;
    private readonly VocaMenuItem lyricsOnlyItem;
    private readonly AppearanceService appearance;
    private AppearanceWindow? appearancePanel;
    private readonly AccountSession? account;
    private readonly Action<Uri> openPage;
    private readonly Action<string> openFolder;
    private readonly VocaMenuItem[] fixedItems;
    private AccountWindow? accountPanel;
    // Voca Ratings es opcional: sin Voca Cloud no hay cliente y el menú queda como siempre.
    private readonly VocaRatingsClient? ratings;
    private RatingWindow? ratingPanel;
    private readonly PrivacyService privacy;
    private readonly LyricsStorage storage;
    private PrivacyWindow? privacyPanel;
    private FirstRunWindow? firstRunPanel;
    private VocaMenuItem[] ratingItems = [];
    // Tema cuya letra se borró desde Privacidad: no se vuelve a buscar sola hasta que cambie la canción.
    private string? cleared;
    internal const string StarIcon = "M8,1.5 L10,6 L15,6.5 L11.2,9.8 L12.4,14.5 L8,12 L3.6,14.5 L4.8,9.8 L1,6.5 L6,6 Z",
        FlagIcon = "M3,15 V2 H12 L10,5 L12,8 H3";

    internal static string AppVersion { get; } =
        (typeof(LyricsWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(LyricsWindow).Assembly.GetName().Version?.ToString(3) ?? "").Split('+')[0];

    public LyricsWindow(LocalLyrics library, LrclibClient client, string? boundsFile = null, VocaCloudClient? cloud = null,
        AppearanceService? appearance = null, AccountSession? account = null, Action<Uri>? openPage = null,
        VocaRatingsClient? ratings = null, PrivacyService? privacy = null, Action<string>? openFolder = null)
    {
        InitializeComponent();
        this.privacy = privacy ?? new PrivacyService();
        this.openFolder = openFolder ?? (path => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose());
        storage = new LyricsStorage(library.Folder);
        this.account = account;
        this.ratings = ratings;
        this.openPage = openPage ?? (uri => Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose());
        this.appearance = appearance ?? new AppearanceService();
        AppearanceResources.Apply(Resources, this.appearance.Current);
        this.appearance.Changed += ApplyAppearance;
        this.library = library;
        this.client = client;
        this.cloud = cloud;
        this.boundsFile = boundsFile;
        var work = SystemParameters.WorkArea;
        Width = Math.Min(Width, work.Width);
        Left = work.Left + (work.Width - Width) / 2;
        Top = Math.Max(work.Top, work.Bottom - Height - 24);
        LoadBounds();
        lyricsOnlyItem = new(VocaMenuGroup.Apariencia, "Solo letra",
            "M1,9 Q9,-3 17,9 Q9,21 1,9 Z M11.5,9 A2.5,2.5 0 1 1 6.5,9 A2.5,2.5 0 1 1 11.5,9 Z", new RelayCommand(ToggleLyricsOnly));
        bool hasTrack() => clock.Frame.Id is not null;
        bool canSearch() => clock.Frame.Id is not null && this.privacy.Lrclib;
        // Valorar y reportar solo tienen sentido con una letra en uso. Nunca se ofrecen solos: están en el menú.
        bool hasLyrics() => clock.Frame.Id is not null && lyrics.Count > 0;
        ratingItems = ratings is null ? [] :
        [
            new(VocaMenuGroup.Letras, "Valorar letra actual", StarIcon, new RelayCommand(() => ShowRating(RatingMode.Rate), hasLyrics)),
            new(VocaMenuGroup.Letras, "Reportar un problema", FlagIcon, new RelayCommand(() => ShowRating(RatingMode.Report), hasLyrics))
        ];
        fixedItems =
        [
            new(VocaMenuGroup.Apariencia, "Apariencia",
                "M8,1.5 C8,1.5 3,7 3,10.2 A5,5 0 0 0 13,10.2 C13,7 8,1.5 8,1.5 Z", new RelayCommand(ShowAppearance)),
            lyricsOnlyItem,
            new(VocaMenuGroup.Letras, "Buscar letra", "M10,5.5 A4.5,4.5 0 1 1 1,5.5 A4.5,4.5 0 1 1 10,5.5 M9,9 L13,13",
                new RelayCommand(FindLyrics, canSearch)),
            new(VocaMenuGroup.Letras, "Vincular .lrc", "M3,1 H9 L13,5 V15 H3 Z M9,1 V5 H13 M6,9 H10 M6,12 H10",
                new RelayCommand(ImportLyrics, hasTrack)),
            .. ratingItems,
            new(VocaMenuGroup.Configuracion, "Privacidad",
                "M8,1.5 L13.5,3.5 V8 C13.5,11.4 11,13.6 8,14.6 C5,13.6 2.5,11.4 2.5,8 V3.5 Z M5.8,8 L7.4,9.6 L10.3,6.5",
                new RelayCommand(ShowPrivacy)),
            new(VocaMenuGroup.Aplicacion, "Acerca de Voca", "M8,1 A7,7 0 1 1 7.99,1 Z M8,7.2 V11.5 M8,4.5 V4.6",
                new RelayCommand(ShowAbout)) { Hint = AppVersion },
            // Cerrar la ventana principal termina el proceso (ShutdownMode.OnMainWindowClose): Salir hace lo mismo.
            new(VocaMenuGroup.Salir, "Salir", "M6,2 H2 V14 H6 M6,8 H14 M11,5 L14,8 L11,11", new RelayCommand(Close))
        ];
        BuildMenu();
        if (account is not null) account.Changed += BuildMenu;
        this.privacy.Changed += PrivacyChanged;
        // Primera ejecución: hasta que la persona elija no sale ninguna consulta, y se lo preguntamos al abrir.
        Loaded += (_, _) => { if (this.privacy.FirstRunPending) ShowFirstRun(); };
        SetLyricsOnly(lyricsOnly);
        for (int i = 0; i < PastCount; i++) PastLines.Children.Add(RollLine());
        for (int i = 0; i < LaterCount; i++) LaterLines.Children.Add(RollLine());
        boundsSaver.Tick += (_, _) => { boundsSaver.Stop(); SaveBounds(); };
        SizeChanged += (_, _) => QueueSaveBounds();
        LocationChanged += (_, _) => QueueSaveBounds();
        Closing += (_, _) => { boundsSaver.Stop(); SaveBounds(); };
        Closed += (_, _) => { Follow(false); ReleaseSearch(); this.appearance.Changed -= ApplyAppearance;
            this.privacy.Changed -= PrivacyChanged;
            if (this.account is not null) this.account.Changed -= BuildMenu;
        };
        Receive(PlaybackFrame.Idle);
    }

    public void Receive(PlaybackFrame frame)
    {
        if (clock.Frame.Id != frame.Id)
        {
            ReleaseSearch();
            cleared = null;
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
            CommandManager.InvalidateRequerySuggested();
        }
        clock.Update(frame);
        StartAutoSearch();
        // La duración puede llegar después que los resultados: se reintenta con cada cuadro hasta decidir.
        AutoSelect();
        Track.Text = frame.Id is null ? "YouTube Music" : string.Join(" · ", new[] { frame.Title, frame.Artist }.Where(s => s.Length > 0));
        ImportButton.IsEnabled = frame.Id is not null;
        FindButton.IsEnabled = frame.Id is not null && privacy.Lrclib;
        Footer.DataContext = frame;
        Status.Text = frame.State switch
        {
            "playing" => "En reproducción", "paused" => "En pausa", "waiting" => "Cargando audio", _ => "En espera"
        };
        Refresh();
    }

    // Busca sola la letra de un tema que no tiene una guardada. Solo si la persona lo permite en Privacidad.
    private void StartAutoSearch()
    {
        var frame = clock.Frame;
        if (!privacy.AutoSearch || frame.Id is null || frame.Id == cleared || lyrics.Count > 0 || loadError is not null ||
            search is not null || frame.Title.Length == 0 || frame.Title == frame.Id) return;
        var session = GetSearch();
        autoPick = true;
        _ = session.RunAsync(frame.Title, frame.Artist, frame.DurationSeconds, debounce: true, track: frame, latest: () => clock.Frame);
    }

    // Un cambio en Privacidad vale en el acto: se cancela lo que ya no está permitido y se retoma lo que sí.
    private void PrivacyChanged()
    {
        // Sin LRCLIB no queda búsqueda posible; sin búsqueda automática se suelta la que nadie pidió.
        if (search is not null && (!privacy.Lrclib || (!privacy.AutoSearch && picker is null && lyrics.Count == 0)))
            ReleaseSearch();
        if (!privacy.Community) ratingPanel?.Close();
        if (!privacy.Session) accountPanel?.Close();
        BuildMenu();
        FindButton.IsEnabled = clock.Frame.Id is not null && privacy.Lrclib;
        CommandManager.InvalidateRequerySuggested();
        StartAutoSearch();
        RenderLyrics();
    }

    internal void ShowFirstRun()
    {
        if (firstRunPanel is not null) { firstRunPanel.Activate(); return; }
        firstRunPanel = new FirstRunWindow(new FirstRunViewModel(privacy, openPage)) { Owner = this };
        firstRunPanel.Closed += (_, _) => firstRunPanel = null;
        firstRunPanel.Show();
    }

    private void ShowPrivacy()
    {
        if (privacyPanel is not null) { privacyPanel.Activate(); return; }
        var model = new PrivacyViewModel(privacy, storage, appearance, account, openPage, openFolder, ShowAccount, ReloadLyrics);
        privacyPanel = new PrivacyWindow(model) { Owner = this };
        privacyPanel.Closed += (_, _) => privacyPanel = null;
        privacyPanel.Show();
    }

    // Tras borrar archivos desde Privacidad: vuelve a leer del disco la letra y el desfase del tema que suena.
    internal void ReloadLyrics()
    {
        if (clock.Frame.Id is not { } id) return;
        bool had = lyrics.Count > 0;
        loadError = null;
        try
        {
            lyrics = library.Load(id);
            delayMs = library.ReadDelay(id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            lyrics = Lyrics.Empty;
            delayMs = 0;
            loadError = "No se pudo leer el .lrc vinculado.";
        }
        if (had && lyrics.Count == 0)
        {
            // La persona acaba de borrarla: no se la vuelve a descargar por su cuenta.
            cleared = id;
            ReleaseSearch();
        }
        CommandManager.InvalidateRequerySuggested();
        Refresh();
    }

    private void Refresh()
    {
        DelayControls.Visibility = lyrics.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        DelayLabel.Text = (delayMs / 1000d).ToString("+0.0;-0.0;0.0", CultureInfo.GetCultureInfo("es-AR")) + " s";
        Follow(clock.Frame.State == "playing" && lyrics.Count > 0);
        RenderLyrics();
    }

    // Mientras suena, el rollo se recalcula en cada cuadro de pantalla para moverse sin saltos.
    private void Follow(bool enabled)
    {
        if (enabled == following) return;
        following = enabled;
        if (enabled) CompositionTarget.Rendering += OnFrame;
        else CompositionTarget.Rendering -= OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e) => RenderLyrics();

    private void RenderLyrics()
    {
        long position = clock.PositionMs - delayMs;
        if (lyrics.Count > 0)
        {
            int index = lyrics.IndexAt(position);
            if (rolled != lyrics || rolledIndex != index) Roll(index);
            Scroll(position, index);
            return;
        }
        string current, next = "";
        if (Header.Visibility != Visibility.Visible) current = "";
        else if (clock.Frame.Id is null) current = "Reproducí un tema en YouTube Music";
        else
        {
            current = loadError ?? (search is not null && ReferenceEquals(autoLoading, search) ? "Cargando la letra…" :
                search?.Results.Length > 0 ? "Elegí una versión en Buscar letra" :
                privacy.Lrclib ? "Buscá una letra o vinculá un .lrc" : "Vinculá un .lrc para ver la letra");
            next = search?.Message ?? (privacy.Lrclib ? "" : privacy.ConsentPending ? LyricsSearch.Pending : LyricsSearch.Disabled);
        }
        if (rolled is null && Current.Text == current && NextLine.Text == next) return;
        if (rolled is not null) ShowMessageLayout();
        Current.Text = current;
        NextLine.Text = next;
        FitLyrics();
    }

    // Coloca el verso actual en la línea principal, el siguiente debajo y unos pocos más a cada lado.
    private void Roll(int index)
    {
        bool entering = rolled is null;
        rolled = lyrics;
        if (entering)
        {
            LyricsPanel.VerticalAlignment = VerticalAlignment.Top;
            // Sin este margen WPF recorta el rollo al alto del área antes de desplazarlo.
            LyricsPanel.Margin = new Thickness(0, 0, 0, -10000);
            FadeEdges();
        }
        rolledIndex = index;
        Current.Text = TextAt(index);
        NextLine.Text = TextAt(index + 1);
        for (int i = 0; i < PastCount; i++)
            SetRollLine((TextBlock)PastLines.Children[i], TextAt(index - PastCount + i), 0.38);
        for (int i = 0; i < LaterCount; i++)
            SetRollLine((TextBlock)LaterLines.Children[i], TextAt(index + 2 + i), Math.Max(0.25, 0.62 - i * 0.12));
        NextLine.Opacity = 0.78;
        FitLyrics();
        LyricsArea.UpdateLayout();
    }

    private string TextAt(int index) => index >= 0 && index < lyrics.Count ? lyrics[index].Text : "";

    private static void SetRollLine(TextBlock line, string text, double opacity)
    {
        line.Text = text;
        line.Opacity = opacity;
    }

    // El rollo deriva despacio durante el verso y se desliza al siguiente justo antes de que empiece:
    // así el movimiento marca el ritmo de la letra. La velocidad del video ya está en clock.PositionMs.
    private void Scroll(long position, int index)
    {
        double y = Current.TranslatePoint(new Point(), LyricsPanel).Y;
        if (index >= 0 && index + 1 < lyrics.Count && SystemParameters.ClientAreaAnimation)
        {
            double start = lyrics[index].TimeMs, end = lyrics[index + 1].TimeMs, gap = Math.Max(1, end - start);
            double progress = Math.Clamp((position - start) / gap, 0, 1);
            double glide = Math.Min(GlideMs, gap / 2);
            double t = Math.Clamp((position - (end - glide)) / glide, 0, 1);
            double eased = 0.25 * progress + 0.75 * t * t * (3 - 2 * t);
            y += (NextLine.TranslatePoint(new Point(), LyricsPanel).Y - y) * eased;
        }
        LyricsShift.Y = Math.Round(RollAnchor() - y, 1);
    }

    // Altura donde se lee el verso actual: más arriba en ventanas bajas para que se vea el siguiente.
    private double RollAnchor()
    {
        double height = LyricsArea.ActualHeight;
        return height * (height < 140 ? 0.22 : 0.36);
    }

    // Los versos se desvanecen hacia arriba y hacia abajo. El degradado va en coordenadas del área,
    // porque el rollo excede sus límites y desplazaría un degradado relativo.
    private void FadeEdges()
    {
        double height = LyricsArea.ActualHeight;
        if (rolled is null || height <= 0) return;
        double top = RollAnchor() * 0.6 / height, bottom = height < 140 ? 0.84 : 0.74;
        var fade = new LinearGradientBrush(new GradientStopCollection
        {
            new(Colors.Transparent, 0), new(Colors.Black, top), new(Colors.Black, bottom), new(Colors.Transparent, 1)
        }, new Point(0, 0), new Point(0, height)) { MappingMode = BrushMappingMode.Absolute };
        fade.Freeze();
        LyricsArea.OpacityMask = fade;
    }

    private void ShowMessageLayout()
    {
        rolled = null;
        LyricsPanel.VerticalAlignment = VerticalAlignment.Center;
        LyricsPanel.Margin = new Thickness(0);
        LyricsArea.OpacityMask = null;
        LyricsShift.Y = 0;
        foreach (TextBlock line in PastLines.Children) line.Text = "";
        foreach (TextBlock line in LaterLines.Children) line.Text = "";
        Current.Margin = new Thickness(0);
        NextLine.Margin = new Thickness(0, 3, 0, 0);
        NextLine.Opacity = 1;
    }

    private TextBlock RollLine()
    {
        var line = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, RollGap) };
        line.SetResourceReference(TextBlock.ForegroundProperty, AppearanceResources.Inactive);
        return line;
    }

    // Los recursos cambian colores, fuente, grosor y alineación. El tamaño y el espaciado se recalculan acá,
    // sin tocar el reloj ni la letra: el rollo sigue desde la misma posición.
    private void ApplyAppearance()
    {
        AppearanceResources.Apply(Resources, appearance.Current);
        UpdateLyricsShadow();
        FitLyrics();
        if (rolled is null) return;
        LyricsArea.UpdateLayout();
        RenderLyrics();
    }

    private void ShowAppearance()
    {
        if (appearancePanel is not null) { appearancePanel.Activate(); return; }
        appearancePanel = new AppearanceWindow(new AppearanceViewModel(appearance, AppearanceFonts.Names)) { Owner = this };
        appearancePanel.Closed += (_, _) => appearancePanel = null;
        appearancePanel.Show();
    }

    // La cuenta es opcional: sin servicio de cuentas el menú queda como siempre, y con él suma un grupo propio
    // que cambia según el estado de la sesión. Nada de esto toca las letras ni la reproducción.
    private void BuildMenu()
    {
        const string person = "M8,8 A3.5,3.5 0 1 1 8.01,8 Z M1.5,15 C1.5,11 4.5,10 8,10 C11.5,10 14.5,11 14.5,15";
        // Valorar y reportar dependen de Voca Cloud: desactivado en Privacidad, no se ofrecen.
        var shown = privacy.Community ? fixedItems : fixedItems.Except(ratingItems).ToArray();
        // La cuenta en el menú es la sesión viva, que solo existe con Voca Cloud activado. Una sesión en pausa se
        // administra desde Privacidad, donde se explica qué implica cada acción.
        if (account is null || !privacy.Session || account.State == AccountState.Paused) { MainMenu.Items = shown; return; }
        VocaMenuItem[] items = account.State switch
        {
            AccountState.Authenticating =>
            [
                new(VocaMenuGroup.Cuenta, "Cancelar inicio de sesión", "M3,3 L13,13 M13,3 L3,13", new RelayCommand(account.CancelSignIn))
                    { Hint = "En el navegador" }
            ],
            AccountState.Authenticated or AccountState.Offline =>
            [
                new(VocaMenuGroup.Cuenta, "Mi cuenta", person, new RelayCommand(ShowAccount))
                {
                    Hint = account.State == AccountState.Offline ? "Sin conexión"
                        : account.Profile is { } profile ? "@" + profile.Username : null
                },
                new(VocaMenuGroup.Cuenta, "Cerrar sesión", "M10,2 H14 V14 H10 M10,8 H2 M5,5 L2,8 L5,11",
                    new RelayCommand(() => _ = account.SignOutAsync()))
            ],
            _ =>
            [
                new(VocaMenuGroup.Cuenta, "Iniciar sesión", person, new RelayCommand(() => _ = account.SignInAsync()))
                {
                    Hint = account.State == AccountState.SessionExpired ? "Sesión vencida"
                        : account.Notice is null ? null : "No se completó"
                }
            ]
        };
        MainMenu.Items = [.. shown, .. items];
    }

    private void ShowAccount()
    {
        if (account?.State is not (AccountState.Authenticated or AccountState.Offline)) return;
        if (accountPanel is not null) { accountPanel.Activate(); return; }
        accountPanel = new AccountWindow(account, openPage) { Owner = this };
        accountPanel.Closed += (_, _) => accountPanel = null;
        accountPanel.Show();
    }

    private void ShowRating(RatingMode mode)
    {
        var track = clock.Frame;
        if (ratings is null || !privacy.Community || track.Id is null || lyrics.Count == 0) return;
        ratingPanel?.Close();
        // Si la ventana actualiza la letra guardada, se muestra la nueva sin cambiar de tema ni de desfase.
        var panel = new RatingWindow(mode, track, library, ratings, cloud, client, updated =>
        {
            if (clock.Frame.Id != track.Id) return;
            lyrics = updated;
            loadError = null;
            Refresh();
        }, privacy) { Owner = this };
        ratingPanel = panel;
        panel.Closed += (_, _) => { if (ReferenceEquals(ratingPanel, panel)) ratingPanel = null; };
        panel.Show();
    }

    private void LyricsAreaSizeChanged(object sender, SizeChangedEventArgs e)
    {
        FitLyrics();
        if (rolled is null) return;
        FadeEdges();
        RenderLyrics();
    }

    // Avisos: las líneas largas se ajustan al ancho y, si no entran en el alto, se reducen hasta MinScale.
    // Teleprompter: el rollo puede exceder el área, así que el tamaño depende solo del alto disponible.
    private void FitLyrics()
    {
        double width = LyricsArea.ActualWidth, height = LyricsArea.ActualHeight;
        if (width <= 0 || height <= 0) return;
        // Las medidas originales corresponden a Voca Classic: el tamaño elegido las escala todas por igual.
        double size = appearance.Current.FontSize / RollSize, spacing = size * appearance.Current.LineSpacing;
        if (rolled is not null)
        {
            double scale = Math.Clamp(height / 100, 0.7, 1);
            foreach (var line in PastLines.Children.Cast<TextBlock>().Concat(new[] { Current, NextLine })
                         .Concat(LaterLines.Children.Cast<TextBlock>()))
            {
                line.FontSize = RollSize * size * scale;
                line.LineHeight = RollLineHeight * spacing * scale;
                line.Margin = new Thickness(0, 0, 0, RollGap * spacing * scale);
            }
            return;
        }
        for (var scale = 1.0; ; scale -= 0.05)
        {
            scale = Math.Max(scale, MinScale);
            Current.FontSize = CurrentSize * size * scale;
            Current.LineHeight = CurrentLineHeight * spacing * scale;
            NextLine.FontSize = NextSize * size * scale;
            NextLine.LineHeight = double.NaN;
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
            search = new LyricsSearch(client, cloud, privacy);
            search.Changed += SearchChanged;
        }
        return search;
    }

    private void SearchChanged()
    {
        AutoSelect();
        RenderLyrics();
    }

    // Tras la búsqueda automática, una coincidencia confiable (AutoMatch) se guarda y se muestra sin pasar por
    // Buscar letra. Se intenta una sola vez por tema; si no hay certeza o la descarga falla, quedan las candidatas.
    private async void AutoSelect()
    {
        var track = clock.Frame;
        if (!autoPick || !privacy.AutoSearch || search is not { Results.Length: > 0 } session || track.Id is null ||
            track.DurationSeconds is null) return;
        autoPick = false;
        if (AutoMatch.Pick(session.Results, track.Title, track.Artist, track.DurationSeconds) is not { } best) return;
        autoLoading = session;
        try
        {
            RenderLyrics();
            // Las candidatas de Voca Cloud son referencias: el texto se descarga de LRCLIB.
            var synced = best.SyncedLyrics ?? (await client.GetAsync(best.Id, CancellationToken.None))?.SyncedLyrics;
            // Si cambió el tema o la persona abrió Buscar letra mientras tanto, decide ella.
            if (clock.Frame.Id != track.Id || !ReferenceEquals(search, session) || picker is not null ||
                string.IsNullOrWhiteSpace(synced)) return;
            lyrics = library.SelectResult(track.Id, best.Id, synced, best.Cloud);
            loadError = null;
            ReleaseSearch();
            Refresh();
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException
            or IOException or UnauthorizedAccessException or InvalidDataException) { }
        finally
        {
            if (ReferenceEquals(autoLoading, session)) autoLoading = null;
            RenderLyrics();
        }
    }

    private void ReleaseSearch()
    {
        picker?.Close();
        // Cambió el tema o la letra en uso: una valoración abierta era para la anterior.
        ratingPanel?.Close();
        autoPick = false;
        if (search is null) return;
        search.Changed -= SearchChanged;
        search.Dispose();
        search = null;
    }

    private void FindClick(object sender, RoutedEventArgs e) => FindLyrics();

    private void FindLyrics()
    {
        var track = clock.Frame;
        if (track.Id is null || !privacy.Lrclib) return;
        if (picker is not null) { picker.Activate(); return; }
        // Al abrir el selector la persona toma la decisión: ya no se elige sola.
        autoPick = false;
        var session = GetSearch();
        picker = new SearchWindow(track, session, lyrics.LrclibId) { Owner = this };
        picker.Closed += (_, _) => picker = null;
        picker.Chosen += async result =>
        {
            if (clock.Frame.Id != track.Id) return;
            try
            {
                // Las candidatas de Voca Cloud son referencias: el texto se descarga de LRCLIB al elegirlas.
                var synced = result.SyncedLyrics ?? (await client.GetAsync(result.Id, CancellationToken.None))?.SyncedLyrics;
                if (clock.Frame.Id != track.Id) return;
                if (string.IsNullOrWhiteSpace(synced))
                {
                    MessageBox.Show(this, "LRCLIB ya no ofrece esa letra sincronizada. Elegí otra versión.", "Guardar letra");
                    return;
                }
                lyrics = library.SelectResult(track.Id, result.Id, synced, result.Cloud);
                loadError = null;
                ReleaseSearch();
                Refresh();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            { MessageBox.Show(this, ex.Message, "Guardar letra"); }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException)
            {
                if (clock.Frame.Id == track.Id)
                    MessageBox.Show(this, ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests }
                        ? ex.Message : "No se pudo descargar la letra de LRCLIB. Revisá la conexión y reintentá.", "Guardar letra");
            }
        };
        picker.Show();
        if (!session.Started && !string.IsNullOrWhiteSpace(track.Title) && track.Title != track.Id)
            _ = session.RunAsync(track.Title, track.Artist, track.DurationSeconds, track: track);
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

    private void ImportClick(object sender, RoutedEventArgs e) => ImportLyrics();

    private void ImportLyrics()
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

    private void LyricsOnlyClick(object sender, RoutedEventArgs e) => ToggleLyricsOnly();

    private void ToggleLyricsOnly()
    {
        SetLyricsOnly(!lyricsOnly);
        SaveBounds();
    }

    private void WindowKeyDown(object sender, KeyEventArgs e)
    {
        // Con el menú abierto, Esc lo cierra (lo resuelve VocaMenu) y no cambia de modo.
        if (e.Key != Key.Escape || !lyricsOnly || MainMenu.IsOpen) return;
        SetLyricsOnly(false);
        LyricsOnlyButton.Focus();
        SaveBounds();
        e.Handled = true;
    }

    private void SetLyricsOnly(bool enabled)
    {
        lyricsOnly = enabled;
        lyricsOnlyItem.IsChecked = enabled;
        if (enabled) MainMenu.IsOpen = false;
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
        // El menú es otra ventana: pasar el puntero a él no debe esconder el botón que lo sostiene.
        if (lyricsOnly && !MainMenu.IsOpen) SetChromeVisible(false);
    }

    private void MenuClosed(object? sender, EventArgs e)
    {
        if (lyricsOnly && !new Rect(RenderSize).Contains(Mouse.GetPosition(this))) SetChromeVisible(false);
    }

    private void ShowAbout() => MessageBox.Show(this,
        $"Voca {AppVersion}\n\nLetras sincronizadas para YouTube Music en una ventana siempre visible.",
        "Acerca de Voca", MessageBoxButton.OK, MessageBoxImage.Information);

    private void SetChromeVisible(bool visible)
    {
        // Hidden conserva el lugar de los versos y saca los controles del recorrido de teclado y mouse.
        Panel.Visibility = HeaderBacking.Visibility = FooterBacking.Visibility =
            Header.Visibility = Track.Visibility = Footer.Visibility = Grip.Visibility =
            visible ? Visibility.Visible : Visibility.Hidden;
        UpdateLyricsShadow();
        RenderLyrics();
    }

    // Sin panel detrás (solo letra o un fondo muy transparente) la sombra separa los versos del escritorio.
    private void UpdateLyricsShadow() =>
        LyricsPanel.Effect = Panel.Visibility != Visibility.Visible || AppearanceResources.NeedsShadow(appearance.Current)
            ? LyricsShadow : null;

    private static DropShadowEffect CreateShadow()
    {
        var shadow = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 0, BlurRadius = 8, Opacity = 0.95 };
        shadow.Freeze();
        return shadow;
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
