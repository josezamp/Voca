using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Voca.Api.Common;
using Voca.Api.Features.Accounts;
using Voca.Api.Infrastructure.Authentication;
using static Voca.Api.Tests.Checks;

namespace Voca.Api.Tests;

// Verificar el evento que recibe el proveedor antes de que la consola lo formatee.
[ProviderAlias("LogCapture")]
internal sealed class LogCapture : ILoggerProvider
{
    public sealed record Entry(LogLevel Level, string Message, Exception? Exception, KeyValuePair<string, object?>[] Fields)
    {
        public bool IsSafe(LogLevel level, string message, params (string Key, string? Value)[] fields) =>
            Level == level && Message == message && Exception is null &&
            Fields.Length == fields.Length + 1 && Fields[^1].Key == "{OriginalFormat}" &&
            Fields.SkipLast(1).Select(f => (f.Key, f.Value?.ToString())).SequenceEqual(fields);
    }

    public ConcurrentQueue<Entry> Events { get; } = new();
    public void Register(IServiceCollection services) => services.AddSingleton<ILoggerProvider>(this);
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(this);
    public void Dispose() { }

    private sealed class CaptureLogger(LogCapture capture) : ILogger
    {
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
            throw new InvalidOperationException("Se recibió un contexto de solicitud en el proveedor de logs.");

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var fields = (IEnumerable<KeyValuePair<string, object?>>)state!;
            capture.Events.Enqueue(new(level, formatter(state, exception), exception, fields.ToArray()));
        }
    }
}

internal static class LoggingChecks
{
    public static async Task Run()
    {
        await IdentityFailure();
        var logs = new LogCapture();
        await using var api = new Api(services =>
        {
            logs.Register(services);
            services.AddScoped<AccountService>(_ => throw new InvalidOperationException("secreto-sql", new Exception("secreto-interno")));
        }, settings: new()
        {
            ["Logging:LogLevel:Default"] = "Trace",
            ["Logging:LogLevel:Voca.Api"] = "Trace",
            ["Logging:LogLevel:OpenIddict"] = "Trace",
            ["Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command"] = "Trace",
            ["Logging:LogCapture:LogLevel:Microsoft.AspNetCore"] = "Trace"
        });
        var http = api.CreateClient();
        var factory = api.Services.GetRequiredService<ILoggerFactory>();
        string[] categories = ["Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", "Microsoft.AspNetCore.Identity",
            "Microsoft.EntityFrameworkCore.Database.Command", "OpenIddict.Server", "Polly", "System.Net.Http.HttpClient.lrclib",
            "Voca.Api.SinRevisar"];
        foreach (var category in categories)
            factory.CreateLogger(category).LogCritical(new Exception("secreto-interno"), "dato {Secret}", "secreto");
        var allowed = factory.CreateLogger<ApiExceptionHandler>();
        using (allowed.BeginScope("secreto-contexto"))
            allowed.LogDebug("secreto-debug");
        Check(logs.Events.IsEmpty, "ni Trace ni reglas específicas habilitan categorías sin revisar o diagnósticos de terceros");

        http.DefaultRequestHeaders.Add(RemoteAddressFilter.Header, "203.0.113.27");
        const string incoming = "1234567890abcdef1234567890abcdef";
        http.DefaultRequestHeaders.Add("traceparent", $"00-{incoming}-1234567890abcdef-01");
        http.DefaultRequestHeaders.Add("Cookie", "session=secreto-cookie");
        http.DefaultRequestHeaders.Add("Authorization", "Bearer secreto-bearer");
        string? previous = null;
        for (int i = 0; i < 2; i++)
        {
            using var response = await http.GetAsync("/api/v1/users/secreto-perfil?token=secreto-url");
            var body = await response.Content.ReadAsStringAsync();
            var id = JsonNode.Parse(body)!["traceId"]!.GetValue<string>();
            Check(response.StatusCode == HttpStatusCode.InternalServerError && !body.Contains("secreto") &&
                Guid.TryParseExact(id, "N", out _) && id != incoming && id != previous &&
                logs.Events.TryDequeue(out var entry) && entry.IsSafe(LogLevel.Error, $"Error interno unexpected ({id})",
                    ("Failure", "unexpected"), ("TraceId", id)) &&
                logs.Events.IsEmpty, i == 0
                    ? "500 con ID local compartido con la respuesta, sin ruta, excepción, IP, cabeceras ni sesión"
                    : "repetir el mismo traceparent genera un ID de error distinto");
            previous = id;
        }

        http.DefaultRequestHeaders.Clear();
        var rejected = await Flow.Token(http, Flow.CodeGrant("secreto-codigo", Flow.Verifier()));
        Check(rejected.Status == HttpStatusCode.BadRequest && logs.Events.IsEmpty, "OpenIddict no escribe solicitudes de canje rechazadas");
        api.Lrclib.Respond = _ => Ok(Rows(new { invalid = "secreto-fila" }, new { invalid = "otra-fila" }));
        await Resolve(http, "privado0002", "secreto-otro", "secreto-artista", 185_000);
        Check(logs.Events.TryDequeue(out var skipped) && skipped.IsSafe(LogLevel.Information,
            "LRCLIB devolvió 2 registros descartados", ("Skipped", "2")) && logs.Events.IsEmpty,
            "las filas descartadas de LRCLIB solo dejan un recuento");
        api.Lrclib.Respond = _ => Ok("secreto-respuesta-invalida");
        await Resolve(http, "privado0001", "secreto-titulo", "secreto-artista", 185_000);
        Check(logs.Events.Single().IsSafe(LogLevel.Warning, "LRCLIB falló con InvalidResponse", ("Failure", "InvalidResponse")),
            "un fallo de LRCLIB solo registra su categoría, sin consulta, contenido ni excepción");
    }

    private static async Task IdentityFailure()
    {
        var logs = new LogCapture();
        await using var api = new Api(services =>
        {
            logs.Register(services);
            services.AddScoped<RoleManager<IdentityRole<Guid>>>(_ => throw new InvalidOperationException("secreto-conexion"));
        });
        Check(!api.Services.GetRequiredService<IdentitySeedState>().Ready && logs.Events.Single().IsSafe(LogLevel.Error,
            "No se pudieron registrar los roles y el cliente de escritorio"),
            "el fallo de inicialización de Identity deja un aviso sin excepción ni datos de conexión");
    }
}
