using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
using Voca.Api.Infrastructure.ExternalProviders.LrcLib;
using Voca.Api.Infrastructure.Persistence;
using Voca.Shared;

namespace Voca.Api.Tests;

// Pruebas de Voca Cloud con SQLite temporal y un LRCLIB simulado: no dependen de la red ni de SQL Server.
// Con VOCA_TEST_SQLSERVER (una cadena de conexión sin base, por ejemplo a LocalDB) las mismas pruebas corren
// sobre SQL Server: cada caso crea una base temporal, le aplica las migraciones reales y la borra al terminar.
internal static class Checks
{
    private const string Uno = "[00:00.00]Uno\n[00:01.00]Dos";

    public static async Task<int> Main()
    {
        try
        {
            Console.WriteLine(Api.SqlServer is null ? "Base de datos: SQLite temporal" : "Base de datos: SQL Server con migraciones");
            await LoggingChecks.Run();
            await Registration();
            await SearchFallback();
            await MetadataConflicts();
            await TrustedProxies();
            await Concurrency();
            await VersionChanges();
            await UnverifiableVersions();
            await ProviderFailures();
            await Validation();
            await Throttling();
            await AccountChecks.Run();
            await RatingChecks.Run();
            Console.WriteLine("Todas las pruebas de Voca.Api pasaron.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    // LRCLIB exige que el artista coincida con el suyo: si la consulta literal queda vacía se prueban variantes.
    private static async Task SearchFallback()
    {
        await using var api = new Api();
        api.Lrclib.Respond = call =>
        {
            var query = Uri.UnescapeDataString(call.Request.RequestUri!.Query);
            return query.EndsWith("artist_name=Banda") && !query.Contains("(Video")
                ? Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno))) : Ok(Rows());
        };
        var http = api.CreateClient();

        var guests = await Resolve(http, "invitados01", "Tema", "Banda, Invitada y Otros", 185_000);
        Check(guests["candidates"]!.AsArray().Single()!["externalId"]!.GetValue<string>() == "2" && api.Lrclib.Requests.Count == 2 &&
            Uri.UnescapeDataString(api.Lrclib.Requests[0].Query).EndsWith("artist_name=Banda, Invitada y Otros"),
            "sin resultados con los invitados se reintenta con el artista principal");

        var extras = await Resolve(http, "agregados01", "Tema (Video oficial)", "Banda & Invitada", 185_000);
        Check(extras["candidates"]!.AsArray().Count == 1 && api.Lrclib.Requests.Count == 4 &&
            Uri.UnescapeDataString(api.Lrclib.Requests[3].Query).EndsWith("track_name=Tema (Video oficial)&artist_name=Banda"),
            "también se prueba el título sin agregados, que aquí responde la caché de la búsqueda anterior");

        var none = await Resolve(http, "sinletras01", "Otro", "Nadie", 185_000);
        Check(none["candidates"]!.AsArray().Count == 0 && none["lyricsLookup"]!.GetValue<string>() == "fresh" &&
            api.Lrclib.Requests.Count == 5, "sin variantes distintas no se repite la consulta");
    }

