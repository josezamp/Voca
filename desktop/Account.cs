using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Duende.IdentityModel.OidcClient;
using Duende.IdentityModel.OidcClient.Browser;

namespace Voca;

// Estado de la cuenta en el escritorio. Voca funciona igual en todos: la cuenta es opcional.
internal enum AccountState
{
    Guest,
    // Esperando que la persona termine el acceso en su navegador.
    Authenticating,
    Authenticated,
    // Hay una sesión guardada pero el servidor no respondió: no se la da por válida ni por vencida.
    Offline,
    // El servidor rechazó la sesión guardada. Voca sigue como invitado.
    SessionExpired,
    // Hay una sesión guardada, pero Voca Cloud está desactivado en Privacidad: no se restaura, no se renueva y
    // no se consulta el perfil. Las credenciales siguen en el equipo hasta que la persona cierre la sesión.
    Paused
}

internal enum AuthOutcome { Ok, Rejected, Unavailable, Canceled, TimedOut }

internal sealed record AccountProfile(string Id, string Username, string? DisplayName, string? Email, bool EmailConfirmed,
    DateTime? CreatedAtUtc);

internal sealed record AccountTokens(string AccessToken, DateTimeOffset AccessTokenExpiration, string RefreshToken);

// Lo único que se guarda en disco, cifrado: el refresh token y el nombre para mostrar sin conexión.
internal sealed record StoredAccount(string RefreshToken, string? Username, string? DisplayName);

internal interface IAccountStore
{
    StoredAccount? Read();
    void Write(StoredAccount account);
    void Clear();
}

internal interface IAccountBackend
{
    Task<(AuthOutcome Outcome, AccountTokens? Tokens)> SignInAsync(CancellationToken token);
    Task<(AuthOutcome Outcome, AccountTokens? Tokens)> RefreshAsync(string refreshToken, CancellationToken token);
    Task RevokeAsync(string refreshToken, CancellationToken token);
    Task<(AuthOutcome Outcome, AccountProfile? Profile)> GetProfileAsync(string accessToken, CancellationToken token);
    Task<(AuthOutcome Outcome, AccountProfile? Profile, string? Error)> UpdateDisplayNameAsync(string accessToken, string? displayName,
        CancellationToken token);
    Task<AuthOutcome> RevokeAllAsync(string accessToken, CancellationToken token);
    // Pantallas web de la cuenta (cambiar contraseña, eliminar): las contraseñas solo se escriben en el navegador.
    Uri PageUri(string path);
}

