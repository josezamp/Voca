using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Voca.Api.Common;
using Voca.Api.Configuration;
using Voca.Api.Features.Accounts;
using Voca.Api.Features.Catalog;
using Voca.Api.Features.Identity;
using Voca.Api.Features.Providers;
using Voca.Api.Features.Ratings;
using Voca.Api.Features.Reports;
using Voca.Api.Infrastructure.Authentication;
using Voca.Api.Infrastructure.ExternalProviders.LrcLib;
using Voca.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
var limits = builder.Configuration.GetSection(ApiLimitsOptions.Section).Get<ApiLimitsOptions>() ?? new();

// Las categorías del framework pueden volcar peticiones, tokens, consultas SQL o excepciones.
// Una regla específica por proveedor tiene prioridad sobre AddFilter. Aplicar el límite a cada regla,
// incluso al recargar la configuración, y al caso sin regla explícita.
builder.Services.Configure<LoggerFactoryOptions>(o => o.ActivityTrackingOptions = ActivityTrackingOptions.None);
builder.Services.PostConfigure<LoggerFilterOptions>(options =>
{
    options.CaptureScopes = false;
    options.Rules.Insert(0, new LoggerFilterRule(null, null, options.MinLevel, null));
    for (int i = 0; i < options.Rules.Count; i++)
    {
        var rule = options.Rules[i];
        options.Rules[i] = new LoggerFilterRule(rule.ProviderName, rule.CategoryName, rule.LogLevel,
            (provider, category, level) => level >= LogLevel.Information &&
                (category == typeof(ApiExceptionHandler).FullName || category == typeof(AccountService).FullName ||
                 category == typeof(IdentityMaintenance).FullName || category == typeof(LrcLibLyricsProvider).FullName) &&
                (rule.Filter?.Invoke(provider, category, level) ?? true));
    }
});
if (builder.Environment.IsProduction())
    builder.Logging.AddJsonConsole(o => o.IncludeScopes = false);

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = limits.MaxRequestBodyBytes);
builder.Services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = limits.MaxRequestBodyBytes);

builder.Services.Configure<CatalogOptions>(builder.Configuration.GetSection(CatalogOptions.Section));
builder.Services.Configure<LrcLibOptions>(builder.Configuration.GetSection(LrcLibOptions.Section));
builder.Services.Configure<ApiLimitsOptions>(builder.Configuration.GetSection(ApiLimitsOptions.Section));
builder.Services.Configure<RatingsOptions>(builder.Configuration.GetSection(RatingsOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);

// La cadena de conexión llega por variables de entorno, secretos de usuario o la configuración del sitio en IIS.
builder.Services.AddDbContext<VocaDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("Voca") is { Length: > 0 } connection ? connection :
    throw new InvalidOperationException("Falta la cadena de conexión ConnectionStrings:Voca."),
    sql => sql.EnableRetryOnFailure(3)));

// La caché compartida queda para las bibliotecas (OpenIddict guarda entradas sin tamaño declarado);
// las cachés propias, que crecen con datos de clientes, usan una acotada.
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<BoundedCache>();
builder.Services.AddSingleton<ProviderSearch>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<CatalogQueries>();
// Voca Ratings: valoraciones por versión y grabación, reportes y ranking de candidatas.
builder.Services.AddSingleton<RatingRanking>();
builder.Services.AddScoped<RatingService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddSingleton<LrcLibGate>();

// Voca Accounts: cuentas opcionales. El catálogo sigue siendo público y no usa nada de esto.
builder.Services.AddHttpContextAccessor();
builder.Services.AddVocaAccounts(builder.Configuration, builder.Environment);
builder.Services.AddScoped<AccountService>();
builder.Services.AddRazorPages();
// Las pantallas están en español: las letras acentuadas se escriben tal cual, no como entidades.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o => o.TextEncoderSettings =
    new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.BasicLatin,
        System.Text.Unicode.UnicodeRanges.Latin1Supplement, System.Text.Unicode.UnicodeRanges.LatinExtendedA,
        System.Text.Unicode.UnicodeRanges.GeneralPunctuation));

