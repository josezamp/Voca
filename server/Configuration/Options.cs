using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Configuration;

public sealed class CatalogOptions
{
    public const string Section = "Catalog";
    // Cada cuánto se vuelve a consultar a los proveedores una pista que ya tiene candidatas.
    public int RefreshAfterDays { get; set; } = 14;
    // LRCLIB incorpora pistas en segundo plano: una búsqueda sin resultados se reintenta antes.
    public int EmptyRetryAfterHours { get; set; } = 24;
    // Resultados recientes por título y artista, compartidos entre videos de la misma canción.
    public int SearchCacheMinutes { get; set; } = 30;
    public int MaxCandidatesPerProvider { get; set; } = 10;
    // Espera mínima entre dos actualizaciones pedidas a mano para la misma pista.
    public int ManualRefreshMinutes { get; set; } = 60;
}

public sealed class RatingsOptions
{
    public const string Section = "Ratings";
    // Promedio bayesiano: score = (n × R + m × C) / (n + m). C es PriorMean y m es PriorWeight.
    public double PriorMean { get; set; } = 3.5;
    public double PriorWeight { get; set; } = 5;
    public int MinimumRecommendationVotes { get; set; } = 5;
    public double MinimumRecommendationAverage { get; set; } = 4.0;
    // Una candidata sin verificar solo se recomienda si su duración queda a esta distancia de la grabación.
    public int MaxRecommendationDurationDifferenceMs { get; set; } = 2000;
}

public sealed class LrcLibOptions
{
    public const string Section = "Providers:LrcLib";
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "https://lrclib.net/api/";
    public string UserAgent { get; set; } = "Voca.Api/0.1.0";
    // URL o correo de contacto que LRCLIB pide incluir en el User-Agent. Se define por ambiente.
    public string? Contact { get; set; }
    // Presupuesto global de llamadas salientes, por debajo del límite aproximado que publica LRCLIB.
    public int OutboundRequestsPerMinute { get; set; } = 60;
    public int MaxConcurrentRequests { get; set; } = 2;
    public double AttemptTimeoutSeconds { get; set; } = 5;
    public double TotalTimeoutSeconds { get; set; } = 12;
    public int MaxRetries { get; set; } = 1;
    public int MaxResponseBytes { get; set; } = 4 * 1024 * 1024;
    // Espera mínima cuando LRCLIB responde 429 sin Retry-After.
    public int DefaultBackoffSeconds { get; set; } = 60;
}

public sealed class ApiLimitsOptions
{
    public const string Section = "ApiLimits";
    public int ResolvePerMinute { get; set; } = 30;
    public int ReadPerMinute { get; set; } = 120;
    // Registro, reenvío de confirmación y recuperación de contraseña: cada uno puede enviar un correo.
    public int AccountsPerMinute { get; set; } = 6;
    // Intentos de acceso, canje y renovación de tokens.
    public int SignInPerMinute { get; set; } = 20;
    // Crear, cambiar o quitar una valoración: por cuenta.
    public int RatingWritesPerMinute { get; set; } = 30;
    // Reportes y actualizaciones de versión pedidas a mano: por cuenta.
    public int ReportsPerHour { get; set; } = 10;
    public int VersionRefreshPerHour { get; set; } = 10;
    public int MaxRequestBodyBytes { get; set; } = 8 * 1024;
    public double RequestTimeoutSeconds { get; set; } = 20;
    // Vacío: ningún origen de navegador puede llamar a la API. La app de escritorio no usa CORS.
    public string[] CorsOrigins { get; set; } = [];
    // Direcciones o redes (CIDR) de los proxies que están delante de la API. Solo de ellos se acepta
    // X-Forwarded-For. Vacío: se usa la IP de la conexión y la cabecera se ignora.
    public string[] TrustedProxies { get; set; } = [];
}

public sealed class AccountOptions
{
    public const string Section = "Accounts";
    // URL pública de la API, sin barra final. Es el emisor de los tokens y la base de los enlaces de los correos.
    // Vacío: se usa la dirección de cada solicitud (AllowedHosts la restringe en producción).
    public string? PublicUrl { get; set; }
    // Habilitar altas y declarar documentos vigentes son decisiones independientes.
    public bool RegistrationEnabled { get; set; }
    public string? TermsUrl { get; set; }
    public string? PrivacyUrl { get; set; }
    public string? TermsVersion { get; set; }
    public int AccessTokenMinutes { get; set; } = 15;
    // Inactividad máxima: cada renovación entrega un refresh token nuevo con este plazo.
    public int RefreshTokenDays { get; set; } = 30;
    // Duración máxima de una sesión desde el inicio, aunque se renueve a diario.
    public int MaxSessionDays { get; set; } = 90;
    public int AuthorizationCodeMinutes { get; set; } = 5;
    public int EmailConfirmationHours { get; set; } = 24;
    public int PasswordResetMinutes { get; set; } = 30;
    // Margen para repetir una renovación cuya respuesta se perdió. Pasado ese plazo, reutilizar un refresh
    // token ya canjeado revoca la sesión completa.
    public int RefreshReuseLeewaySeconds { get; set; } = 30;
    public int LockoutAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    // Espera mínima entre dos correos del mismo tipo a la misma cuenta.
    public int EmailCooldownSeconds { get; set; } = 60;
    // Minutos que dura la sesión del navegador entre la pantalla de acceso y la emisión del código.
    public int SignInCookieMinutes { get; set; } = 10;
    // Certificados de firma y cifrado de tokens (huella digital, almacén Personal). Obligatorios en producción.
    public string? SigningCertificateThumbprint { get; set; }
    public string? EncryptionCertificateThumbprint { get; set; }
    // Carpeta para las claves de Data Protection. Vacío: ubicación predeterminada de ASP.NET Core.
    public string? KeysPath { get; set; }
    // Días que se conservan los tokens y sesiones vencidos o revocados antes de borrarlos.
    public int PruneAfterDays { get; set; } = 14;

    public bool HasTerms => TermsVersion is { Length: > 0 and <= FieldLimits.Enum } version &&
        char.IsAsciiLetterOrDigit(version[0]) && version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+') &&
        IsDocument(TermsUrl, out var terms) && IsDocument(PrivacyUrl, out var privacy) && terms != privacy;

    private static bool IsDocument(string? value, out Uri? uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.IsWellFormedOriginalString() &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0 && uri.UserInfo.Length == 0;
}

public sealed class EmailOptions
{
    public const string Section = "Email";
    // None: no se envía correo y el registro queda cerrado. Pickup: escribe cada mensaje en una carpeta local,
    // solo en Development. El proveedor real (Conecta) se agrega cuando exista su contrato.
    public string Provider { get; set; } = "None";
    public string? ServiceUrl { get; set; }
    public string? ApiKey { get; set; }
    public string? FromAddress { get; set; }
    public string FromName { get; set; } = "Voca";
    public string? PickupDirectory { get; set; }
}
