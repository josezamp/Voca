using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;

namespace Voca;

// Los mismos textos en la ventana de privacidad y en el asistente de primera ejecución: lo que se informa
// antes de elegir es lo mismo que se puede releer después.
internal static class PrivacyCopy
{
    public const string CloudTitle = "Voca Cloud", AutoTitle = "Búsqueda automática de letras", LrclibTitle = "LRCLIB";
    public const string Cloud =
        "Catálogo compartido y cuentas de Voca. Cuando se busca la letra de una canción, Voca le envía el ID del video, el título, " +
        "el artista y la duración para recibir versiones candidatas y sus valoraciones. La búsqueda no lleva tus archivos, tus " +
        "ajustes ni datos de tu cuenta. Si iniciaste sesión, Voca además la renueva con el servidor al abrirse. Desactivado, " +
        "Voca no se conecta con Voca Cloud por su cuenta: no hay catálogo, valoraciones ni reportes, y la sesión guardada queda " +
        "en pausa, sin borrarse. Las letras guardadas siguen funcionando.";
    public const string Auto =
        "Busca la letra apenas empieza una canción que no tiene una guardada, sin que lo pidas. Desactivada, Voca solo busca " +
        "cuando elegís «Buscar letra» (búsqueda manual).";
    public const string Lrclib =
        "Proveedor externo de letras. Recibe el título y el artista de cada búsqueda y el identificador de la letra que se descarga, " +
        "además de tu dirección IP. Desactivado, Voca no busca ni descarga letras, ni directamente ni a través de Voca Cloud. " +
        "Podés seguir usando las letras guardadas y vincular archivos .lrc.";
    // Lo que la extensión lee del reproductor y a dónde va. Coincide con docs/privacy.md.
    public const string Player =
        "La extensión lee del reproductor de YouTube Music el ID del video, el título, el artista, la duración, la posición, " +
        "la velocidad y el estado de reproducción, y se los pasa a esta aplicación dentro de tu equipo. No lee el audio, " +
        "contraseñas ni otras pestañas, no guarda un historial y no hace solicitudes de red.";
}

// Un servicio externo en la ventana de privacidad: interruptor, explicación y de dónde sale su valor.
internal sealed class PrivacyToggle(PrivacyService privacy, PrivacyFeature feature, string title, string description,
    Func<string?> dependency) : INotifyPropertyChanged
{
    public PrivacyFeature Feature => feature;
    public string Title => title;
    public string Description => description;

    // Lo que el equipo no permite se muestra apagado y no se puede cambiar desde acá.
    public bool IsLocked => !privacy.Limits[feature];

    public bool IsOn
    {
        get => !IsLocked && privacy.Preference(feature);
        set { if (!IsLocked) privacy.Set(feature, value); }
    }

    public string Status
    {
        get
        {
            if (IsLocked) return "Desactivado por la configuración de este equipo. No se puede cambiar desde acá.";
            if (dependency() is { } note) return note;
            if (privacy.StateOf(feature) == PrivacyChoiceState.Explicit) return "Elegido por vos.";
            // Lo que no tiene una elección vigente no se presenta como una autorización anterior.
            if (!privacy.Preference(feature)) return "Sin elegir: queda desactivado hasta que lo decidas.";
            return privacy.StateOf(feature) == PrivacyChoiceState.Legacy ? "Sin elegir: sigue como en tu instalación anterior."
                : "Sin elegir: valor predeterminado.";
        }
    }

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}

// Estado de la ventana de privacidad. Los interruptores escriben directo en PrivacyService, que los guarda y
// avisa al resto de Voca en el acto. Cada borrado pide antes una confirmación propia, dentro de la ventana.
internal sealed class PrivacyViewModel : INotifyPropertyChanged, IDisposable
{
    public const string PrivacyUrl = "https://voca.lacasadelplan.com.ar/privacy", TermsUrl = "https://voca.lacasadelplan.com.ar/terms";
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-AR");
    private readonly PrivacyService privacy;
    private readonly LyricsStorage storage;
    private readonly AppearanceService appearance;
    private readonly AccountSession? account;
    private readonly Action<Uri> openPage;
    private readonly Action<string> openFolder;
    private readonly Action? libraryChanged;
    private StorageSummary summary;
    private Func<string>? pending;
    private string confirmText = "", confirmAction = "", storageNotice = "", accountNotice = "", legalNotice = "";
    private bool disposed;