    private static async Task Registration()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(
            Row(1, "Tema", "Banda", "En vivo", 301, synced: "[00:00.00]Vivo"),
            Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno),
            Row(3, "Tema", "Banda", "Texto", 185, plain: "Uno\nDos"),
            Row(4, "Tema", "Banda", "Instrumental", 185, instrumental: true),
            Row(5, "Tema", "Banda", "Vacío", 185)));
        var http = api.CreateClient();

        var first = await Resolve(http, "abcdefghijk", "Tema", "Banda", 185_000);
        var candidates = first["candidates"]!.AsArray();
        Check(first["lyricsLookup"]!.GetValue<string>() == "fresh" && candidates.Count == 3 &&
            candidates[0]!["externalId"]!.GetValue<string>() == "2" && candidates[1]!["externalId"]!.GetValue<string>() == "1" &&
            candidates[2]!["format"]!.GetValue<string>() == "plainText" && !candidates[2]!["isSynchronized"]!.GetValue<bool>(),
            "registro inicial con candidatas ordenadas, sin instrumentales ni registros vacíos");
        Check(api.Lrclib.Requests.Single().Query.Contains("track_name=Tema&artist_name=Banda"), "consulta única a LRCLIB por título y artista");
        var trackId = first["track"]!["id"]!.GetValue<string>();

        var again = await Resolve(http, "abcdefghijk", "  TEMA ", "Bánda", 1);
        Check(again["track"]!["id"]!.GetValue<string>() == trackId && again["lyricsLookup"]!.GetValue<string>() == "cached" &&
            again["track"]!["title"]!.GetValue<string>() == "Tema" && again["track"]!["durationMs"]!.GetValue<int>() == 185_000 &&
            again["candidates"]!.AsArray().Count == 3 && api.Lrclib.Requests.Count == 1 &&
            await api.Count<Track>() == 1 && await api.Count<TrackSource>() == 1 && await api.Count<TrackLyrics>() == 3,
            "resolver el mismo video no duplica ni modifica datos ni consulta otra vez");

        var other = await Resolve(http, "ABCDEFGHIJK", "Tema", "Banda", 301_000);
        Check(other["track"]!["id"]!.GetValue<string>() != trackId && await api.Count<Track>() == 2 &&
            await api.Count<Lyrics>() == 3 && await api.Count<TrackLyrics>() == 6 && api.Lrclib.Requests.Count == 1 &&
            other["candidates"]![0]!["externalId"]!.GetValue<string>() == "1",
            "mismo título y artista en otro video es otra grabación; reutiliza letras y la búsqueda reciente");

        var links = await http.GetFromJsonAsync<JsonObject>($"/api/v1/tracks/{trackId}/lyrics");
        var top = links!["candidates"]![0]!;
        Check(top["association"]!["status"]!.GetValue<string>() == "automaticMatch" &&
            top["association"]!["matchMethod"]!.GetValue<string>() == "title-artist-search" &&
            top["association"]!["durationDifferenceMs"]!.GetValue<int>() == 0 && top["versionNumber"]!.GetValue<int>() == 1,
            "asociación automática con la versión observada");

        var lyricsId = top["lyricsId"]!.GetValue<string>();
        var raw = await http.GetStringAsync($"/api/v1/lyrics/{lyricsId}");
        var lyrics = JsonNode.Parse(raw)!;
        var version = lyrics["versions"]!.AsArray().Single()!;
        Check(lyrics["provider"]!.GetValue<string>() == "lrclib" && lyrics["sourceType"]!.GetValue<string>() == "external" &&
            version["revisionStatus"]!.GetValue<string>() == "contentHashed" && version["format"]!.GetValue<string>() == "lrc" &&
            version["contentHash"]!.GetValue<string>() == ContentHash.Compute(Uno),
            "versión identificada por el hash del contenido");
        Check(!raw.Contains("Uno") && !(await http.GetStringAsync($"/api/v1/tracks/{trackId}/lyrics")).Contains("Dos"),
            "la API no devuelve el texto de letras externas");
        Check(!await api.Any(db => db.Model.GetEntityTypes().SelectMany(e => e.GetProperties())
            .Any(p => p.Name.Contains("Content") && p.Name != nameof(LyricsVersion.ContentHash))),
            "el modelo no tiene columnas para el contenido de las letras");

        Check((await http.GetAsync($"/api/v1/tracks/{Guid.NewGuid()}/lyrics")).StatusCode == HttpStatusCode.NotFound &&
            (await http.GetAsync($"/api/v1/lyrics/{Guid.NewGuid()}")).StatusCode == HttpStatusCode.NotFound,
            "404 para pistas y letras inexistentes");
        var health = await http.GetAsync("/health");
        Check(health.IsSuccessStatusCode && await health.Content.ReadAsStringAsync() == "Healthy", "health check sin detalles internos");
        var openApi = await http.GetStringAsync("/openapi/v1.json");
        Check(openApi.Contains("/api/v1/catalog/resolve") && openApi.Contains("/api/v1/tracks/{trackId}/lyrics") &&
            openApi.Contains("/api/v1/lyrics/{lyricsId}"), "documento OpenAPI con los endpoints v1");
    }

    // El primer cliente fija el título y el artista de un video. Quien llega con otros no recibe sus candidatas.
    private static async Task MetadataConflicts()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Otra cosa", "Impostor", "Estudio", 185, synced: Uno)));
        var http = api.CreateClient();
        var planted = await Resolve(http, "poisoned001", "Otra cosa", "Impostor", 185_000);
        var real = await Resolve(http, "poisoned001", "Tema real", "Banda", 185_000);
        Check(planted["candidates"]!.AsArray().Count == 1 && real["lyricsLookup"]!.GetValue<string>() == "metadataMismatch" &&
            real["candidates"]!.AsArray().Count == 0 && real["track"]!["title"]!.GetValue<string>() == "Otra cosa" &&
            api.Lrclib.Requests.Count == 1 && await api.Count<Track>() == 1 && await api.Count<TrackLyrics>() == 1,
            "metadatos distintos a los registrados: sin candidatas, sin cambios y sin consultas externas");
        await Resolve(http, "poisoned001", "Otra cosa", "Otro artista", null);
        Check(await api.Any(db => db.Tracks.Single().MetadataConflictCount == 2), "cada conflicto queda contado en la pista");
        var same = await Resolve(http, "poisoned001", "otra  COSA!", "", null);
        Check(same["lyricsLookup"]!.GetValue<string>() == "cached" && same["candidates"]!.AsArray().Count == 1 &&
            await api.Any(db => db.Tracks.Single().MetadataConflictCount == 2),
            "mayúsculas, signos o un artista vacío no cuentan como conflicto");
    }

    // X-Forwarded-For solo vale cuando la conexión viene de un proxy configurado.
    private static async Task TrustedProxies()
    {
        await using var api = new Api(settings: new() { ["ApiLimits:ResolvePerMinute"] = "2", ["ApiLimits:TrustedProxies:0"] = "10.0.0.1" });
        api.Lrclib.Respond = _ => Ok("[]");
        var http = api.CreateClient();
        int n = 0;
        async Task<HttpStatusCode> From(string connection, string forwarded)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/catalog/resolve")
            {
                Content = JsonContent.Create(new { provider = "youtube", externalId = $"proxy{n++:000000}", title = "Tema" })
            };
            request.Headers.Add(RemoteAddressFilter.Header, connection);
            request.Headers.Add("X-Forwarded-For", forwarded);
            return (await http.SendAsync(request)).StatusCode;
        }
        var viaProxy = new[] { await From("10.0.0.1", "203.0.113.5"), await From("10.0.0.1", "203.0.113.5"), await From("10.0.0.1", "203.0.113.5") };
        Check(viaProxy is [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests] &&
            await From("10.0.0.1", "203.0.113.6") == HttpStatusCode.OK,
            "detrás de un proxy de confianza el límite se aplica a la IP real de cada cliente");
        var direct = new[] { await From("198.51.100.9", "203.0.113.7"), await From("198.51.100.9", "203.0.113.8"), await From("198.51.100.9", "203.0.113.9") };
        Check(direct is [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests],
            "un cliente directo no evade el límite falsificando X-Forwarded-For");
    }

    private static async Task Concurrency()
    {
        await using var api = new Api();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        api.Lrclib.Respond = async _ =>
        {
            await release.Task;
            return await Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno), Row(6, "Tema", "Banda", "Otro", 190, synced: "[00:00.00]x")));
        };
        var http = api.CreateClient();
        var calls = Enumerable.Range(0, 8).Select(_ => Resolve(http, "concurrent1", "Tema", "Banda", 185_000)).ToArray();
        await Task.Delay(300);
        release.SetResult();
        var results = await Task.WhenAll(calls);
        Check(results.Select(r => r["track"]!["id"]!.GetValue<string>()).Distinct().Count() == 1 &&
            await api.Count<Track>() == 1 && await api.Count<TrackSource>() == 1 && await api.Count<Lyrics>() == 2 &&
            await api.Count<LyricsVersion>() == 2 && await api.Count<TrackLyrics>() == 2 && api.Lrclib.Requests.Count == 1,
            "resoluciones concurrentes del mismo video: una pista, sin duplicados y una sola consulta externa");
    }

    private static async Task VersionChanges()
    {
        await using (var ties = new Api())
        {
            long[] order = [9, 3, 7, 1, 8, 2, 6, 4];
            ties.Lrclib.Respond = _ => Ok(Rows(order.Select(id => Row(id, "Tema", "Banda", "Disco " + id, 185, synced: "[00:00.00]Letra " + id)).ToArray()));
            var client = ties.CreateClient();
            string[] Ids(JsonObject response) => response["candidates"]!.AsArray().Select(c => c!["externalId"]!.GetValue<string>()).ToArray();
            var fresh = Ids(await Resolve(client, "empates0001", "Tema", "Banda", 185_000));
            var cached = Ids(await Resolve(client, "empates0001", "Tema", "Banda", 185_000));
            var expected = order.Select(id => id.ToString()).ToArray();
            Check(fresh.SequenceEqual(expected) && cached.SequenceEqual(expected),
                "las candidatas empatadas conservan el orden del proveedor en cada consulta");
        }
        await using var api = new Api();
        string content = Uno;
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: content),
            Row(7, "Tema", "Banda", "Fijo", 185, synced: "[00:00.00]Fijo")));
        var http = api.CreateClient();
        var first = await Resolve(http, "versions001", "Tema", "Banda", 185_000);
        var lyricsId = first["candidates"]![0]!["lyricsId"]!.GetValue<string>();
        var firstVersion = first["candidates"]![0]!["versionId"]!.GetValue<string>();

        content = "[00:00.00]Uno corregido\n[00:01.50]Dos";
        api.Time.Advance(TimeSpan.FromDays(15));
        var second = await Resolve(http, "versions001", "Tema", "Banda", 185_000);
        var versions = (await http.GetFromJsonAsync<JsonObject>($"/api/v1/lyrics/{lyricsId}"))!["versions"]!.AsArray();
        Check(second["lyricsLookup"]!.GetValue<string>() == "fresh" && api.Lrclib.Requests.Count == 2 && versions.Count == 2 &&
            versions[0]!["id"]!.GetValue<string>() == firstVersion && versions[0]!["contentHash"]!.GetValue<string>() == ContentHash.Compute(Uno) &&
            versions[1]!["versionNumber"]!.GetValue<int>() == 2 &&
            second["candidates"]![0]!["versionId"]!.GetValue<string>() == versions[1]!["id"]!.GetValue<string>(),
            "un cambio verificable crea la versión 2 y conserva la 1 con su identificador");
        Check(await api.Count<LyricsVersion>() == 3, "sin cambios de contenido no se crean versiones");

        content = Uno;
        api.Time.Advance(TimeSpan.FromDays(15));
        await Resolve(http, "versions001", "Tema", "Banda", 185_000);
        Check(await api.Count<LyricsVersion>() == 3, "volver a un contenido conocido reutiliza su versión");
    }

    private static async Task UnverifiableVersions()
    {
        await using var api = new Api(services => services.AddSingleton<ILyricsProvider>(new OpaqueProvider()));
        api.Lrclib.Respond = _ => Ok("[]");
        var http = api.CreateClient();
        var first = await Resolve(http, "opaque00001", "Tema", "Banda", null);
        api.Time.Advance(TimeSpan.FromDays(15));
        await Resolve(http, "opaque00001", "Tema", "Banda", null);
        var candidate = first["candidates"]!.AsArray().Single()!;
        var versions = (await http.GetFromJsonAsync<JsonObject>($"/api/v1/lyrics/{candidate["lyricsId"]}"))!["versions"]!.AsArray();
        Check(candidate["provider"]!.GetValue<string>() == "opaque" && candidate["revisionStatus"]!.GetValue<string>() == "unverified" &&
            versions.Count == 1 && versions[0]!["contentHash"] is null,
            "sin contenido verificable se registra una sola versión no verificada");
    }

    private static async Task ProviderFailures()
    {
        await using (var api = new Api())
        {
            api.Lrclib.Respond = _ => Ok("[]");
            var http = api.CreateClient();
            var empty = await Resolve(http, "empty000001", "Sin letra", "Nadie", null);
            var cached = await Resolve(http, "empty000001", "Sin letra", "Nadie", null);
            api.Time.Advance(TimeSpan.FromHours(25));
            var retried = await Resolve(http, "empty000001", "Sin letra", "Nadie", null);
            Check(empty["lyricsLookup"]!.GetValue<string>() == "fresh" && empty["candidates"]!.AsArray().Count == 0 &&
                cached["lyricsLookup"]!.GetValue<string>() == "cached" && retried["lyricsLookup"]!.GetValue<string>() == "fresh",
                "LRCLIB sin resultados: se recuerda un día y luego se reintenta");

            api.Lrclib.Respond = _ => Ok("{\"error\":\"no es una lista\"}");
            var invalid = await Resolve(http, "invalid0001", "Otra", "Banda", null);
            api.Lrclib.Respond = _ => Ok("<html>caído</html>");
            var garbage = await Resolve(http, "invalid0002", "Otra más", "Banda", null);
            Check(invalid["lyricsLookup"]!.GetValue<string>() == "unavailable" && garbage["lyricsLookup"]!.GetValue<string>() == "unavailable" &&
                invalid["candidates"]!.AsArray().Count == 0, "respuestas externas inválidas no rompen la resolución");

            api.Lrclib.Respond = _ => Ok("[{\"id\":-3,\"syncedLyrics\":\"[00:00]x\"},{\"id\":\"9\"},{\"id\":8,\"duration\":-5,\"syncedLyrics\":\"[00:00]x\"}," +
                "{\"id\":10,\"trackName\":\"" + new string('x', 400) + "\",\"syncedLyrics\":\"[00:00]x\"}," +
                "{\"id\":11,\"trackName\":\"Válida\",\"duration\":180.4,\"syncedLyrics\":\"[00:00]x\"}]");
            var partial = await Resolve(http, "partial0001", "Parcial", "Banda", null);
            Check(partial["candidates"]!.AsArray().Single()!["externalId"]!.GetValue<string>() == "11" &&
                partial["candidates"]![0]!["durationMs"]!.GetValue<int>() == 180_400, "se descartan registros con campos inválidos");
        }

        await using (var api = new Api())
        {
            api.Lrclib.Respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var http = api.CreateClient();
            var down = await Resolve(http, "down0000001", "Tema", "Banda", null);
            Check(down["lyricsLookup"]!.GetValue<string>() == "unavailable" && api.Lrclib.Requests.Count == 2,
                "LRCLIB no disponible: un único reintento y respuesta sin candidatas");
            api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
            var recovered = await Resolve(http, "down0000001", "Tema", "Banda", null);
            Check(recovered["lyricsLookup"]!.GetValue<string>() == "fresh" && recovered["candidates"]!.AsArray().Count == 1,
                "tras una falla la pista no queda marcada como consultada");
        }

        await using (var api = new Api(settings: new()
        {
            ["Providers:LrcLib:AttemptTimeoutSeconds"] = "0.2", ["Providers:LrcLib:TotalTimeoutSeconds"] = "0.6"
        }))
        {
            api.Lrclib.Respond = async request =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10), request.Token);
                return await Ok("[]");
            };
            var http = api.CreateClient();
            var started = DateTime.UtcNow;
            var slow = await Resolve(http, "timeout0001", "Lento", "Banda", null);
            Check(slow["lyricsLookup"]!.GetValue<string>() == "unavailable" && DateTime.UtcNow - started < TimeSpan.FromSeconds(5),
                "timeout del proveedor acotado y sin bloquear la respuesta");
        }

        await using (var api = new Api())
        {
            api.Lrclib.Respond = _ =>
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new(TimeSpan.FromSeconds(120));
                return Task.FromResult(limited);
            };
            var http = api.CreateClient();
            var first = await Resolve(http, "limited0001", "Tema", "Banda", null);
            var second = await Resolve(http, "limited0002", "Otro", "Banda", null);
            Check(first["lyricsLookup"]!.GetValue<string>() == "deferred" && second["lyricsLookup"]!.GetValue<string>() == "deferred" &&
                api.Lrclib.Requests.Count == 1, "un 429 de LRCLIB no se reintenta y pausa las consultas siguientes");
        }
    }

    private static async Task Validation()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok("[]");
        var http = api.CreateClient();
        async Task<(HttpStatusCode, JsonObject?)> Post(string json)
        {
            var response = await http.PostAsync("/api/v1/catalog/resolve", new StringContent(json, Encoding.UTF8, "application/json"));
            var text = await response.Content.ReadAsStringAsync();
            Check(response.Content.Headers.ContentType?.MediaType == "application/problem+json", "error como Problem Details: " + json[..Math.Min(40, json.Length)]);
            return (response.StatusCode, JsonNode.Parse(text) as JsonObject);
        }
        var (status, body) = await Post("{\"provider\":\"youtube\",");
        Check(status == HttpStatusCode.BadRequest && body!["title"]!.GetValue<string>() == "Solicitud malformada." &&
            !body.ToJsonString().Contains("at Microsoft"), "JSON malformado sin detalles internos");
        (status, body) = await Post("{\"provider\":\"youtube\",\"externalId\":\"../../etc/x\",\"title\":\"\"}");
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["externalId"] is not null && body["errors"]!["title"] is not null,
            "identificador y título inválidos");
        (status, body) = await Post("{\"provider\":\"spotify\",\"externalId\":\"abcdefghijk\",\"title\":\"x\"}");
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["provider"] is not null, "proveedor no admitido");
        (status, body) = await Post($"{{\"provider\":\"youtube\",\"externalId\":\"abcdefghijk\",\"title\":\"{new string('a', 301)}\",\"durationMs\":-1}}");
        Check(status == HttpStatusCode.BadRequest && body!["errors"]!["title"] is not null && body["errors"]!["durationMs"] is not null,
            "límites de longitud y duración");
        (status, _) = await Post($"{{\"provider\":\"youtube\",\"externalId\":\"abcdefghijk\",\"title\":\"x\",\"album\":\"{new string('a', 9000)}\"}}");
        Check(status == HttpStatusCode.RequestEntityTooLarge, "cuerpo demasiado grande");
        (status, _) = await Post("[1,2,3]");
        Check(status == HttpStatusCode.BadRequest && api.Lrclib.Requests.Count == 0 && await api.Count<Track>() == 0,
            "las solicitudes inválidas no registran nada ni consultan a LRCLIB");
        var clean = await Resolve(http, "abcdefghijk", "  Tema\u0000 con\tcontrol  ", "  Banda ", null);
        Check(clean["track"]!["title"]!.GetValue<string>() == "Tema con control" &&
            clean["track"]!["artist"]!.GetValue<string>() == "Banda", "los textos del cliente se limpian");
    }

    private static async Task Throttling()
    {
        await using (var api = new Api(settings: new() { ["ApiLimits:ResolvePerMinute"] = "3" }))
        {
            api.Lrclib.Respond = _ => Ok("[]");
            var http = api.CreateClient();
            for (int i = 0; i < 3; i++) await Resolve(http, $"ratelimit0{i}", "Tema", "Banda", null);
            var rejected = await http.PostAsJsonAsync("/api/v1/catalog/resolve",
                new { provider = "youtube", externalId = "ratelimit09", title = "Tema" });
            Check(rejected.StatusCode == HttpStatusCode.TooManyRequests &&
                rejected.Content.Headers.ContentType?.MediaType == "application/problem+json" && await api.Count<Track>() == 3,
                "rate limiting por cliente en la resolución");
            Check((await http.GetAsync("/health")).IsSuccessStatusCode, "el health check no consume el límite");
        }

        await using (var api = new Api(settings: new() { ["Providers:LrcLib:OutboundRequestsPerMinute"] = "2" }))
        {
            api.Lrclib.Respond = _ => Ok("[]");
            var http = api.CreateClient();
            var lookups = new List<string>();
            for (int i = 0; i < 5; i++)
                lookups.Add((await Resolve(http, $"flood00000{i}", $"Canción {i}", "Banda", null))["lyricsLookup"]!.GetValue<string>());
            Check(api.Lrclib.Requests.Count == 2 && lookups.Count(l => l == "deferred") == 3,
                "presupuesto global de llamadas a LRCLIB frente a consultas masivas");
        }
    }

    internal static async Task<JsonObject> Resolve(HttpClient http, string id, string title, string artist, int? durationMs)
    {
        var response = await http.PostAsJsonAsync("/api/v1/catalog/resolve",
            new { provider = "youtube", externalId = id, title, artist, durationMs });
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"resolve {id}: {(int)response.StatusCode} {text}");
        return JsonNode.Parse(text)!.AsObject();
    }

    internal static object Row(long id, string title, string artist, string album, double duration, string? synced = null,
        string? plain = null, bool instrumental = false) => new
    {
        id, trackName = title, artistName = artist, albumName = album, duration, instrumental,
        plainLyrics = plain ?? (synced is null ? null : "texto"), syncedLyrics = synced
    };

    internal static string Rows(params object[] rows) => JsonSerializer.Serialize(rows);

    internal static Task<HttpResponseMessage> Ok(string json) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    internal static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException("FALLÓ: " + description);
        Console.WriteLine("OK " + description);
    }

    private sealed class OpaqueProvider : ILyricsProvider
    {
        public string Name => "opaque";
        public Task<IReadOnlyList<LyricsCandidate>> SearchAsync(TrackSearchRequest request, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LyricsCandidate>>([new("opaque", "op-1", "Tema", "Banda", null, null,
                LyricsFormat.Lrc, true, ContentHash: null, ExternalRevision: null)]);
    }
}