var lrclib = builder.Configuration.GetSection(LrcLibOptions.Section).Get<LrcLibOptions>() ?? new();
if (lrclib.Enabled)
{
    builder.Services.AddHttpClient<ILyricsProvider, LrcLibLyricsProvider>(LrcLibLyricsProvider.HttpClientName, (services, http) =>
        {
            var o = services.GetRequiredService<IOptions<LrcLibOptions>>().Value;
            http.BaseAddress = new Uri(o.BaseUrl);
            http.MaxResponseContentBufferSize = o.MaxResponseBytes;
            // Los timeouts los aplica la estrategia de resiliencia.
            http.Timeout = Timeout.InfiniteTimeSpan;
            http.DefaultRequestHeaders.UserAgent.ParseAdd(o.UserAgent);
            if (!string.IsNullOrWhiteSpace(o.Contact) &&
                System.Net.Http.Headers.ProductInfoHeaderValue.TryParse($"(+{o.Contact})", out var contact))
                http.DefaultRequestHeaders.UserAgent.Add(contact);
        })
        .RemoveAllLoggers()
        .AddResilienceHandler("lrclib", (pipeline, context) =>
        {
            var o = context.ServiceProvider.GetRequiredService<IOptions<LrcLibOptions>>().Value;
            pipeline.AddTimeout(TimeSpan.FromSeconds(o.TotalTimeoutSeconds));
            // Reintento acotado solo ante fallas transitorias del servidor. Un 429 nunca se reintenta.
            pipeline.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = Math.Max(0, o.MaxRetries), Delay = TimeSpan.FromMilliseconds(500),
                BackoffType = DelayBackoffType.Exponential, UseJitter = true, ShouldRetryAfterHeader = false,
                ShouldHandle = args => ValueTask.FromResult(args.Outcome switch
                {
                    { Exception: HttpRequestException or Polly.Timeout.TimeoutRejectedException } => true,
                    { Result.StatusCode: HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway
                        or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout } => true,
                    _ => false
                })
            });
            pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5, MinimumThroughput = 10, SamplingDuration = TimeSpan.FromSeconds(60),
                BreakDuration = TimeSpan.FromSeconds(30)
            });
            pipeline.AddTimeout(TimeSpan.FromSeconds(o.AttemptTimeoutSeconds));
        });
}

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
});
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
{
    // Sin trazas ni rutas internas; solo un identificador para correlacionar con el registro.
    c.ProblemDetails.Extensions.Remove("exception");
    c.ProblemDetails.Extensions["traceId"] = ApiExceptionHandler.ErrorId(c.HttpContext);
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddVocaRateLimiting(limits);
builder.Services.AddRequestTimeouts(o => o.DefaultPolicy = new RequestTimeoutPolicy
{
    Timeout = TimeSpan.FromSeconds(limits.RequestTimeoutSeconds), TimeoutStatusCode = StatusCodes.Status503ServiceUnavailable
});
if (limits.CorsOrigins.Length > 0)
    builder.Services.AddCors(o => o.AddPolicy(ApiSecurity.CorsPolicy, p => p.WithOrigins(limits.CorsOrigins)
        .WithMethods("GET", "POST").WithHeaders("Content-Type")));
builder.Services.AddTrustedProxies(limits.TrustedProxies);
builder.Services.AddHealthChecks().AddDbContextCheck<VocaDbContext>("database");
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Voca API";
    document.Info.Description = "Catálogo de referencias a letras sincronizadas y sus valoraciones públicas (sin cuenta), y cuentas " +
        "opcionales de Voca. Los endpoints de /accounts/me, las valoraciones personales (/ratings/me), los reportes y " +
        "/moderation requieren un access token obtenido con OpenID Connect " +
        "(Authorization Code con PKCE); el descubrimiento está en /.well-known/openid-configuration.";
    return Task.CompletedTask;
}));

var app = builder.Build();

// Antes que todo lo demás: el rate limiting y la redirección a HTTPS dependen de la IP y el esquema reales.
if (limits.TrustedProxies.Length > 0) app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseRequestBodyLimit(limits.MaxRequestBodyBytes);
if (limits.CorsOrigins.Length > 0) app.UseCors(ApiSecurity.CorsPolicy);
app.UseAccountPageHeaders();
// Una solicitud inválida a /connect/token puede terminar en OpenIddict. Aplicar antes los cupos por IP.
// Solo los cupos por cuenta necesitan esperar al contexto de validación. Cada ruta pasa por un solo limitador.
app.UseWhen(http => !ApiSecurity.HasAccountLimit(http), branch => branch.UseRateLimiter());
app.UseRequestTimeouts();
app.UseAuthentication();
app.UseWhen(ApiSecurity.HasAccountLimit, branch => branch.UseRateLimitIdentity().UseRateLimiter());
app.UseAuthorization();

app.MapOpenApi();
// Solo el estado agregado: ni nombres de servidores ni mensajes de error.
app.MapHealthChecks("/health").DisableRateLimiting();
app.MapVocaApi();
app.MapConnect();
app.MapRazorPages();

app.Run();

public partial class Program;
