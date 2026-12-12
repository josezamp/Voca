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
    public int MaxRequestBodyBytes { get; set; } = 8 * 1024;
    public double RequestTimeoutSeconds { get; set; } = 20;
    // Vacío: ningún origen de navegador puede llamar a la API. La app de escritorio no usa CORS.
    public string[] CorsOrigins { get; set; } = [];
    // Direcciones o redes (CIDR) de los proxies que están delante de la API. Solo de ellos se acepta
    // X-Forwarded-For. Vacío: se usa la IP de la conexión y la cabecera se ignora.
    public string[] TrustedProxies { get; set; } = [];
}