internal sealed class FakeLrcLib : HttpMessageHandler
{
    private readonly Lock gate = new();
    private readonly List<Uri> requests = [];
    public Func<(HttpRequestMessage Request, CancellationToken Token), Task<HttpResponseMessage>> Respond { get; set; } =
        _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

    public IReadOnlyList<Uri> Requests { get { lock (gate) return requests.ToArray(); } }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        lock (gate) requests.Add(request.RequestUri!);
        return Respond((request, token));
    }

    protected override void Dispose(bool disposing) { /* Compartido entre rotaciones de HttpClientFactory. */ }
}

internal sealed class ManualTime(DateTimeOffset? start = null) : TimeProvider
{
    private DateTimeOffset now = start ?? new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan by) => now += by;
}

internal sealed class CreateDatabase(IServiceProvider services) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<VocaDbContext>().Database;
        if (Api.SqlServer is null) await db.EnsureCreatedAsync(cancellationToken);
        else await db.MigrateAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

// El servidor de pruebas no tiene conexiones reales: la dirección remota se toma de una cabecera de prueba.
internal sealed class RemoteAddressFilter : IStartupFilter
{
    public const string Header = "X-Test-Remote-Address";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            if (context.Request.Headers[Header].FirstOrDefault() is { } address)
                context.Connection.RemoteIpAddress = IPAddress.Parse(address);
            return following(context);
        });
        next(app);
    };
}

