using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Voca;

internal enum PrivacyFeature { VocaCloud, AutoSearch, Lrclib }

// De dónde nació privacy.json: una instalación nueva o una que ya tenía datos de Voca antes de existir el archivo.
internal enum PrivacyOrigin { New, Legacy }

// Unset: nadie eligió todavía (instalación nueva). Legacy: tampoco, pero Voca ya funcionaba así en este equipo.
// Explicit: la persona lo eligió en la ventana de privacidad. Solo Explicit cuenta como una decisión.
internal enum PrivacyChoiceState { Unset, Legacy, Explicit }

// Qué respaldo tienen las elecciones guardadas. Solo Current e Incomplete dejan valer lo elegido; en los demás
// casos nada sale del equipo hasta una elección nueva.
//   New: instalación nueva, nadie eligió.
//   Unverified: instalación anterior sin constancia de que la persona haya visto la divulgación vigente
//     (no había privacy.json, o tenía elecciones sin versión de divulgación).
//   Current: elección completa hecha con la divulgación vigente.
//   Expired: elegido con otra versión de la divulgación.
//   Invalid: privacy.json dañado, con valores ilegibles o de un formato desconocido.
//   Incomplete: falta alguna elección; las ya hechas con la divulgación vigente valen.
internal enum PrivacyConsent { New, Unverified, Current, Expired, Invalid, Incomplete }

// Preferencias de privacidad. null: sin elegir. Un valor predeterminado o heredado no es consentimiento,
// por eso no se guarda como si lo fuera. Disclosure: versión de la divulgación que la persona tenía delante
// al elegir (PrivacyService.DisclosureVersion); null mientras no haya ninguna elección. Es independiente de la
// versión de la aplicación, del formato del archivo (PrivacyStore.Version) y de los documentos legales.
internal sealed record PrivacySettings(bool? VocaCloud, bool? AutoSearch, bool? Lrclib, PrivacyOrigin Origin,
    DateTimeOffset? ConfirmedAtUtc = null, int? Disclosure = null)
{
    public bool? this[PrivacyFeature feature] => feature switch
    {
        PrivacyFeature.VocaCloud => VocaCloud, PrivacyFeature.AutoSearch => AutoSearch, _ => Lrclib
    };

    public PrivacySettings With(PrivacyFeature feature, bool? value) => feature switch
    {
        PrivacyFeature.VocaCloud => this with { VocaCloud = value },
        PrivacyFeature.AutoSearch => this with { AutoSearch = value },
        _ => this with { Lrclib = value }
    };

    public bool Complete => VocaCloud is not null && AutoSearch is not null && Lrclib is not null;
    public bool Any => VocaCloud is not null || AutoSearch is not null || Lrclib is not null;
}

// Restricciones del equipo: appsettings.json junto a Voca.exe y variables de entorno. Solo pueden apagar.
// Ninguna preferencia de la persona vuelve a encender lo que acá está apagado, y nada de acá enciende lo que
// la persona apagó. Orden: variable de entorno, appsettings.json, preferencia.
//   { "Lrclib": { "Enabled": false }, "Privacy": { "AutoSearch": false } }
//   VOCA_LRCLIB=off · VOCA_AUTO_SEARCH=off (VOCA_CLOUD=off ya existía)
// RequireConsent: lo que la persona todavía no eligió queda apagado hasta que lo elija. La aplicación real
// siempre lo exige y ninguna configuración lo desactiva: sin una elección no hay consulta.
internal sealed record PrivacyLimits(bool VocaCloud, bool AutoSearch, bool Lrclib, bool RequireConsent)
{
    public static readonly PrivacyLimits None = new(true, true, true, false);

    public bool this[PrivacyFeature feature] => feature switch
    {
        PrivacyFeature.VocaCloud => VocaCloud, PrivacyFeature.AutoSearch => AutoSearch, _ => Lrclib
    };

