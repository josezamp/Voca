using System.Net;
using System.Threading.RateLimiting;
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
        AccountsPolicy = "accounts", SignInPolicy = "sign-in";

    // Límite por dirección IP, solo en memoria: no se guarda ni se registra.
    public static IServiceCollection AddVocaRateLimiting(this IServiceCollection services, ApiLimitsOptions limits)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ResolvePolicy, http => PerClient(http, limits.ResolvePerMinute));
            options.AddPolicy(ReadPolicy, http => PerClient(http, limits.ReadPerMinute));
            options.AddPolicy(AccountsPolicy, http => PerClientWrites(http, limits.AccountsPerMinute));
            options.AddPolicy(SignInPolicy, http => PerClientWrites(http, limits.SignInPerMinute));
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
        RateLimitPartition.GetFixedWindowLimiter(ClientKey(http.Connection.RemoteIpAddress), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, permits), Window = TimeSpan.FromMinutes(1), QueueLimit = 0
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

// Errores no controlados: Problem Details sin detalles internos. El registro conserva el tipo, no el cuerpo.
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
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
                logger.LogError(exception, "Error no controlado en {Path}", context.Request.Path);
                status = StatusCodes.Status500InternalServerError;
                title = "Ocurrió un error inesperado.";
                break;
        }
        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context, Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}