// `now` fija el reloj inicial: las pruebas con el cliente de escritorio validan tokens contra la hora real.
internal sealed class Api : WebApplicationFactory<Program>
{
    private readonly Action<IServiceCollection>? extra;
    private readonly Dictionary<string, string?>? settings;

    public Api(Action<IServiceCollection>? extra = null, Dictionary<string, string?>? settings = null, DateTimeOffset? now = null)
    {
        this.extra = extra;
        this.settings = settings;
        Time = new(now);
        // Las cuentas solo funcionan sobre HTTPS, como en producción.
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    public const string TestTerms = "test-1";

    public static string? SqlServer { get; } =
        Environment.GetEnvironmentVariable("VOCA_TEST_SQLSERVER") is { Length: > 0 } value ? value : null;
    private readonly string name = $"voca-api-{Guid.NewGuid():N}";
    private string database => Path.Combine(Path.GetTempPath(), name + ".db");
    public FakeLrcLib Lrclib { get; } = new();
    public ManualTime Time { get; }
    public FakeMail Mail { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // La carpeta del proyecto no se llama como el ensamblado; se ubica desde la solución.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Voca.slnx"))) root = root.Parent;
        builder.UseContentRoot(Path.Combine(root?.FullName ?? throw new DirectoryNotFoundException("Voca.slnx"), "server"));
        builder.UseSetting("ConnectionStrings:Voca", "Server=no-se-usa-en-pruebas");
        // Las pruebas de cuentas hacen muchos accesos seguidos desde la misma dirección: cada caso que prueba
        // un límite o la espera entre correos los fija en sus propios ajustes.
        // Documentos ficticios, exclusivos del servidor de pruebas.
        builder.UseSetting("Accounts:RegistrationEnabled", "true");
        builder.UseSetting("Accounts:TermsUrl", "https://voca.test/terms");
        builder.UseSetting("Accounts:PrivacyUrl", "https://voca.test/privacy");
        builder.UseSetting("Accounts:TermsVersion", TestTerms);
        builder.UseSetting("Accounts:EmailCooldownSeconds", "0");
        builder.UseSetting("ApiLimits:AccountsPerMinute", "100000");
        builder.UseSetting("ApiLimits:SignInPerMinute", "100000");
        foreach (var (key, value) in settings ?? []) builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<VocaDbContext>>();
            services.RemoveAll(typeof(IDbContextOptionsConfiguration<VocaDbContext>));
            if (SqlServer is null)
                services.AddDbContext<VocaDbContext>(o => o.UseSqlite($"Data Source={database};Default Timeout=30;Pooling=False"));
            else
                services.AddDbContext<VocaDbContext>(o => o.UseSqlServer(
                    new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(SqlServer) { InitialCatalog = name, Pooling = false }.ConnectionString));
            services.AddTransient<IStartupFilter, RemoteAddressFilter>();
            // Primer servicio de inicio: la base existe antes de que la API registre los roles y el cliente de escritorio.
            services.Insert(0, ServiceDescriptor.Singleton<IHostedService, CreateDatabase>());
            services.AddHttpClient(LrcLibLyricsProvider.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Lrclib);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.RemoveAll<Voca.Api.Infrastructure.Email.IAccountEmailSender>();
            services.AddSingleton<Voca.Api.Infrastructure.Email.IAccountEmailSender>(Mail);
            extra?.Invoke(services);
        });
    }

    protected override void ConfigureClient(HttpClient client) => client.BaseAddress = new Uri("https://localhost");

    public async Task<int> Count<T>() where T : class
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VocaDbContext>().Set<T>().CountAsync();
    }

    public async Task<bool> Any(Func<VocaDbContext, bool> predicate)
    {
        using var scope = Services.CreateScope();
        return await Task.FromResult(predicate(scope.ServiceProvider.GetRequiredService<VocaDbContext>()));
    }

    public override async ValueTask DisposeAsync()
    {
        if (SqlServer is not null)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<VocaDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        if (SqlServer is null) File.Delete(database);
    }
}