// Administra la sesión: la inicia, la restaura al abrir Voca, renueva los tokens, consulta el perfil y la cierra.
// Nada de esto bloquea ni interrumpe las letras: cualquier falla deja a Voca funcionando como invitado.
// El access token vive solo en memoria y se entrega únicamente a IAccountBackend, que habla con Voca.Api.
// `allowed` dice si Voca puede hablar sola con Voca.Api (PrivacyService.Session). Sin permiso no hay restauración,
// renovación, reintentos ni lectura del perfil: la sesión guardada queda en pausa, sin borrarse.
internal sealed class AccountSession(IAccountBackend backend, IAccountStore store, Action<Action>? post = null,
    Func<bool>? allowed = null) : IDisposable
{
    private static readonly TimeSpan[] RetryDelays =
        [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];
    // Una sola operación de tokens a la vez: dos renovaciones simultáneas con el mismo refresh token
    // parecerían una reutilización y el servidor cerraría la sesión.
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
    private AccountTokens? tokens;
    private CancellationTokenSource? signIn, retry;
    private bool restored;

    public AccountState State { get; private set; } = AccountState.Guest;
    public AccountProfile? Profile { get; private set; }
    // Último aviso para mostrar junto a la cuenta. Nunca se muestra como diálogo.
    public string? Notice { get; private set; }
    public event Action? Changed;

    internal Func<TimeSpan, CancellationToken, Task> Delay { get; init; } = Task.Delay;
    internal Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;

    public Uri PageUri(string path) => backend.PageUri(path);

    // Al abrir Voca. Corre en segundo plano: la ventana y las letras no esperan este resultado.
    public async Task RestoreAsync()
    {
        if (State == AccountState.Authenticating || lifetime.IsCancellationRequested) return;
        restored = true;
        await gate.WaitAsync();
        try { await RenewAsync(lifetime.Token); }
        catch (OperationCanceledException) { }
        finally { gate.Release(); }
    }

    // Cambió lo que la persona permite en Privacidad (o Voca acaba de abrir). Sin permiso, todo lo automático se
    // detiene en el acto; al recuperarlo, la sesión guardada se restaura una vez.
    public void PolicyChanged()
    {
        if (lifetime.IsCancellationRequested) return;
        if (Held())
        {
            Pause();
            return;
        }
        if (restored && State != AccountState.Paused) return;
        restored = true;
        _ = Task.Run(RestoreAsync);
    }

    private bool Held() => allowed is not null && !allowed();

    private void Pause()
    {
        StopRetry();
        CancelSignIn();
        Suspend();
        // Una operación en curso pudo terminar después de este corte: se repite con el candado tomado.
        _ = Task.Run(async () =>
        {
            try
            {
                await gate.WaitAsync(lifetime.Token);
                try { if (Held()) Suspend(); }
                finally { gate.Release(); }
            }
            catch (OperationCanceledException) { }
        });
    }

    // Suelta el access token de la memoria. El refresh token queda guardado y cifrado: pausar no cierra la sesión.
    private void Suspend()
    {
        tokens = null;
        if (store.Read() is { } stored) Set(AccountState.Paused, Known(stored), null);
        else if (State != AccountState.SessionExpired) Set(AccountState.Guest, null, null);
    }

    private AccountProfile? Known(StoredAccount stored) =>
        Profile ?? (stored.Username is null ? null : new AccountProfile("", stored.Username, stored.DisplayName, null, true, null));

    public async Task<bool> SignInAsync()
    {
        if (State is AccountState.Authenticating or AccountState.Authenticated || lifetime.IsCancellationRequested || Held()) return false;
        StopRetry();
        using var cancel = signIn = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        Set(AccountState.Authenticating, null, null);
        AuthOutcome outcome;
        AccountTokens? issued;
        await gate.WaitAsync();
        try
        {
            (outcome, issued) = await backend.SignInAsync(cancel.Token);
            if (outcome == AuthOutcome.Ok && issued is not null)
            {
                tokens = issued;
                store.Write(new StoredAccount(issued.RefreshToken, null, null));
                await LoadProfileAsync(issued.AccessToken, null, lifetime.Token);
                if (Held()) Suspend();
                return State == AccountState.Authenticated;
            }
        }
        catch (OperationCanceledException) { outcome = AuthOutcome.Canceled; }
        finally
        {
            signIn = null;
            gate.Release();
        }
        Set(AccountState.Guest, null, outcome switch
        {
            AuthOutcome.Canceled => null,
            AuthOutcome.TimedOut => "El inicio de sesión no se completó a tiempo.",
            AuthOutcome.Unavailable => "No se pudo conectar con Voca. Probá de nuevo más tarde.",
            _ => "No se pudo iniciar sesión."
        });
        return false;
    }

    public void CancelSignIn() => signIn?.Cancel();

    // Borra las credenciales locales enseguida; avisar al servidor es un intento aparte que puede fallar.
    // Es siempre un pedido expreso de la persona. Con Voca Cloud desactivado, quien lo ofrece avisa antes que
    // invalidar la sesión en el servidor envía una solicitud a Voca.Api.
    public async Task SignOutAsync()
    {
        CancelSignIn();
        StopRetry();
        StoredAccount? stored;
        await gate.WaitAsync();
        try
        {
            stored = store.Read();
            Forget(AccountState.Guest, null);
        }
        finally { gate.Release(); }
        if (stored is null) return;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            limit.CancelAfter(TimeSpan.FromSeconds(8));
            await backend.RevokeAsync(stored.RefreshToken, limit.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException) { }
    }

    public async Task<bool> SignOutEverywhereAsync()
    {
        if (await GetAccessTokenAsync(lifetime.Token) is not { } access) return false;
        if (await backend.RevokeAllAsync(access, lifetime.Token) is not (AuthOutcome.Ok or AuthOutcome.Rejected))
        {
            Set(State, Profile, "No se pudo conectar con Voca. Probá de nuevo más tarde.");
            return false;
        }
        await gate.WaitAsync();
        try { Forget(AccountState.Guest, null); }
        finally { gate.Release(); }
        return true;
    }

    // Devuelve el mensaje de error, o null si se guardó.
    public async Task<string?> UpdateDisplayNameAsync(string? displayName)
    {
        const string offline = "No se pudo conectar con Voca. Probá de nuevo más tarde.";
        if (await GetAccessTokenAsync(lifetime.Token) is not { } access) return State == AccountState.Authenticated ? offline : "La sesión venció.";
        var (outcome, profile, error) = await backend.UpdateDisplayNameAsync(access, displayName, lifetime.Token);
        if (outcome != AuthOutcome.Ok || profile is null) return error ?? offline;
        Remember(profile);
        Set(AccountState.Authenticated, profile, null);
        return null;
    }

    // Vuelve a leer el perfil, por ejemplo después de usar una pantalla web de la cuenta.
    public async Task RefreshProfileAsync()
    {
        if (State is AccountState.Guest or AccountState.Authenticating or AccountState.SessionExpired or AccountState.Paused || Held()) return;
        if (State == AccountState.Offline) { await RestoreAsync(); return; }
        if (await GetAccessTokenAsync(lifetime.Token) is not { } access) return;
        await gate.WaitAsync();
        try { if (tokens is not null) await LoadProfileAsync(access, Profile, lifetime.Token); }
        catch (OperationCanceledException) { }
        finally { gate.Release(); }
    }

    // Token vigente para llamar a Voca.Api, renovado si hace falta. null: no hay sesión utilizable ahora.
    internal async Task<string?> GetAccessTokenAsync(CancellationToken token)
    {
        if (Held()) return null;
        if (Fresh() is { } current) return current;
        if (State is AccountState.Guest or AccountState.Authenticating or AccountState.SessionExpired or AccountState.Paused) return null;
        try
        {
            await gate.WaitAsync(token);
            try
            {
                // Otra llamada pudo renovar mientras esta esperaba.
                return Fresh() ?? (await RenewAsync(token) ? tokens?.AccessToken : null);
            }
            finally { gate.Release(); }
        }
        catch (OperationCanceledException) { return null; }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        StopRetry();
    }

    private string? Fresh() => tokens is { } t && t.AccessTokenExpiration - Now() > TimeSpan.FromSeconds(60) ? t.AccessToken : null;

    // Con el candado tomado. Canjea el refresh token guardado y decide el estado según la respuesta.
    private async Task<bool> RenewAsync(CancellationToken token)
    {
        if (Held())
        {
            Suspend();
            return false;
        }
        if (store.Read() is not { } stored)
        {
            if (State is AccountState.Authenticated or AccountState.Offline) Forget(AccountState.SessionExpired, null);
            return false;
        }
        var known = Known(stored);
        var (outcome, renewed) = await backend.RefreshAsync(stored.RefreshToken, token);
        // Se desactivó mientras esperaba la respuesta. Si el servidor ya rotó el token, el nuevo se guarda igual:
        // perderlo cerraría la sesión, y pausar no es cerrar.
        if (Held() && outcome != AuthOutcome.Rejected)
        {
            if (outcome == AuthOutcome.Ok && renewed is not null) store.Write(stored with { RefreshToken = renewed.RefreshToken });
            Suspend();
            return false;
        }
        switch (outcome)
        {
            case AuthOutcome.Ok when renewed is not null:
                tokens = renewed;
                // El token anterior ya no sirve: el nuevo se guarda antes de cualquier otra cosa.
                store.Write(stored with { RefreshToken = renewed.RefreshToken });
                await LoadProfileAsync(renewed.AccessToken, known, token);
                if (Held()) Suspend();
                return State == AccountState.Authenticated;
            case AuthOutcome.Rejected:
                Forget(AccountState.SessionExpired, "Tu sesión venció. Podés iniciarla de nuevo cuando quieras.");
                return false;
            default:
                // Sin respuesta del servidor no se sabe si la sesión sigue siendo válida: se conserva y se reintenta.
                tokens = null;
                Set(AccountState.Offline, known, null);
                ScheduleRetry();
                return false;
        }
    }

    private async Task LoadProfileAsync(string accessToken, AccountProfile? known, CancellationToken token)
    {
        var (outcome, profile) = await backend.GetProfileAsync(accessToken, token);
        if (outcome == AuthOutcome.Rejected)
        {
            Forget(AccountState.SessionExpired, "Tu sesión venció. Podés iniciarla de nuevo cuando quieras.");
            return;
        }
        if (profile is not null) Remember(profile);
        Set(AccountState.Authenticated, profile ?? known, null);
    }

    private void Remember(AccountProfile profile)
    {
        if (store.Read() is { } stored && (stored.Username != profile.Username || stored.DisplayName != profile.DisplayName))
            store.Write(stored with { Username = profile.Username, DisplayName = profile.DisplayName });
    }

    private void Forget(AccountState state, string? notice)
    {
        tokens = null;
        store.Clear();
        Set(state, null, notice);
    }

    private void Set(AccountState state, AccountProfile? profile, string? notice)
    {
        if (State == state && Equals(Profile, profile) && Notice == notice) return;
        (State, Profile, Notice) = (state, profile, notice);
        if (Changed is not { } changed) return;
        if (post is null) changed();
        else post(changed);
    }

    // Sin conexión se reintenta con pausas crecientes, sin avisos: al volver la red la sesión se recupera sola.
    private void ScheduleRetry()
    {
        if (retry is not null || lifetime.IsCancellationRequested) return;
        var cancel = retry = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        _ = Task.Run(async () =>
        {
            try
            {
                for (int attempt = 0; State == AccountState.Offline && !Held(); attempt++)
                {
                    await Delay(RetryDelays[Math.Min(attempt, RetryDelays.Length - 1)], cancel.Token);
                    if (State != AccountState.Offline || Held()) break;
                    await gate.WaitAsync(cancel.Token);
                    try { if (State == AccountState.Offline) await RenewAsync(cancel.Token); }
                    finally { gate.Release(); }
                }
            }
            catch (OperationCanceledException) { }
            finally { if (ReferenceEquals(retry, cancel)) retry = null; }
        });
    }

    private void StopRetry()
    {
        var pending = retry;
        retry = null;
        pending?.Cancel();
    }
}