    // cloud: si Voca Cloud quedó configurado y habilitado (CloudSettings.Enabled).
    public static PrivacyLimits Load(string? file, Func<string, string?> read, bool cloud)
    {
        bool lrclib = true, auto = true;
        try
        {
            if (file is not null && File.Exists(file))
            {
                using var json = JsonDocument.Parse(File.ReadAllBytes(file),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                bool Is(string section, string name, JsonValueKind kind) => json.RootElement.ValueKind == JsonValueKind.Object &&
                    json.RootElement.TryGetProperty(section, out var group) && group.ValueKind == JsonValueKind.Object &&
                    group.TryGetProperty(name, out var value) && value.ValueKind == kind;
                if (Is("Lrclib", "Enabled", JsonValueKind.False)) lrclib = false;
                if (Is("Privacy", "AutoSearch", JsonValueKind.False)) auto = false;
            }
        }
        // Igual que CloudSettings: un archivo dañado no impide abrir Voca. Voca Cloud ya queda apagado en ese caso,
        // y RequireConsent no depende del archivo: una configuración inválida nunca quita el pedido de autorización.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        static bool Off(string? value) => value?.Trim().ToLowerInvariant() is "0" or "off" or "false" or "no";
        if (Off(read("VOCA_LRCLIB"))) lrclib = false;
        if (Off(read("VOCA_AUTO_SEARCH"))) auto = false;
        return new(cloud, auto, lrclib, RequireConsent: true);
    }
}

// Guarda las preferencias en privacy.json, junto a window.txt y appearance.json. Formato versionado y escritura
// atómica. Un archivo ilegible no se interpreta como permiso: lo que no se puede leer queda apagado.
internal sealed class PrivacyStore(string file)
{
    public const int Version = 1;