    public PrivacyViewModel(PrivacyService privacy, LyricsStorage storage, AppearanceService appearance, AccountSession? account,
        Action<Uri> openPage, Action<string> openFolder, Action? showAccount = null, Action? libraryChanged = null)
    {
        (this.privacy, this.storage, this.appearance, this.account, this.openPage, this.openFolder, this.libraryChanged) =
            (privacy, storage, appearance, account, openPage, openFolder, libraryChanged);
        summary = storage.Summarize();
        VocaCloud = new(privacy, PrivacyFeature.VocaCloud, PrivacyCopy.CloudTitle, PrivacyCopy.Cloud,
            () => privacy.Preference(PrivacyFeature.VocaCloud) && !privacy.Lrclib
                ? "Con LRCLIB desactivado no se consulta el catálogo: el servidor le pasaría la búsqueda a LRCLIB. Podés seguir valorando y reportando letras ya guardadas."
                : null);
        AutoSearch = new(privacy, PrivacyFeature.AutoSearch, PrivacyCopy.AutoTitle, PrivacyCopy.Auto,
            () => privacy.Lrclib ? null : "No se usa mientras LRCLIB esté desactivado.");
        Lrclib = new(privacy, PrivacyFeature.Lrclib, PrivacyCopy.LrclibTitle, PrivacyCopy.Lrclib,
            () => null);
        Services = [VocaCloud, AutoSearch, Lrclib];
        ConfirmChoicesCommand = new RelayCommand(() => privacy.Confirm(), () => privacy.NeedsReview);
        OpenFolderCommand = new RelayCommand(OpenFolder);
        DeleteDownloadedCommand = new RelayCommand(() => Ask(
            $"Se {Plural(summary.Downloaded, "va a eliminar 1 letra descargada", "van a eliminar {0} letras descargadas")} de LRCLIB, con sus datos de origen. " +
            "Los ajustes de sincronización se conservan. No se puede deshacer.", "Eliminar descargadas",
            () => Deleted(storage.DeleteDownloaded(), "letra descargada", "letras descargadas")), () => summary.Downloaded > 0);
        DeleteImportedCommand = new RelayCommand(() => Ask(
            $"Se {Plural(summary.Imported, "va a eliminar 1 copia", "van a eliminar {0} copias")} que Voca guardó al vincular archivos .lrc. " +
            "Los archivos originales que importaste quedan donde estaban. No se puede deshacer.", "Eliminar copias",
            () => Deleted(storage.DeleteImported(), "copia de letra importada", "copias de letras importadas")), () => summary.Imported > 0);
        DeleteOffsetsCommand = new RelayCommand(() => Ask(
            $"Se {Plural(summary.Offsets, "va a eliminar 1 ajuste de sincronización", "van a eliminar {0} ajustes de sincronización")}. " +
            "Las letras quedan guardadas y vuelven a su tiempo original. No se puede deshacer.", "Eliminar ajustes",
            () => Deleted(storage.DeleteOffsets(), "ajuste de sincronización", "ajustes de sincronización")), () => summary.Offsets > 0);
        ResetAppearanceCommand = new RelayCommand(() => Ask(
            "Se va a volver a Voca Classic: tema, fuente, tamaño, colores y transparencia. Las letras y sus ajustes no cambian.",
            "Restablecer apariencia", ResetAppearance), () => appearance.Saved != AppearanceThemes.Classic.Settings ||
                appearance.Current != AppearanceThemes.Classic.Settings);
        ConfirmCommand = new RelayCommand(RunPending, () => pending is not null);
        CancelCommand = new RelayCommand(() => SetPending(null, "", ""), () => pending is not null);
        bool signedIn() => account?.State is AccountState.Authenticated or AccountState.Offline;
        // Una sesión en pausa no se consulta, pero se puede cerrar y la cuenta se puede eliminar.
        bool stored() => signedIn() || account?.State == AccountState.Paused;
        ViewAccountCommand = new RelayCommand(() => showAccount?.Invoke(), () => showAccount is not null && signedIn());
        SignOutCommand = new RelayCommand(() =>
        {
            if (account is null) return;
            if (privacy.Session) { _ = account.SignOutAsync(); return; }
            // Con Voca Cloud desactivado nada sale sin aviso: cerrar la sesión también en el servidor necesita conexión.
            AccountNotice = "";
            Ask("Se va a borrar la sesión guardada en este equipo. Para invalidarla también en el servidor, Voca envía una única " +
                "solicitud a Voca Cloud aunque esté desactivado. No se consulta nada más.", "Cerrar sesión", () =>
                {
                    _ = account.SignOutAsync();
                    AccountNotice = "Se borró la sesión de este equipo y se envió el pedido para invalidarla en el servidor.";
                    return "";
                });
        }, stored);
        DeleteAccountCommand = new RelayCommand(() =>
        {
            if (account is not null) AccountNotice = Open(account.PageUri("account/delete")) ? "Continuá en tu navegador." : "No se pudo abrir el navegador.";
        }, stored);
        OpenPrivacyCommand = new RelayCommand(() => LegalNotice = Open(new Uri(PrivacyUrl)) ? "" : "No se pudo abrir el navegador.");
        OpenTermsCommand = new RelayCommand(() => LegalNotice = Open(new Uri(TermsUrl)) ? "" : "No se pudo abrir el navegador.");
        privacy.Changed += Refresh;
        appearance.Changed += Refresh;
        if (account is not null) account.Changed += Refresh;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public PrivacyToggle VocaCloud { get; }
    public PrivacyToggle AutoSearch { get; }
    public PrivacyToggle Lrclib { get; }
    public IReadOnlyList<PrivacyToggle> Services { get; }
    public ICommand ConfirmChoicesCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand DeleteDownloadedCommand { get; }
    public ICommand DeleteImportedCommand { get; }
    public ICommand DeleteOffsetsCommand { get; }
    public ICommand ResetAppearanceCommand { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ViewAccountCommand { get; }
    public ICommand SignOutCommand { get; }
    public ICommand DeleteAccountCommand { get; }
    public ICommand OpenPrivacyCommand { get; }
    public ICommand OpenTermsCommand { get; }

    // Aviso sobre el estado de las elecciones. Vacío cuando la persona ya eligió todo.
    public string ReviewNotice =>
        privacy.Recovered ? "No se pudieron leer tus preferencias de privacidad. Lo que no se pudo leer quedó desactivado: revisalo y activá lo que quieras usar."
        : privacy.DisclosureChanged ? "Cambió la información sobre los datos que usa Voca. Tus elecciones anteriores quedaron sin efecto: volvé a elegir qué servicios usar."
        : privacy.Unverified ? "Voca no puede comprobar que hayas visto la información vigente sobre los datos que usa. Tus elecciones anteriores quedaron sin efecto: volvé a elegir qué servicios usar."
        : privacy.ConsentPending ? "Todavía no elegiste qué servicios externos usar. Lo que no elijas queda desactivado."
        : !privacy.NeedsReview ? ""
        : privacy.Settings.Origin == PrivacyOrigin.Legacy
            ? "Estos servicios siguen como en tu instalación anterior. Todavía no los elegiste: revisalos y confirmá, o cambiá lo que quieras."
            : "Estos son los valores predeterminados. Todavía no los elegiste: revisalos y confirmá, o cambiá lo que quieras.";
    public bool ReviewVisible => ReviewNotice.Length > 0;
    public bool CanConfirmChoices => privacy.NeedsReview;
    public string SaveNotice => privacy.Unsaved ? "No se pudo guardar el cambio en disco. Vale hasta que cierres Voca." : "";

    public string LyricsCount => summary.Lyrics.ToString("N0", Culture);
    public string LyricsDetail => summary.Lyrics == 0 ? "" :
        $"{summary.Downloaded.ToString("N0", Culture)} {(summary.Downloaded == 1 ? "descargada" : "descargadas")} · " +
        $"{summary.Imported.ToString("N0", Culture)} {(summary.Imported == 1 ? "importada" : "importadas")}";
    public string SpaceUsed => FormatBytes(summary.Bytes);
    public string OffsetCount => summary.Offsets.ToString("N0", Culture);
    public string Folder => storage.Folder;

    public bool ConfirmVisible => pending is not null;
    public string ConfirmText => confirmText;
    public string ConfirmAction => confirmAction;

    public string StorageNotice
    {
        get => storageNotice;
        private set { storageNotice = value; Raise(nameof(StorageNotice)); }
    }

    public bool AccountAvailable => account is not null && privacy.Account;
    public string AccountStatus => account is null || !privacy.Limits.VocaCloud ? "Las cuentas de Voca no están disponibles en este equipo."
        : !privacy.Account ? "La cuenta queda en pausa hasta que elijas si querés usar Voca Cloud."
        : !privacy.Session ? account.State == AccountState.Paused
            ? (account.Profile is { } paused ? $"Hay una sesión de @{paused.Username} guardada en este equipo. " : "Hay una sesión guardada en este equipo. ") +
              "Está en pausa porque Voca Cloud está desactivado: Voca no la renueva ni consulta tu perfil."
            : "Voca Cloud está desactivado: no se puede iniciar sesión. Voca funciona igual sin cuenta."
        : account.State switch
        {
            AccountState.Paused => "Retomando la sesión guardada.",
            AccountState.Authenticated => account.Profile is { } profile ? $"Sesión iniciada como @{profile.Username}." : "Sesión iniciada.",
            AccountState.Offline => "Hay una sesión guardada, pero no hay conexión con Voca.",
            AccountState.Authenticating => "Terminá de iniciar sesión en tu navegador.",
            AccountState.SessionExpired => "La sesión venció. No hay ninguna sesión guardada en este equipo.",
            _ => "No iniciaste sesión. Voca funciona igual sin cuenta."
        };
    public string AccountExplanation =>
        "Con Voca Cloud activado y la sesión iniciada, Voca la renueva con el servidor al abrirse. Con Voca Cloud desactivado la sesión " +
        "queda en pausa: no se renueva ni se consulta, y el token sigue guardado y cifrado en este equipo hasta que la cierres. " +
        "Cerrar sesión borra ese token y le pide al servidor que lo invalide: es la única solicitud que Voca puede enviar con Voca Cloud " +
        "desactivado, y antes te avisa. Eliminar la cuenta se hace en tu navegador, que se conecta con Voca: borra del servidor tu perfil, " +
        "tus sesiones y tus valoraciones, y no borra los archivos de este equipo. Borrar letras, ajustes o preferencias de este equipo " +
        "no cambia nada en el servidor.";

    public string AccountNotice
    {
        get => accountNotice;
        private set { accountNotice = value; Raise(nameof(AccountNotice)); }
    }

    public string LegalNotice
    {
        get => legalNotice;
        private set { legalNotice = value; Raise(nameof(LegalNotice)); }
    }

    // Vuelve a contar los archivos: otra ventana pudo guardar o reemplazar una letra mientras tanto.
    public void RefreshStorage()
    {
        summary = storage.Summarize();
        Refresh();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        privacy.Changed -= Refresh;
        appearance.Changed -= Refresh;
        if (account is not null) account.Changed -= Refresh;
    }

    private void Ask(string text, string action, Func<string> work)
    {
        StorageNotice = "";
        SetPending(work, text, action);
    }

    private void SetPending(Func<string>? work, string text, string action)
    {
        (pending, confirmText, confirmAction) = (work, text, action);
        Refresh();
    }

    private void RunPending()
    {
        if (pending is not { } work) return;
        SetPending(null, "", "");
        string result = work();
        summary = storage.Summarize();
        StorageNotice = result;
        Refresh();
    }

    private string Deleted(int count, string one, string many)
    {
        libraryChanged?.Invoke();
        return count == 0 ? "No se eliminó ningún archivo." : count == 1 ? $"Se eliminó 1 {one}." : $"Se eliminaron {count.ToString("N0", Culture)} {many}.";
    }

    private string ResetAppearance()
    {
        try
        {
            appearance.Preview(AppearanceThemes.Classic.Settings);
            appearance.Commit();
            return "La apariencia volvió a Voca Classic.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "No se pudieron guardar las preferencias. Revisá el acceso a la carpeta de Voca.";
        }
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(storage.Folder);
            openFolder(storage.Folder);
            StorageNotice = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
        {
            StorageNotice = "No se pudo abrir la carpeta.";
        }
    }

    private bool Open(Uri page)
    {
        try
        {
            openPage(page);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { return false; }
    }

    private void Refresh()
    {
        foreach (var service in Services) service.Refresh();
        Raise(string.Empty);
        CommandManager.InvalidateRequerySuggested();
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private static string Plural(int count, string one, string many) =>
        count == 1 ? one : string.Format(Culture, many, count.ToString("N0", Culture));

    internal static string FormatBytes(long bytes) => bytes switch
    {
        < 1024 => $"{bytes.ToString("N0", Culture)} bytes",
        < 1024 * 1024 => (bytes / 1024d).ToString("0.#", Culture) + " KB",
        _ => (bytes / (1024d * 1024)).ToString("0.#", Culture) + " MB"
    };
}
