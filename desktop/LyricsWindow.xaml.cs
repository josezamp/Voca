using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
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

    public LyricsWindow(LocalLyrics library, LrclibClient client)
    {
        InitializeComponent();
        this.library = library;
        this.client = client;
        var work = SystemParameters.WorkArea;
        Width = Math.Min(Width, work.Width);
        Left = work.Left + (work.Width - Width) / 2;
        Top = Math.Max(work.Top, work.Bottom - Height - 24);
        timer.Tick += (_, _) => RenderLyrics();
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
        if (clock.Frame.Id is null) current = "Reproducí un tema en YouTube Music";
        else if (lyrics.Count == 0)
        {
            current = loadError ?? (search?.Results.Length > 0 ? "Elegí una versión en Buscar letra" : "Buscá una letra o vinculá un .lrc");
            next = search?.Message ?? "";
        }
        if (Current.Text != current) Current.Text = current;
        if (NextLine.Text != next) NextLine.Text = next;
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

    private void CloseClick(object sender, RoutedEventArgs e) => Close();
}
