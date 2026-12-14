using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Voca.Api.Configuration;

namespace Voca.Api.Common;

public static class ApiSecurity
{
    public const string ResolvePolicy = "resolve", ReadPolicy = "read", CorsPolicy = "voca",
        AccountsPolicy = "accounts", SignInPolicy = "sign-in", RatingsPolicy = "ratings", ReportsPolicy = "reports",
        RefreshPolicy = "version-refresh";
    private const string RateLimitUser = "voca.rate-limit-user";

    // Límite por dirección IP, o por cuenta en las escrituras de Voca Ratings. Solo en memoria: no se guarda ni se registra.
    public static IServiceCollection AddVocaRateLimiting(this IServiceCollection services, ApiLimitsOptions limits)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ResolvePolicy, http => PerClient(http, limits.ResolvePerMinute));
            options.AddPolicy(ReadPolicy, http => PerClient(http, limits.ReadPerMinute));
            options.AddPolicy(AccountsPolicy, http => PerClientWrites(http, limits.AccountsPerMinute));
            options.AddPolicy(SignInPolicy, http => PerClientWrites(http, limits.SignInPerMinute));
            options.AddPolicy(RatingsPolicy, http => PerUser(http, limits.RatingWritesPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(ReportsPolicy, http => PerUser(http, limits.ReportsPerHour, TimeSpan.FromHours(1)));
            options.AddPolicy(RefreshPolicy, http => PerUser(http, limits.VersionRefreshPerHour, TimeSpan.FromHours(1)));
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString();
                await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests,
                    "Demasiadas solicitudes. Esperá un momento antes de reintentar.");
            };
        });
        return services;
    }

    // Solo los proxies configurados pueden informar la IP del cliente. Aceptar X-Forwarded-For de cualquiera
    // permitiría evadir el límite falsificando la cabecera.
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, string[] proxies) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
            foreach (var proxy in proxies)
            {
                if (proxy.Contains('/')) options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxy.Trim()));
                else options.KnownProxies.Add(IPAddress.Parse(proxy.Trim()));
            }
        });

    private static RateLimitPartition<string> PerClient(HttpContext http, int permits) =>
        Window(ClientKey(http.Connection.RemoteIpAddress), permits, TimeSpan.FromMinutes(1));

    // Por cuenta: cambiar de red no renueva el cupo y quienes comparten una IP no se lo quitan entre sí.
    // Sin un token válido (ver UseRateLimitIdentity) el cupo es el de la dirección IP.
    private static RateLimitPartition<string> PerUser(HttpContext http, int permits, TimeSpan window) =>
        Window(http.Items[RateLimitUser] is string user ? "cuenta:" + user : ClientKey(http.Connection.RemoteIpAddress), permits, window);

    private static RateLimitPartition<string> Window(string key, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permits), Window = window, QueueLimit = 0
        });

    public static bool HasAccountLimit(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName is RatingsPolicy or ReportsPolicy or RefreshPolicy;

    // Solo en la rama con cupos por cuenta, después de UseAuthentication. La autorización posterior
    // reutiliza la validación del bearer. Ni una cookie ni un token inválido identifican la partición.
    public static IApplicationBuilder UseRateLimitIdentity(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var result = await context.AuthenticateAsync(OpenIddict.Validation.AspNetCore.OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (result.Succeeded && result.Principal.FindFirst(OpenIddict.Abstractions.OpenIddictConstants.Claims.Subject)?.Value is { Length: > 0 } subject)
            context.Items[RateLimitUser] = subject;
        await next(context);
    });

    // Formularios de cuentas: mostrar la pantalla no consume el límite; enviarla, sí.
    private static RateLimitPartition<string> PerClientWrites(HttpContext http, int permits) =>
        HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method)
            ? RateLimitPartition.GetNoLimiter("lectura") : PerClient(http, permits);

    // Pantallas de acceso y endpoints de OpenID Connect: sin caché, sin marcos, sin scripts y sin enviar la
    // dirección (que puede llevar un enlace de un solo uso) a otros sitios.
    public static IApplicationBuilder UseAccountPageHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/account") || context.Request.Path.StartsWithSegments("/connect"))
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers["Referrer-Policy"] = "no-referrer";
            headers.XContentTypeOptions = "nosniff";
            headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'";
        }
        return next(context);
    });

    // IPv6 se agrupa por /64, que suele corresponder a un mismo hogar o dispositivo.
    private static string ClientKey(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString();
    }

    // Rechaza cuerpos grandes antes de leerlos. En IIS y Kestrel también se fija el límite del servidor.
    public static IApplicationBuilder UseRequestBodyLimit(this IApplicationBuilder app, long maxBytes) => app.Use(async (context, next) =>
    {
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
            feature.MaxRequestBodySize = maxBytes;
        if (context.Request.ContentLength > maxBytes)
        {
            await WriteProblemAsync(context, StatusCodes.Status413PayloadTooLarge, "La solicitud es demasiado grande.");
            return;
        }
        await next(context);
    });

    public static async Task WriteProblemAsync(HttpContext context, int status, string title)
    {
        context.Response.StatusCode = status;
        var problems = context.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context, ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}

// Errores no controlados: Problem Details sin detalles internos. Un ID aleatorio por solicitud, independiente de la conexión y las cabeceras.
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly object ErrorIdKey = new();

    internal static string ErrorId(HttpContext context)
    {
        if (context.Items[ErrorIdKey] is string id) return id;
        var fresh = Guid.NewGuid().ToString("N");
        context.Items[ErrorIdKey] = fresh;
        return fresh;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        int status;
        string title;
        switch (exception)
        {
            case BadHttpRequestException bad:
                status = bad.StatusCode;
                title = status == StatusCodes.Status413PayloadTooLarge ? "La solicitud es demasiado grande." : "Solicitud malformada.";
                break;
            case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                // El cliente se fue: no hay a quién responder.
                return true;
            case OperationCanceledException:
                status = StatusCodes.Status503ServiceUnavailable;
                title = "La operación tardó demasiado.";
                break;
            default:
                // Nunca pasar la excepción al proveedor. Hasta el mensaje interno puede incluir SQL o una URL.
                var failure = exception switch
                {
                    System.Data.Common.DbException or Microsoft.EntityFrameworkCore.DbUpdateException => "database",
                    HttpRequestException => "http",
                    _ => "unexpected"
                };
                logger.LogError("Error interno {Failure} ({TraceId})", failure, ErrorId(context));
                status = StatusCodes.Status500InternalServerError;
                title = "Ocurrió un error inesperado.";
                break;
        }
        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}
