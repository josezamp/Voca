using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Voca.Shared;

namespace Voca;

internal enum RatingMode { Rate, Report }

// Valorar la letra en uso o reportar un problema. Se abre solo a pedido, desde el menú: Voca nunca interrumpe
// una canción para pedir una valoración. No es modal, los avisos son texto dentro de la ventana y nada de lo
// que pase acá toca la reproducción. Una valoración se muestra como guardada recién cuando el servidor la confirma.
internal partial class RatingWindow : Window
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-AR");
    private static readonly Brush StarOn = Frozen("#F2C76B"), StarOff = Frozen("#5A546C");
    private readonly RatingMode mode;
    private readonly PlaybackFrame track;
    private readonly LocalLyrics library;
    private readonly VocaRatingsClient ratings;
    private readonly VocaCloudClient? cloud;
    private readonly LrclibClient lrclib;
    private readonly Action<Lyrics>? replaced;
    private readonly PrivacyService? privacy;
    private readonly CancellationTokenSource life = new();
    private readonly Button[] stars = new Button[5];
    private LyricsOrigin origin;
    // outdated: se sabe qué letra es, pero el contenido guardado no es el de la versión asociada hoy.
    private bool outdated, busy, loading, closed, sent;
    private RatingReply<RatingSummary>? summary;
    private int? mine;
    private string? notice, accountId;
    // Cada cambio de cuenta o de identidad descarta las respuestas que todavía estén en camino.
    private int epoch;

    public RatingWindow(RatingMode mode, PlaybackFrame track, LocalLyrics library, VocaRatingsClient ratings,
        VocaCloudClient? cloud, LrclibClient lrclib, Action<Lyrics>? replaced = null, PrivacyService? privacy = null)
    {
        InitializeComponent();
        this.privacy = privacy;
        (this.mode, this.track, this.library, this.ratings, this.cloud, this.lrclib, this.replaced) =
            (mode, track, library, ratings, cloud, lrclib, replaced);
        bool rate = mode == RatingMode.Rate;
        Title = (rate ? "Valorar letra" : "Reportar un problema") + " · Voca";
        TitleText.Text = rate ? "Valorar letra" : "Reportar un problema";
        HeaderIcon.Data = Geometry.Parse(rate ? LyricsWindow.StarIcon : LyricsWindow.FlagIcon);
        TrackText.Text = string.Join(" · ", new[] { track.Title, track.Artist }.Where(s => s.Length > 0));
        RatePanel.Visibility = rate ? Visibility.Visible : Visibility.Collapsed;
        ReportPanel.Visibility = rate ? Visibility.Collapsed : Visibility.Visible;
        for (int i = 0; i < stars.Length; i++)
        {
            int value = i + 1;
            string name = VocaRatingsClient.StarNames[i];
            var star = stars[i] = new Button { Content = "★", Style = (Style)Resources["Star"], ToolTip = name };
            System.Windows.Automation.AutomationProperties.SetName(star, $"{value} {(value == 1 ? "estrella" : "estrellas")}: {name}");
            star.Click += (_, _) => _ = RateAsync(value);
            star.MouseEnter += (_, _) => { if (star.IsEnabled) Paint(value); };
            star.MouseLeave += (_, _) => Paint(mine);
            Stars.Children.Add(star);
        }
        foreach (var (key, label) in ReportCategories.All)
            Categories.Children.Add(new RadioButton { Content = label, Tag = key, GroupName = "Categoria" });
        ((RadioButton)Categories.Children[0]).IsChecked = true;
        accountId = ratings.Account?.Profile?.Id;
        if (ratings.Account is { } account) account.Changed += AccountChanged;
        Closed += (_, _) =>
        {
            closed = true;
            life.Cancel();
            if (ratings.Account is { } session) session.Changed -= AccountChanged;
        };
        origin = Describe();
        Render();
        if (origin.Kind == LyricsOriginKind.Identified) _ = LoadAsync();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        double left = area.Right - Width - 16, top = area.Top + 16;
        if (Owner is { } main)
        {
            // Arriba de la ventana de letras si hay lugar; si no, debajo. Igual que Mi cuenta.
            left = main.Left;
            top = main.Top + 2 - ActualHeight >= area.Top ? main.Top + 2 - ActualHeight : main.Top + main.Height - 2;
        }
        Left = Math.Clamp(left, area.Left, Math.Max(area.Left, area.Right - Width));
        Top = Math.Clamp(top, area.Top, Math.Max(area.Top, area.Bottom - ActualHeight));
    }

    private LyricsOrigin Describe() => track.Id is null ? new(LyricsOriginKind.None) : library.DescribeOrigin(track.Id);

    private bool Identified => origin.Kind == LyricsOriginKind.Identified && !outdated;
    private bool CanAct => Identified && ratings.SignedIn && !busy && !loading;

    // La cuenta cambió (inicio o cierre de sesión, otra cuenta, sesión vencida): la valoración personal que se
    // mostraba ya no corresponde y cualquier respuesta en camino se descarta.
    private void AccountChanged()
    {
        if (closed) return;
        string? current = ratings.Account?.Profile?.Id;
        bool other = current != accountId || !ratings.SignedIn;
        accountId = current;
        if (other)
        {
            epoch++;
            loading = false;
            mine = null;
            sent = false;
            notice = null;
            if (Identified && ratings.SignedIn) _ = LoadAsync();
        }
        Render();
    }

    // Promedio público y, con sesión, la valoración propia. Solo corre al abrir la ventana o al cambiar la cuenta.
    private async Task LoadAsync()
    {
        if (origin.Cloud is not { } identity) return;
        int started = ++epoch;
        loading = true;
        Render();
        try
        {
            var publicRating = await ratings.GetSummaryAsync(identity, life.Token);
            if (closed || started != epoch) return;
            summary = publicRating;
            if (publicRating.Outcome == RatingOutcome.NotFound || publicRating.Value is { IsCurrentVersion: false })
            {
                // El catálogo ya asocia otra versión: esta copia quedó vieja. La letra se sigue mostrando igual.
                outdated = true;
                return;
            }
            if (!ratings.SignedIn) return;
            var own = await ratings.GetMineAsync(identity, life.Token);
            if (closed || started != epoch) return;
            if (own.Ok) mine = own.Value;
            else if (own.Outcome is RatingOutcome.NotFound or RatingOutcome.Conflict) outdated = true;
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (started == epoch)
            {
                loading = false;
                if (!closed) Render();
            }
        }
    }

    private async Task RateAsync(int value)
    {
        if (!CanAct || origin.Cloud is not { } identity) return;
        await RunAsync(async started =>
        {
            var reply = await ratings.RateAsync(identity, value, life.Token);
            if (closed || started != epoch) return;
            if (reply.Ok)
            {
                mine = reply.Value;
                notice = "Valoración guardada.";
                await RefreshSummaryAsync(identity, started);
            }
            else Fail(reply.Outcome, "La valoración no se guardó.");
        });
    }

    private async void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (!CanAct || mine is null || origin.Cloud is not { } identity) return;
        await RunAsync(async started =>
        {
            var reply = await ratings.DeleteAsync(identity, life.Token);
            if (closed || started != epoch) return;
            if (reply.Ok)
            {
                mine = null;
                notice = "Quitaste tu valoración.";
                await RefreshSummaryAsync(identity, started);
            }
            else Fail(reply.Outcome, "La valoración no se quitó.");
        });
    }

    private async void SendClick(object sender, RoutedEventArgs e)
    {
        if (!CanAct || sent || origin.Cloud is not { } identity) return;
        string category = Categories.Children.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true)?.Tag as string ?? "other";
        string description = DescriptionBox.Text;
        await RunAsync(async started =>
        {
            var reply = await ratings.ReportAsync(identity, category, description, life.Token);
            if (closed || started != epoch) return;
            if (reply.Ok)
            {
                sent = true;
                notice = "Reporte enviado. Gracias por avisar.";
            }
            else Fail(reply.Outcome, "El reporte no se envió.");
        });
    }

    private async Task RefreshSummaryAsync(CloudIdentity identity, int started)
    {
        var updated = await ratings.GetSummaryAsync(identity, life.Token);
        if (!closed && started == epoch && updated.Ok) summary = updated;
    }

    private async Task RunAsync(Func<int, Task> work)
    {
        if (busy) return;
        busy = true;
        notice = null;
        int started = epoch;
        Render();
        try { await work(started); }
        catch (OperationCanceledException) { }
        finally
        {
            busy = false;
            if (!closed) Render();
        }
    }

    private void Fail(RatingOutcome outcome, string notSaved)
    {
        switch (outcome)
        {
            case RatingOutcome.Conflict or RatingOutcome.NotFound:
                // El servidor ya no asocia esta versión o el contenido no coincide: hay que actualizar la letra.
                outdated = true;
                notice = null;
                break;
            // El estado de la cuenta cambia por su lado y la ventana ofrece volver a iniciar sesión.
            case RatingOutcome.SignedOut or RatingOutcome.AccountChanged: notice = notSaved; break;
            case RatingOutcome.Forbidden: notice = "Tu cuenta no puede hacer esto todavía. Revisá que el correo esté verificado."; break;
            case RatingOutcome.RateLimited: notice = "Demasiados intentos seguidos. Esperá un momento y probá de nuevo."; break;
            case RatingOutcome.Invalid: notice = notSaved; break;
            default: notice = "No se pudo conectar con Voca. " + notSaved; break;
        }
    }

    private async void ActionClick(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        if (origin.Kind == LyricsOriginKind.Identified && !outdated)
        {
            // Invitado: el inicio de sesión sigue en el navegador y la ventana se actualiza sola al terminar.
            if (ratings.Account is { State: AccountState.Guest or AccountState.SessionExpired } account) _ = account.SignInAsync();
            return;
        }
        // Identificar y actualizar consultan el catálogo, que a su vez busca en LRCLIB, y descargan de LRCLIB.
        if (privacy is { Catalog: false })
        {
            notice = "Para identificar o actualizar esta letra activá Voca Cloud y LRCLIB en Privacidad.";
            Render();
            return;
        }
        await RunAsync(_ => outdated ? UpdateAsync() : IdentifyAsync());
    }

    // «Identificar versión»: busca esta letra entre las candidatas del catálogo para el tema que suena y compara
    // el hash del contenido guardado con el registrado. Solo se hace a pedido, nunca por cada reproducción.
    private async Task IdentifyAsync()
    {
        if (origin.LrclibId is not { } id || track.Id is null) return;
        var candidate = await FindCandidateAsync(id);
        if (closed) return;
        if (candidate is null)
        {
            notice ??= "Voca Cloud no tiene esta letra asociada a este tema.";
            return;
        }
        if (candidate.ContentHash == origin.ContentHash && library.Identify(track.Id, candidate))
        {
            origin = Describe();
            notice = null;
            _ = LoadAsync();
        }
        else outdated = true;
    }

    // «Actualizar letra»: vuelve a descargarla de LRCLIB y la reemplaza solo si coincide con la versión que
    // registró Voca Cloud. Si el catálogo quedó atrás y hay sesión, se le pide al servidor que lo actualice:
    // es el servidor quien consulta al proveedor; el texto descargado nunca se le envía.
    private async Task UpdateAsync()
    {
        if (origin.LrclibId is not { } id || track.Id is null) return;
        string? synced;
        try { synced = (await lrclib.GetAsync(id, life.Token))?.SyncedLyrics; }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or IOException or TaskCanceledException)
        {
            if (!closed) notice = ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests }
                ? ex.Message : "No se pudo descargar la letra de LRCLIB. Revisá la conexión y reintentá.";
            return;
        }
        if (closed) return;
        if (string.IsNullOrWhiteSpace(synced))
        {
            notice = "LRCLIB ya no ofrece esa letra sincronizada.";
            return;
        }
        string hash = ContentHash.Compute(synced);
        var candidate = await FindCandidateAsync(id);
        if (closed) return;
        Guid? trackId = candidate?.TrackId ?? origin.Cloud?.TrackId;
        if (candidate?.ContentHash != hash && trackId is { } known && ratings.SignedIn)
        {
            var refreshed = await ratings.RefreshAsync(known, life.Token);
            if (closed) return;
            if (refreshed.Ok)
                candidate = refreshed.Value?.FirstOrDefault(c => c.Provider == "lrclib" && c.ExternalId == id.ToString(CultureInfo.InvariantCulture));
            else if (refreshed.Outcome == RatingOutcome.RateLimited)
            {
                notice = "Pediste varias actualizaciones seguidas. Probá de nuevo más tarde.";
                return;
            }
        }
        if (candidate is null || candidate.ContentHash != hash)
        {
            notice = candidate is null && notice is not null ? notice
                : ratings.SignedIn ? "Voca Cloud todavía no registró la versión nueva de esta letra. Probá más tarde."
                : "Iniciá sesión desde el menú para pedirle a Voca Cloud que actualice esta letra.";
            return;
        }
        try
        {
            // El desfase personal se conserva: vive en su propio archivo.
            var updated = library.SelectResult(track.Id, id, synced, candidate);
            replaced?.Invoke(updated);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            notice = "No se pudo guardar la letra actualizada.";
            return;
        }
        origin = Describe();
        outdated = origin.Kind != LyricsOriginKind.Identified;
        summary = null;
        mine = null;
        notice = outdated ? "No se pudo guardar la identidad de la letra." : "Letra actualizada.";
        if (!outdated) _ = LoadAsync();
    }

    private async Task<CloudIdentity?> FindCandidateAsync(long id)
    {
        if (cloud is null) { notice = "Voca Cloud no está disponible."; return null; }
        var found = await cloud.FindAsync(track, life.Token);
        if (found is null) { notice = "No se pudo consultar Voca Cloud. Probá más tarde."; return null; }
        return found.FirstOrDefault(c => c.Id == id && c.Cloud is not null)?.Cloud;
    }

    private void Render()
    {
        if (closed) return;
        var account = ratings.Account;
        string? status = notice, action = null;
        switch (origin.Kind)
        {
            case LyricsOriginKind.None or LyricsOriginKind.LocalFile:
                status = "Esta letra viene de un archivo vinculado a mano. Solo las letras identificadas en Voca Cloud admiten valoraciones y reportes.";
                break;
            case LyricsOriginKind.Unidentified when !outdated:
                status ??= "Voca todavía no sabe a qué versión de Voca Cloud corresponde esta letra.";
                action = "Identificar versión";
                break;
            case var _ when outdated:
                status ??= "La letra guardada no coincide con la versión actual de Voca Cloud. Actualizala para valorarla o reportarla.";
                action = "Actualizar letra";
                break;
            default:
                if (ratings.SignedIn) break;
                (status, action) = account?.State switch
                {
                    AccountState.Authenticating => ("Terminá de iniciar sesión en tu navegador.", null),
                    AccountState.Offline => ("Sin conexión con Voca. Probá de nuevo más tarde.", null),
                    AccountState.Paused => ("Retomando tu sesión guardada.", null),
                    AccountState.SessionExpired => ("La sesión venció. Iniciá sesión de nuevo para continuar.", "Iniciar sesión"),
                    null => ("Las cuentas de Voca no están disponibles.", (string?)null),
                    _ => (mode == RatingMode.Rate ? "Iniciá sesión para valorar esta letra." : "Iniciá sesión para reportar un problema.", "Iniciar sesión")
                };
                break;
        }
        SummaryText.Text = !Identified ? "Valoraciones no disponibles"
            : summary is null ? (loading ? "Consultando valoraciones…" : "Valoraciones no disponibles")
            : summary.Value.Value is not { } known ? "Valoraciones no disponibles"
            : known.Count == 0 ? "Sin valoraciones"
            : $"★ {known.Average?.ToString("0.0", Spanish)} · {known.Count.ToString("N0", Spanish)} " +
              (known.Count == 1 ? "valoración" : "valoraciones") + (known.Recommended ? " · Recomendada" : "");
        bool act = CanAct;
        foreach (var star in stars) star.IsEnabled = act;
        Paint(mine);
        StarLabel.Text = mine is >= 1 and <= 5 ? "Tu valoración: " + VocaRatingsClient.StarNames[mine.Value - 1] : act ? "Elegí de 1 a 5 estrellas" : "";
        RemoveButton.Visibility = mine is null ? Visibility.Collapsed : Visibility.Visible;
        RemoveButton.IsEnabled = act;
        if (mode == RatingMode.Rate) RatePanel.Visibility = Identified ? Visibility.Visible : Visibility.Collapsed;
        else ReportPanel.Visibility = Identified ? Visibility.Visible : Visibility.Collapsed;
        foreach (RadioButton category in Categories.Children) category.IsEnabled = act && !sent;
        DescriptionBox.IsEnabled = SendButton.IsEnabled = act && !sent;
        StatusText.Text = status ?? "";
        StatusText.Visibility = string.IsNullOrEmpty(status) ? Visibility.Collapsed : Visibility.Visible;
        ActionButton.Content = action;
        ActionButton.Visibility = action is null ? Visibility.Collapsed : Visibility.Visible;
        ActionButton.IsEnabled = !busy;
    }

    private void Paint(int? value)
    {
        for (int i = 0; i < stars.Length; i++) stars[i].Foreground = i < (value ?? 0) ? StarOn : StarOff;
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private void CloseClick(object sender, RoutedEventArgs e) => Close();

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}