    // Settings null: el archivo no existe. Recovered: existía pero estaba dañado o incompleto.
    public (PrivacySettings? Settings, bool Recovered) Load()
    {
        try
        {
            if (!File.Exists(file)) return (null, false);
            if (new FileInfo(file).Length > 64 * 1024 || JsonNode.Parse(File.ReadAllText(file)) is not JsonObject root)
                return (Restricted, true);
            bool recovered = false;
            bool? Choice(string name)
            {
                if (root[name] is null) return null;
                if (root[name] is JsonValue value && value.TryGetValue(out bool chosen)) return chosen;
                // Un valor que no es verdadero ni falso no dice qué eligió la persona: se toma la opción restrictiva.
                recovered = true;
                return false;
            }
            string? Text(string name) => root[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
            var origin = Text("origin") switch { "new" => PrivacyOrigin.New, "legacy" => PrivacyOrigin.Legacy, _ => (PrivacyOrigin?)null };
            // Un formato que esta versión no conoce no se interpreta: podría significar otra cosa.
            if (origin is null || root["version"] is not JsonValue number || !number.TryGetValue(out int version) || version != Version)
                recovered = true;
            DateTimeOffset? confirmed = DateTimeOffset.TryParse(Text("confirmedAtUtc"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var when) ? when : null;
            var settings = new PrivacySettings(Choice("vocaCloud"), Choice("autoSearch"), Choice("lrclib"), origin ?? PrivacyOrigin.Legacy, confirmed);
            // Sin el campo (archivos anteriores) o con null no hay constancia de qué divulgación vio la persona.
            // Un valor ilegible no corresponde a ninguna versión conocida. En ambos casos se vuelve a preguntar.
            int? disclosure = root["disclosure"] is null ? null
                : root["disclosure"] is JsonValue shown && shown.TryGetValue(out int accepted) && accepted > 0 ? accepted : 0;
            return (settings with { Disclosure = disclosure }, recovered);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return (Restricted, true);
        }
    }

    private static PrivacySettings Restricted => new(false, false, false, PrivacyOrigin.Legacy);

    // keepInvalid: el archivo actual no se pudo interpretar. Antes de reemplazarlo con la nueva elección se
    // conserva una copia en privacy.invalid.json, así no se pierde sin dejar rastro.
    public void Save(PrivacySettings settings, bool keepInvalid = false)
    {
        var json = new JsonObject
        {
            ["version"] = Version,
            ["origin"] = settings.Origin == PrivacyOrigin.New ? "new" : "legacy",
            ["vocaCloud"] = settings.VocaCloud,
            ["autoSearch"] = settings.AutoSearch,
            ["lrclib"] = settings.Lrclib,
            ["confirmedAtUtc"] = settings.ConfirmedAtUtc?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["disclosure"] = settings.Disclosure
        };
        var folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder);
        if (keepInvalid && File.Exists(file))
        {
            try { File.Copy(file, Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + ".invalid.json"), overwrite: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        var temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temporary, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, file, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

// Única fuente de lo que Voca puede hacer hacia afuera. Cada servicio consulta acá antes de salir a la red y
// PrivacyGate lo vuelve a comprobar en el cliente HTTP, así una ruta nueva no puede saltearse la preferencia.
// Los cambios valen en el acto y se guardan enseguida: apagar un servicio no espera a un botón «Aplicar».
internal sealed class PrivacyService
{
    // Versión de lo que Voca informa antes de pedir una elección: qué lee la extensión y qué recibe cada
    // servicio (PrivacyCopy y el asistente de primera ejecución). Subirla cuando cambien esas prácticas:
    // las elecciones hechas con una versión anterior dejan de valer y se vuelve a preguntar.
    // 2: Voca Cloud también gobierna la restauración y renovación de la sesión de la cuenta (Voca 0.4.0).
    public const int DisclosureVersion = 2;

    private readonly PrivacyStore? store;

    // previousInstall: si ya había datos de Voca en el equipo antes de crear privacy.json.
    public PrivacyService(PrivacyStore? store = null, PrivacyLimits? limits = null, Func<bool>? previousInstall = null)
    {
        this.store = store;
        Limits = limits ?? PrivacyLimits.None;
        var (saved, recovered) = store?.Load() ?? (null, false);
        Recovered = recovered;
        if (saved is not null)
        {
            // En los tres casos el archivo no se toca hasta una nueva elección.
            // Ilegible o de un formato desconocido: nada de lo que diga cuenta como permiso. Todo queda apagado.
            if (recovered) Settings = new(false, false, false, saved.Origin);
            // Elecciones sin versión de divulgación (archivos anteriores, o disclosure: null): no demuestran que
            // la persona haya visto lo que Voca informa ahora. Se descartan en memoria y se vuelve a preguntar.
            else if (saved.Any && saved.Disclosure is null) (Unverified, Settings) = (true, new(null, null, null, saved.Origin));
            // Elegido con otra divulgación: esas respuestas no cubren lo que Voca informa ahora.
            else if (saved.Any && saved.Disclosure != DisclosureVersion) (DisclosureChanged, Settings) = (true, new(null, null, null, saved.Origin));
            else Settings = saved;
            return;
        }
        Settings = new(null, null, null, previousInstall?.Invoke() == true ? PrivacyOrigin.Legacy : PrivacyOrigin.New);
        // Se deja constancia del origen ahora: después de este arranque ya habría archivos de Voca y no se
        // podría distinguir una instalación nueva de una anterior.
        Persist();
    }

    public PrivacySettings Settings { get; private set; }
    public PrivacyLimits Limits { get; }
    // privacy.json estaba dañado: lo ilegible quedó apagado hasta que la persona lo revise.
    public bool Recovered { get; private set; }
    // Las elecciones guardadas se hicieron con otra versión de la divulgación y hay que volver a elegir.
    public bool DisclosureChanged { get; private set; }
    // Había elecciones guardadas sin constancia de la divulgación con la que se hicieron: no valen.
    public bool Unverified { get; private set; }

    public PrivacyConsent Consent => Recovered ? PrivacyConsent.Invalid : DisclosureChanged ? PrivacyConsent.Expired
        : Settings.Complete ? PrivacyConsent.Current
        : Unverified || (!Settings.Any && Settings.Origin == PrivacyOrigin.Legacy) ? PrivacyConsent.Unverified
        : Settings.Any ? PrivacyConsent.Incomplete : PrivacyConsent.New;
    // El último cambio vale en esta sesión pero no se pudo escribir en disco.
    public bool Unsaved { get; private set; }
    public event Action? Changed;

    public PrivacyChoiceState StateOf(PrivacyFeature feature) => Settings[feature] is not null ? PrivacyChoiceState.Explicit
        : Settings.Origin == PrivacyOrigin.Legacy ? PrivacyChoiceState.Legacy : PrivacyChoiceState.Unset;

    // Falta alguna elección explícita. El asistente de primera ejecución se muestra con esta condición.
    public bool NeedsReview => !Settings.Complete;

    // Hay tratamientos detenidos a la espera de una elección (solo con RequireConsent).
    public bool ConsentPending => Limits.RequireConsent && NeedsReview;

    // Lo que la persona quiere, sin contar las restricciones del equipo. Sin elegir vale el comportamiento
    // de siempre, salvo que el equipo exija una elección previa.
    public bool Preference(PrivacyFeature feature) => Settings[feature] ?? !(Limits.RequireConsent || DisclosureChanged || Unverified);

    // Búsquedas y descargas directas en LRCLIB.
    public bool Lrclib => Limits.Lrclib && Preference(PrivacyFeature.Lrclib);
    // Valoraciones y reportes: solo hablan con Voca.Api.
    public bool Community => Limits.VocaCloud && Preference(PrivacyFeature.VocaCloud);
    // Consultar el catálogo hace que el servidor busque en LRCLIB, y sus candidatas se descargan de LRCLIB:
    // con LRCLIB apagado sería una consulta indirecta que contradice la preferencia.
    public bool Catalog => Community && Lrclib;
    // Sin LRCLIB no hay dónde buscar.
    public bool AutoSearch => Limits.AutoSearch && Preference(PrivacyFeature.AutoSearch) && Lrclib;
    // Todo lo que Voca hace sola con la cuenta: restaurar la sesión al abrir, renovar tokens, reintentar sin
    // conexión, leer el perfil e iniciar sesión. Habla con Voca.Api, así que exige Voca Cloud activado.
    public bool Session => Community;
    // Administrar la cuenta a pedido de la persona (cerrar la sesión guardada, eliminar la cuenta) sigue disponible
    // con Voca Cloud desactivado: apagar el servicio no borra la cuenta ni las credenciales. Esas acciones avisan
    // antes si necesitan conexión. Solo se oculta si el equipo no tiene Voca Cloud o falta elegir sobre él.
    public bool Account => Limits.VocaCloud && !((Limits.RequireConsent || DisclosureChanged || Unverified) && Settings.VocaCloud is null);

    public void Set(PrivacyFeature feature, bool enabled)
    {
        if (Settings[feature] == enabled) return;
        Apply(Settings.With(feature, enabled));
    }

    // Hay que mostrar el asistente de primera ejecución: falta una elección que detiene consultas, o las
    // preferencias guardadas no se pudieron leer.
    public bool FirstRunPending => ConsentPending || Recovered;

    // Elección completa hecha en el asistente de primera ejecución: las tres decisiones se guardan juntas.
    public void Choose(bool vocaCloud, bool autoSearch, bool lrclib, DateTimeOffset? now = null) => Apply(Settings with
    {
        VocaCloud = vocaCloud, AutoSearch = autoSearch, Lrclib = lrclib, ConfirmedAtUtc = now ?? DateTimeOffset.UtcNow
    });

    // Deja como elección explícita lo que hoy se muestra en cada servicio. Lo llama la persona desde la ventana
    // de privacidad.
    public void Confirm(DateTimeOffset? now = null)
    {
        var confirmed = Settings;
        foreach (var feature in Enum.GetValues<PrivacyFeature>())
            if (confirmed[feature] is null) confirmed = confirmed.With(feature, Preference(feature));
        Apply(confirmed with { ConfirmedAtUtc = now ?? DateTimeOffset.UtcNow });
    }

    private void Apply(PrivacySettings settings)
    {
        // Quien elige lo hace con la divulgación vigente delante, en el asistente o en Privacidad.
        Settings = settings with { Disclosure = settings.Any ? DisclosureVersion : null };
        bool invalid = Recovered;
        if (settings.Complete) Recovered = DisclosureChanged = Unverified = false;
        Persist(invalid);
        Changed?.Invoke();
    }

    private void Persist(bool keepInvalid = false)
    {
        if (store is null) return;
        try
        {
            store.Save(Settings, keepInvalid);
            Unsaved = false;
        }
        // Sin poder escribir, la elección vale mientras Voca siga abierta.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Unsaved = true; }
    }
}

// Una solicitud que la configuración de privacidad no permite. Hereda de HttpRequestException para que quien
// ya trata una falla de red no necesite un caso nuevo.
internal sealed class PrivacyBlockedException() : HttpRequestException("Este servicio está desactivado en Privacidad.");

// Último control antes de la red. Cada HttpClient de Voca pasa por uno: si el servicio no está permitido la
// solicitud no sale, y las que estaban en curso se cancelan en cuanto se lo desactiva.
internal sealed class PrivacyGate : DelegatingHandler
{
    private readonly PrivacyService privacy;
    private readonly Func<HttpRequestMessage, bool> allowed;
    private readonly ConcurrentDictionary<CancellationTokenSource, HttpRequestMessage> pending = new();

    // Marca una solicitud que la persona pidió expresamente y de la que fue avisada (cerrar una sesión guardada
    // con Voca Cloud desactivado). Solo la considera el control del cliente de la cuenta.
    public static HttpRequestOptionsKey<bool> Requested => VocaAccountBackend.Requested;

    // Cliente de la cuenta: lo automático exige Voca Cloud activado; lo pedido expresamente, que la cuenta se
    // pueda administrar en este equipo.
    public static Func<HttpRequestMessage, bool> Accounts(PrivacyService privacy) => request =>
        privacy.Session || (privacy.Account && request.Options.TryGetValue(Requested, out bool requested) && requested);

    // Valoraciones y reportes dependen de Voca Cloud. Pedir que el servidor actualice una letra lo hace consultar
    // a LRCLIB, así que además exige LRCLIB activo.
    public static Func<HttpRequestMessage, bool> Ratings(PrivacyService privacy) => request =>
        request.RequestUri?.OriginalString.EndsWith("/lyrics/refresh", StringComparison.Ordinal) == true ? privacy.Catalog : privacy.Community;

    public PrivacyGate(PrivacyService privacy, Func<HttpRequestMessage, bool> allowed, HttpMessageHandler? inner = null)
        : base(inner ?? new HttpClientHandler())
    {
        (this.privacy, this.allowed) = (privacy, allowed);
        privacy.Changed += CancelDisallowed;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (!allowed(request)) throw new PrivacyBlockedException();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        pending[stop] = request;
        try
        {
            // Pudo desactivarse entre la comprobación y el registro.
            if (!allowed(request)) throw new PrivacyBlockedException();
            return await base.SendAsync(request, stop.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested && stop.IsCancellationRequested)
        {
            throw new PrivacyBlockedException();
        }
        finally { pending.TryRemove(stop, out _); }
    }

    private void CancelDisallowed()
    {
        foreach (var (stop, request) in pending)
        {
            if (allowed(request)) continue;
            try { stop.Cancel(); }
            catch (ObjectDisposedException) { }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) privacy.Changed -= CancelDisallowed;
        base.Dispose(disposing);
    }
}

internal sealed record StorageSummary(int Downloaded, int Imported, int Offsets, long Bytes)
{
    public int Lyrics => Downloaded + Imported;
}

// Lo que Voca guardó en la carpeta de letras, para mostrarlo y borrarlo por partes. Solo toca archivos con los
// nombres que Voca genera para un video (<hex del ID>.lrc/.json/.offset y el <ID>.lrc de la versión 0.1), en el
// primer nivel de la carpeta. Cualquier otro archivo, los originales importados desde otro lugar, la cuenta,
// la apariencia y la ventana quedan fuera de su alcance.
internal sealed class LyricsStorage(string folder)
{
    private const string DownloadTag = "[voca-lrclib-id:";

    public string Folder => folder;

    public StorageSummary Summarize()
    {
        int downloaded = 0, imported = 0, offsets = 0;
        long bytes = 0;
        foreach (var file in Managed())
        {
            try { bytes += file.Length; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            switch (file.Extension.ToLowerInvariant())
            {
                case ".offset": offsets++; break;
                case ".lrc" when IsDownload(file): downloaded++; break;
                case ".lrc": imported++; break;
            }
        }
        return new(downloaded, imported, offsets, bytes);
    }

    // Letras bajadas de LRCLIB, con sus datos de origen. Los desfases se conservan: se borran aparte.
    public int DeleteDownloaded() => DeleteLyrics(download: true);

    // Copias que Voca hizo al vincular un .lrc. El archivo original está en otro lugar y no se toca.
    public int DeleteImported() => DeleteLyrics(download: false);

    public int DeleteOffsets() => Managed().Where(file => file.Extension.Equals(".offset", StringComparison.OrdinalIgnoreCase)).Count(Delete);

    private int DeleteLyrics(bool download)
    {
        int count = 0;
        foreach (var file in Managed().Where(f => f.Extension.Equals(".lrc", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            if (IsDownload(file) != download || !Delete(file)) continue;
            count++;
            // Los datos de origen describen esa letra: sin ella no significan nada.
            if (IsEncodedId(Path.GetFileNameWithoutExtension(file.Name)))
                Delete(new FileInfo(Path.ChangeExtension(file.FullName, ".json")));
        }
        return count;
    }

    private IEnumerable<FileInfo> Managed()
    {
        FileInfo[] files;
        try
        {
            var directory = new DirectoryInfo(folder);
            if (!directory.Exists) return [];
            files = directory.GetFiles();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        return files.Where(file =>
        {
            string name = Path.GetFileNameWithoutExtension(file.Name), extension = file.Extension.ToLowerInvariant();
            if (extension is not (".lrc" or ".json" or ".offset") || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            return IsEncodedId(name) || (extension == ".lrc" && PlaybackFrame.ValidId(name));
        });
    }

    private static bool IsEncodedId(string name)
    {
        if (name.Length != 22) return false;
        try { return PlaybackFrame.ValidId(System.Text.Encoding.ASCII.GetString(Convert.FromHexString(name))); }
        catch (FormatException) { return false; }
    }

    // Las descargas empiezan con la etiqueta que Voca agrega al guardarlas. Un archivo que no se puede leer
    // no se clasifica como descarga ni se borra como tal.
    private static bool IsDownload(FileInfo file)
    {
        try
        {
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[DownloadTag.Length + 3];
            int read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
            var text = System.Text.Encoding.UTF8.GetString(head, 0, read).TrimStart('﻿');
            return text.StartsWith(DownloadTag, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool Delete(FileInfo file)
    {
        try
        {
            if (!file.Exists) return false;
            file.Delete();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
