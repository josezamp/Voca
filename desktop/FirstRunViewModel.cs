using System.ComponentModel;
using System.Windows.Input;

namespace Voca;

// Una decisión del asistente. Arranca desactivada: nada viene premarcado, activar es siempre un gesto de la persona.
internal sealed class FirstRunChoice(PrivacyFeature feature, string title, string description, bool locked, bool on,
    Func<string?> note, Action changed) : INotifyPropertyChanged
{
    private bool on = on && !locked;

    public PrivacyFeature Feature => feature;
    public string Title => title;
    public string Description => description;
    // Lo que el equipo no permite se muestra apagado y no se puede activar.
    public bool IsLocked => locked;

    public bool IsOn
    {
        get => on;
        set
        {
            if (locked || on == value) return;
            on = value;
            changed();
        }
    }

    public string Status => locked ? "Desactivado por la configuración de este equipo. No se puede cambiar desde acá." : note() ?? "";

    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public event PropertyChangedEventHandler? PropertyChanged;
}

// Asistente de primera ejecución. Informa qué lee Voca y qué enviaría a cada servicio, y recién al terminar guarda
// las tres decisiones juntas. Hasta entonces PrivacyService mantiene todo detenido: cerrar la ventana sin elegir
// no autoriza nada y el asistente vuelve a aparecer la próxima vez.
internal sealed class FirstRunViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly PrivacyService privacy;
    private readonly Action<Uri> openPage;
    private string legalNotice = "";
    private bool disposed;

    public FirstRunViewModel(PrivacyService privacy, Action<Uri> openPage)
    {
        (this.privacy, this.openPage) = (privacy, openPage);
        // Solo una elección vigente se muestra activada (una elección incompleta). Lo heredado, vencido o ilegible
        // llega acá sin elegir o apagado: una autorización anterior nunca se presenta como una decisión nueva.
        FirstRunChoice Choice(PrivacyFeature feature, string title, string description, Func<string?> note) => new(feature, title,
            description, !privacy.Limits[feature], privacy.Settings[feature] == true, note, Refresh);
        VocaCloud = Choice(PrivacyFeature.VocaCloud, PrivacyCopy.CloudTitle, PrivacyCopy.Cloud, () => VocaCloud!.IsOn && !Lrclib!.IsOn
            ? "Sin LRCLIB no se consulta el catálogo: el servidor le pasaría la búsqueda a LRCLIB. Sí vas a poder valorar y reportar letras ya guardadas."
            : null);
        AutoSearch = Choice(PrivacyFeature.AutoSearch, PrivacyCopy.AutoTitle, PrivacyCopy.Auto,
            () => AutoSearch!.IsOn && !Lrclib!.IsOn ? "No se usa mientras LRCLIB esté desactivado." : null);
        Lrclib = Choice(PrivacyFeature.Lrclib, PrivacyCopy.LrclibTitle, PrivacyCopy.Lrclib, () => null);
        Choices = [VocaCloud, AutoSearch, Lrclib];
        EnableAllCommand = new RelayCommand(() => { foreach (var choice in Choices) choice.IsOn = true; },
            () => Choices.Any(choice => !choice.IsLocked && !choice.IsOn));
        AcceptCommand = new RelayCommand(Accept);
        OpenPrivacyCommand = new RelayCommand(() => Open(PrivacyViewModel.PrivacyUrl));
        OpenTermsCommand = new RelayCommand(() => Open(PrivacyViewModel.TermsUrl));
        privacy.Changed += PrivacyChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? CloseRequested;

    public FirstRunChoice VocaCloud { get; }
    public FirstRunChoice AutoSearch { get; }
    public FirstRunChoice Lrclib { get; }
    public IReadOnlyList<FirstRunChoice> Choices { get; }
    public ICommand EnableAllCommand { get; }
    public ICommand AcceptCommand { get; }
    public ICommand OpenPrivacyCommand { get; }
    public ICommand OpenTermsCommand { get; }

    public string Title => privacy.Consent switch
    {
        PrivacyConsent.Invalid => "Revisá tu privacidad",
        PrivacyConsent.Expired => "Volvé a revisar tu privacidad",
        PrivacyConsent.Unverified => "Voca ahora te pregunta antes",
        _ => privacy.Settings.Origin == PrivacyOrigin.Legacy ? "Voca ahora te pregunta antes" : "Te damos la bienvenida a Voca"
    };

    public string Intro =>
        privacy.DisclosureChanged && !privacy.Recovered
            ? "Cambió la información sobre los datos que usa Voca, así que dejó de consultar servicios externos hasta que vuelvas a elegir. Leé de nuevo qué recibe cada servicio. Tus letras guardadas siguen funcionando."
        : privacy.Recovered
            ? "No se pudieron leer tus preferencias de privacidad, así que Voca dejó de consultar servicios externos. Elegí de nuevo qué puede usar. Tus letras guardadas siguen funcionando."
        : privacy.Unverified
            ? "Voca no puede comprobar que hayas visto la información vigente sobre los datos que usa, así que dejó de consultar servicios externos hasta que elijas. Tus elecciones anteriores no se dan por aceptadas. Tus letras guardadas, tus ajustes y tu apariencia siguen como estaban."
        : privacy.Settings.Origin == PrivacyOrigin.Legacy
            ? "Hasta ahora Voca consultaba estos servicios sin preguntarte. Desde esta versión no consulta nada hasta que elijas. Tus letras guardadas y tus ajustes siguen como estaban."
            : "Voca muestra la letra de lo que suena en YouTube Music. Antes de consultar cualquier servicio externo necesita que elijas. Hasta entonces no sale nada de tu equipo.";

    public string Player => PrivacyCopy.Player;

    // Qué va a pasar con lo que está marcado ahora, dicho antes de guardar.
    public string Summary =>
        !Lrclib.IsOn && !VocaCloud.IsOn
            ? "Modo local: Voca no hace ninguna consulta por su cuenta. Usa solo letras guardadas y archivos .lrc que vincules. Una sesión guardada queda en pausa."
        : !Lrclib.IsOn ? "Así, Voca no busca ni descarga letras. Consulta Voca Cloud cuando abrís las valoraciones de una letra guardada" + Session
        : (VocaCloud.IsOn ? "Así, Voca consulta Voca Cloud y LRCLIB" : "Así, Voca consulta solo LRCLIB") +
          (AutoSearch.IsOn ? " al empezar una canción sin letra guardada y cuando elegís «Buscar letra»" : " únicamente cuando elegís «Buscar letra»") +
          (VocaCloud.IsOn ? Session : ". Una sesión guardada queda en pausa.");

    // Con Voca Cloud activado hay una consulta más que no depende de las letras.
    private const string Session = " y, si iniciaste sesión, para mantenerla al abrir Voca.";

    public string LegalNotice
    {
        get => legalNotice;
        private set { legalNotice = value; Notify(nameof(LegalNotice)); }
    }

    private void Accept()
    {
        privacy.Choose(VocaCloud.IsOn, AutoSearch.IsOn, Lrclib.IsOn);
        CloseRequested?.Invoke();
    }

    private void Open(string url)
    {
        try
        {
            openPage(new Uri(url));
            LegalNotice = "";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException)
        {
            LegalNotice = "No se pudo abrir el navegador.";
        }
    }

    // Si la persona termina de elegir desde la ventana de privacidad, el asistente ya no hace falta.
    private void PrivacyChanged()
    {
        if (!privacy.FirstRunPending) CloseRequested?.Invoke();
    }

    private void Refresh()
    {
        foreach (var choice in Choices) choice.Refresh();
        Notify(nameof(Summary));
        CommandManager.InvalidateRequerySuggested();
    }

    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        privacy.Changed -= PrivacyChanged;
    }
}