// Habla con Voca.Api: OpenID Connect (código de autorización con PKCE, renovación y revocación) y el perfil.
// El protocolo, PKCE y la validación del id_token (firma, emisor, audiencia, nonce, vencimiento) los resuelve
// Duende.IdentityModel.OidcClient. `http` apunta solo a Voca.Api: los tokens nunca van a otro servidor.
// `backchannel` es el canal que usa esa biblioteca para el documento de descubrimiento, el canje del código y la
// renovación. La aplicación le pasa un PrivacyGate: sin él esas solicitudes no pasarían por ningún control.
internal sealed class VocaAccountBackend(Uri authority, HttpClient http, Action<string> openBrowser,
    HttpMessageHandler? backchannel = null, TimeSpan? signInTimeout = null) : IAccountBackend
{
    public const string ClientId = "voca-desktop";
    // Marca una solicitud que la persona pidió expresamente. La compuerta de privacidad la lee (PrivacyGate.Requested).
    public static readonly HttpRequestOptionsKey<bool> Requested = new("voca.requested");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private OidcClient? renewer;

    public Uri PageUri(string path) => new(authority, path);

    public async Task<(AuthOutcome, AccountTokens?)> SignInAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(signInTimeout ?? TimeSpan.FromMinutes(5));
        try
        {
            // El listener existe solo mientras dura este inicio de sesión.
            using var browser = new LoopbackBrowser(openBrowser, PageUri("account/signed-in"));
            // El nonce ata el id_token a este pedido. La biblioteca valida su firma, emisor, audiencia y vencimiento;
            // aquí se compara el nonce que devuelve con el que se envió.
            string nonce = Duende.IdentityModel.CryptoRandom.CreateUniqueId();
            var result = await Client(browser.RedirectUri, browser).LoginAsync(
                new LoginRequest { FrontChannelExtraParameters = new Duende.IdentityModel.Client.Parameters { { "nonce", nonce } } }, timeout.Token);
            if (!result.IsError)
                return string.IsNullOrEmpty(result.RefreshToken) || string.IsNullOrEmpty(result.AccessToken) ||
                    result.User?.FindFirst("nonce")?.Value != nonce ? (AuthOutcome.Rejected, null)
                    : (AuthOutcome.Ok, new AccountTokens(result.AccessToken, result.AccessTokenExpiration, result.RefreshToken));
            return (result.Error switch
            {
                nameof(BrowserResultType.UserCancel) => AuthOutcome.Canceled,
                nameof(BrowserResultType.Timeout) => AuthOutcome.TimedOut,
                nameof(BrowserResultType.HttpError) or nameof(BrowserResultType.UnknownError) => AuthOutcome.Unavailable,
                _ => AuthOutcome.Rejected
            }, null);
        }
        catch (OperationCanceledException) { return (token.IsCancellationRequested ? AuthOutcome.Canceled : AuthOutcome.TimedOut, null); }
        // Sin documento de descubrimiento, sin red o sin poder abrir el listener: no hay con quién autenticarse.
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or HttpListenerException or SocketException)
        {
            return (AuthOutcome.Unavailable, null);
        }
    }

    public async Task<(AuthOutcome, AccountTokens?)> RefreshAsync(string refreshToken, CancellationToken token)
    {
        try
        {
            renewer ??= Client("http://127.0.0.1/callback", null);
            var result = await renewer.RefreshTokenAsync(refreshToken, cancellationToken: token);
            if (!result.IsError && !string.IsNullOrEmpty(result.AccessToken))
                return (AuthOutcome.Ok, new AccountTokens(result.AccessToken, result.AccessTokenExpiration,
                    string.IsNullOrEmpty(result.RefreshToken) ? refreshToken : result.RefreshToken));
            // Solo una respuesta del protocolo que rechaza el token termina la sesión. Un error del servidor,
            // un 429 o una falla de red se tratan como «sin conexión».
            return (result.Error is "invalid_grant" or "invalid_client" or "unauthorized_client" ? AuthOutcome.Rejected : AuthOutcome.Unavailable, null);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException or OperationCanceledException or JsonException)
        {
            renewer = null;
            return (AuthOutcome.Unavailable, null);
        }
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "connect/revoke")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = ClientId, ["token"] = refreshToken, ["token_type_hint"] = "refresh_token"
            })
        };
        // Revocar solo ocurre al cerrar sesión, que es un pedido expreso: pasa aunque Voca Cloud esté desactivado.
        request.Options.Set(Requested, true);
        using var response = await http.SendAsync(request, token);
    }

    public async Task<(AuthOutcome, AccountProfile?)> GetProfileAsync(string accessToken, CancellationToken token)
    {
        var (outcome, profile, _) = await SendAsync(HttpMethod.Get, "api/v1/accounts/me", accessToken, null, token);
        return (outcome, profile);
    }

    public Task<(AuthOutcome, AccountProfile?, string?)> UpdateDisplayNameAsync(string accessToken, string? displayName, CancellationToken token) =>
        SendAsync(HttpMethod.Patch, "api/v1/accounts/me", accessToken, JsonContent.Create(new { displayName }, options: Json), token);

    public async Task<AuthOutcome> RevokeAllAsync(string accessToken, CancellationToken token) =>
        (await SendAsync(HttpMethod.Post, "api/v1/accounts/me/revoke-sessions", accessToken, null, token)).Outcome;

    private async Task<(AuthOutcome Outcome, AccountProfile? Profile, string? Error)> SendAsync(HttpMethod method, string path,
        string accessToken, HttpContent? content, CancellationToken token)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await http.SendAsync(request, token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return (AuthOutcome.Rejected, null, null);
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                var problem = await response.Content.ReadFromJsonAsync<Problem>(Json, token);
                return (AuthOutcome.Unavailable, null, problem?.Errors?.Values.SelectMany(m => m).FirstOrDefault() ?? problem?.Title);
            }
            if (!response.IsSuccessStatusCode) return (AuthOutcome.Unavailable, null, null);
            if (response.StatusCode == HttpStatusCode.NoContent) return (AuthOutcome.Ok, null, null);
            var me = await response.Content.ReadFromJsonAsync<Me>(Json, token);
            return me is { Id.Length: > 0, Username.Length: > 0 }
                ? (AuthOutcome.Ok, new AccountProfile(me.Id, me.Username, me.DisplayName, me.Email, me.EmailConfirmed, me.CreatedAtUtc), null)
                : (AuthOutcome.Unavailable, null, null);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or OperationCanceledException or NotSupportedException)
        {
            return (AuthOutcome.Unavailable, null, null);
        }
    }

    // Cliente público: sin secreto. El redirect_uri es la dirección loopback de este inicio de sesión.
    private OidcClient Client(string redirectUri, IBrowser? browser) => new(new OidcClientOptions
    {
        Authority = authority.ToString(), ClientId = ClientId, Scope = "openid profile offline_access", RedirectUri = redirectUri,
        Browser = browser, LoadProfile = false, FilterClaims = false, BackchannelHandler = backchannel, RefreshTokenInnerHttpHandler = backchannel,
        BackchannelTimeout = TimeSpan.FromSeconds(15)
    });

    private sealed record Me(string? Id, string? Username, string? DisplayName, string? Email, bool EmailConfirmed, DateTime? CreatedAtUtc);
    private sealed record Problem(string? Title, Dictionary<string, string[]>? Errors);
}

// Abre el navegador predeterminado de la persona y espera el retorno en http://127.0.0.1:<puerto>/callback.
// El puerto lo elige el sistema en cada inicio de sesión y solo se escucha en la interfaz loopback. No hay
// WebView: Voca nunca ve la contraseña. La respuesta lleva al navegador a una página de Voca.Api, así el
// código de un solo uso no queda en la barra de direcciones.
internal sealed class LoopbackBrowser : IBrowser, IDisposable
{
    private readonly HttpListener listener;
    private readonly Action<string> open;
    private readonly Uri done;

    // `pickPort` existe para las pruebas; normalmente el sistema elige un puerto libre.
    public LoopbackBrowser(Action<string> open, Uri done, Func<int>? pickPort = null)
    {
        (this.open, this.done) = (open, done);
        pickPort ??= FreePort;
        for (int attempt = 0; ; attempt++)
        {
            int port = pickPort();
            // Un HttpListener que no pudo iniciar queda cerrado: cada intento usa uno nuevo.
            var candidate = new HttpListener();
            candidate.Prefixes.Add($"http://127.0.0.1:{port}/");
            try
            {
                candidate.Start();
                listener = candidate;
                RedirectUri = $"http://127.0.0.1:{port}/callback";
                return;
            }
            // Otro proceso tomó el puerto entre la consulta y el inicio: se prueba con otro.
            catch (HttpListenerException) when (attempt < 3) { candidate.Close(); }
        }
    }

    public string RedirectUri { get; }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    public async Task<BrowserResult> InvokeAsync(BrowserOptions options, CancellationToken cancellationToken = default)
    {
        using var stop = cancellationToken.Register(listener.Abort);
        try { open(options.StartUrl); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return new BrowserResult { ResultType = BrowserResultType.UnknownError, Error = "No se pudo abrir el navegador." };
        }
        while (true)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return new BrowserResult { ResultType = BrowserResultType.UnknownError, Error = "Se interrumpió la espera del navegador." };
            }
            var url = context.Request.Url;
            bool callback = url is not null && context.Request.HttpMethod == "GET" && url.AbsolutePath == "/callback" && url.Query.Length > 1;
            try
            {
                // Otras solicitudes (por ejemplo el ícono de la pestaña) no terminan la espera.
                if (callback) context.Response.Redirect(done.ToString());
                else context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                context.Response.Headers["Cache-Control"] = "no-store";
                context.Response.Close();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { }
            if (callback) return new BrowserResult { ResultType = BrowserResultType.Success, Response = url!.ToString() };
        }
    }

    public void Dispose()
    {
        try { listener.Close(); }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException) { }
    }
}
