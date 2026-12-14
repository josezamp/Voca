using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Voca.Api.Domain;
using Voca.Api.Features.Providers;
using Voca.Api.Infrastructure.Persistence;
using Voca.Shared;
using static Voca.Api.Tests.Checks;

namespace Voca.Api.Tests;

// Voca Ratings: valoraciones por asociación y versión, ranking, verificación, reportes y sus límites.
internal static class RatingChecks
{
    private const string Password = "una frase larga y simple";
    private const string Uno = "[00:00.00]Uno\n[00:01.00]Dos";
    // Vector compartido con las pruebas del escritorio: ambos lados deben producir exactamente este hash.
    internal const string UnoHash = "sha256:ff364d6d8f759d633d72268aaa803275f6e501f65dbd6566c7ce9f445f1e4d9e";

    public static async Task Run()
    {
        HashFixture();
        await Ratings();
        await Versions();
        await Ranking();
        await Constraints();
        await Moderation();
        await Reports();
        await Deletion();
        await Limits();
        await Refresh();
        await DesktopClient();
    }

    private static void HashFixture()
    {
        Check(ContentHash.Compute(Uno) == UnoHash && ContentHash.Compute("﻿[00:00.00]Uno\r\n[00:01.00]Dos\r\n\r\n") == UnoHash &&
            ContentHash.Compute("[00:00.00]Uno\r[00:01.00]Dos  \n") == UnoHash && ContentHash.Compute(" " + Uno) != UnoHash &&
            ContentHash.Compute("[00:00.00]uno\n[00:01.00]Dos") != UnoHash,
            "hash de contenido: vector fijo, sin BOM, con finales de línea unificados y sin espacios finales");
    }

    private static async Task Ratings()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno), Row(7, "Tema", "Banda", "Vivo", 240, synced: "[00:00.00]Vivo")));
        var http = api.CreateClient();
        var resolved = await Resolve(http, "ratings0001", "Tema", "Banda", 185_000);
        var first = Candidate.Read(resolved["candidates"]![0]!);
        var other = Candidate.Read(resolved["candidates"]![1]!);
        var listed = await http.GetFromJsonAsync<JsonObject>($"/api/v1/tracks/{resolved["track"]!["id"]}/lyrics");
        Check(first.ExternalId == "2" && first.Hash == UnoHash && first.Count == 0 && first.Average is null && !first.Recommended &&
            first.Link != other.Link && first.Version != other.Version &&
            Candidate.Read(listed!["candidates"]![0]!) == first && resolved["candidates"]![0]!["rating"]!["score"]!.GetValue<double>() == 3.5,
            "las candidatas del catálogo llevan asociación, versión, hash y valoración pública («sin valoraciones»)");

        var empty = await http.GetFromJsonAsync<JsonObject>(first.Route + "/ratings");
        Check(empty!["count"]!.GetValue<int>() == 0 && empty["average"] is null && empty["isCurrentVersion"]!.GetValue<bool>() &&
            empty["distribution"]!.AsArray().Select(n => n!.GetValue<int>()).SequenceEqual([0, 0, 0, 0, 0]) && !empty["recommended"]!.GetValue<bool>(),
            "lectura anónima de valoraciones: sin votos no hay promedio");

        var body = new { stars = 5, contentHash = first.Hash };
        var anonymous = await http.PutAsJsonAsync(first.Route + "/ratings/me", body);
        var garbage = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", "esto-no-es-un-token", body);
        Check(anonymous.StatusCode == HttpStatusCode.Unauthorized && garbage.Status == HttpStatusCode.Unauthorized &&
            (await http.GetAsync(first.Route + "/ratings/me")).StatusCode == HttpStatusCode.Unauthorized &&
            (await http.DeleteAsync(first.Route + "/ratings/me")).StatusCode == HttpStatusCode.Unauthorized &&
            (await http.PostAsJsonAsync(first.Route + "/reports", new { category = "other" })).StatusCode == HttpStatusCode.Unauthorized &&
            await api.Count<LyricsRating>() == 0,
            "sin sesión o con un token inválido no se puede valorar, leer la valoración propia, quitarla ni reportar");

        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "beto", "beto@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);
        var beto = await Flow.SignIn(api, "beto", Password);
        var anaId = (await api.User("ana"))!.Id;
        var betoId = (await api.User("beto"))!.Id;

        var created = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, body);
        var repeated = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, body);
        Check(created.Status == HttpStatusCode.OK && created.Body!["stars"]!.GetValue<int>() == 5 && repeated.Status == HttpStatusCode.OK &&
            repeated.Body!["updatedAtUtc"]!.ToJsonString() == created.Body["updatedAtUtc"]!.ToJsonString() && await api.Count<LyricsRating>() == 1,
            "crear una valoración; repetirla es idempotente y no duplica");

        api.Time.Advance(TimeSpan.FromMinutes(5));
        // El cuerpo no elige la cuenta: un userId ajeno se ignora y el voto es de quien presenta el token.
        var changed = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access,
            new { stars = 3, contentHash = first.Hash, userId = betoId, trackLyricsId = other.Link });
        var mine = await Flow.Get(http, first.Route + "/ratings/me", ana.Access);
        var others = await Flow.Get(http, first.Route + "/ratings/me", beto.Access);
        Check(changed.Status == HttpStatusCode.OK && changed.Body!["stars"]!.GetValue<int>() == 3 &&
            changed.Body["createdAtUtc"]!.ToJsonString() == created.Body!["createdAtUtc"]!.ToJsonString() &&
            changed.Body["updatedAtUtc"]!.ToJsonString() != created.Body["updatedAtUtc"]!.ToJsonString() &&
            mine.Body!["stars"]!.GetValue<int>() == 3 && others.Status == HttpStatusCode.OK && others.Body!["stars"] is null &&
            await api.Any(db => db.LyricsRatings.Single().UserId == anaId && db.LyricsRatings.Single().TrackLyricsId == first.Link),
            "modificar la valoración conserva su fecha de creación; el userId del cuerpo se ignora y cada cuenta ve solo la suya");

        await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", beto.Access, new { stars = 4, contentHash = first.Hash });
        var raw = await http.GetStringAsync(first.Route + "/ratings");
        var summary = JsonNode.Parse(raw)!;
        var again = Candidate.Read((await Resolve(http, "ratings0001", "Tema", "Banda", 185_000))["candidates"]![0]!);
        Check(summary["count"]!.GetValue<int>() == 2 && summary["average"]!.GetValue<double>() == 3.5 &&
            summary["distribution"]!.AsArray().Select(n => n!.GetValue<int>()).SequenceEqual([0, 0, 1, 1, 0]) &&
            again.Count == 2 && again.Average == 3.5 && !raw.Contains(anaId.ToString()) && !raw.Contains(betoId.ToString()) &&
            !raw.Contains("userId", StringComparison.OrdinalIgnoreCase) && !raw.Contains("voca.test"),
            "promedio, cantidad y distribución públicos, sin votos individuales ni datos de cuentas");

        var invalid = new List<HttpStatusCode>();
        foreach (object bad in new object[]
                 {
                     new { stars = 0, contentHash = first.Hash }, new { stars = 6, contentHash = first.Hash }, new { contentHash = first.Hash },
                     new { stars = 4 }, new { stars = 4, contentHash = "sha256:XYZ" }, new { stars = 4, contentHash = first.Hash!.ToUpperInvariant() }
                 })
            invalid.Add((await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, bad)).Status);
        var fraction = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, new { stars = 4.5, contentHash = first.Hash });
        Check(invalid.All(s => s == HttpStatusCode.BadRequest) && fraction.Status == HttpStatusCode.BadRequest &&
            (await Flow.Get(http, first.Route + "/ratings/me", ana.Access)).Body!["stars"]!.GetValue<int>() == 3,
            "estrellas fuera de 1 a 5, fraccionarias o sin un hash válido se rechazan sin tocar el voto");

        var unknownLink = await Flow.Send(http, HttpMethod.Put, $"/api/v1/track-lyrics/{Guid.NewGuid()}/versions/{first.Version}/ratings/me", ana.Access, body);
        var foreignVersion = await Flow.Send(http, HttpMethod.Put, $"/api/v1/track-lyrics/{first.Link}/versions/{other.Version}/ratings/me", ana.Access,
            new { stars = 5, contentHash = other.Hash });
        var mismatch = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, new { stars = 1, contentHash = other.Hash });
        Check(unknownLink.Status == HttpStatusCode.NotFound && foreignVersion.Status == HttpStatusCode.NotFound &&
            (await http.GetAsync($"/api/v1/track-lyrics/{first.Link}/versions/{other.Version}/ratings")).StatusCode == HttpStatusCode.NotFound &&
            mismatch.Status == HttpStatusCode.Conflict && mismatch.Body!["reason"]!.GetValue<string>() == "contentMismatch" &&
            await api.Count<LyricsRating>() == 2 && (await Flow.Get(http, first.Route + "/ratings/me", ana.Access)).Body!["stars"]!.GetValue<int>() == 3,
            "una asociación inexistente o una versión de otra letra dan 404; un hash que no coincide da 409 y no guarda nada");

        var removed = await Flow.Send(http, HttpMethod.Delete, first.Route + "/ratings/me", ana.Access, null);
        var removedAgain = await Flow.Send(http, HttpMethod.Delete, first.Route + "/ratings/me", ana.Access, null);
        var after = await http.GetFromJsonAsync<JsonObject>(first.Route + "/ratings");
        Check(removed.Status == HttpStatusCode.NoContent && removedAgain.Status == HttpStatusCode.NoContent &&
            (await Flow.Get(http, first.Route + "/ratings/me", ana.Access)).Body!["stars"] is null &&
            after!["count"]!.GetValue<int>() == 1 && after["average"]!.GetValue<double>() == 4 &&
            await api.Any(db => db.LyricsRatings.Single().UserId == betoId),
            "quitar la valoración propia actualiza el promedio y no toca las ajenas");

        await api.Update("beto", u => u.EmailConfirmed = false);
        var unverified = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", beto.Access, new { stars = 1, contentHash = first.Hash });
        await api.Update("beto", u => { u.EmailConfirmed = true; u.Status = AccountStatus.Suspended; });
        var suspended = await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", beto.Access, new { stars = 1, contentHash = first.Hash });
        var suspendedReport = await Flow.Send(http, HttpMethod.Post, first.Route + "/reports", beto.Access, new { category = "other" });
        Check(unverified.Status == HttpStatusCode.Unauthorized && suspended.Status == HttpStatusCode.Unauthorized &&
            suspendedReport.Status == HttpStatusCode.Unauthorized && await api.Any(db => db.LyricsRatings.Single().Stars == 4) &&
            await api.Count<LyricsReport>() == 0,
            "una cuenta sin correo verificado o suspendida no puede valorar ni reportar aunque su token siga vigente");
    }

    private static async Task Versions()
    {
        await using var api = new Api();
        string content = Uno;
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: content)));
        var http = api.CreateClient();
        var old = Candidate.Read((await Resolve(http, "versions002", "Tema", "Banda", 185_000))["candidates"]![0]!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "moni", "moni@voca.test", Password);
        await Grant(api, "moni", VocaRoles.Moderator);
        var ana = await Flow.SignIn(api, "ana", Password);
        var moni = await Flow.SignIn(api, "moni", Password);
        await Flow.Send(http, HttpMethod.Put, old.Route + "/ratings/me", ana.Access, new { stars = 5, contentHash = old.Hash });
        var verified = await Flow.Send(http, HttpMethod.Put, $"/api/v1/moderation/track-lyrics/{old.Link}/verification", moni.Access, new { versionId = old.Version });
        Check(verified.Status == HttpStatusCode.OK, "preparación: asociación verificada y valorada");

        content = "[00:00.00]Uno corregido\n[00:01.50]Dos";
        api.Time.Advance(TimeSpan.FromDays(15));
        var current = Candidate.Read((await Resolve(http, "versions002", "Tema", "Banda", 185_000))["candidates"]![0]!);
        var oldSummary = await http.GetFromJsonAsync<JsonObject>(old.Route + "/ratings");
        var newSummary = await http.GetFromJsonAsync<JsonObject>(current.Route + "/ratings");
        Check(current.Link == old.Link && current.Version != old.Version && current.Hash == ContentHash.Compute(content) &&
            current.Count == 0 && current.Status == "automaticMatch" &&
            oldSummary!["count"]!.GetValue<int>() == 1 && !oldSummary["isCurrentVersion"]!.GetValue<bool>() &&
            newSummary!["count"]!.GetValue<int>() == 0 && newSummary["isCurrentVersion"]!.GetValue<bool>() &&
            await api.Any(db => db.TrackLyrics.Single() is { VerifiedByUserId: null, VerifiedAtUtc: null, Status: AssociationStatus.AutomaticMatch } &&
                db.LyricsRatings.Single().LyricsVersionId == old.Version),
            "una versión nueva empieza sin valoraciones ni verificación; los votos quedan con la versión anterior");

        // Después de quince días los tokens de acceso vencieron. El 409 debe medir la versión, no la sesión.
        Check((await Flow.Get(http, old.Route + "/ratings/me", ana.Access)).Status == HttpStatusCode.Unauthorized,
            "el token anterior ya no permite consultar la valoración tras avanzar el reloj");
        ana = await Flow.SignIn(api, "ana", Password);
        moni = await Flow.SignIn(api, "moni", Password);
        var stale = await Flow.Send(http, HttpMethod.Put, old.Route + "/ratings/me", ana.Access, new { stars = 2, contentHash = old.Hash });
        var staleVerify = await Flow.Send(http, HttpMethod.Put, $"/api/v1/moderation/track-lyrics/{old.Link}/verification", moni.Access, new { versionId = old.Version });
        var mineOld = await Flow.Get(http, old.Route + "/ratings/me", ana.Access);
        var mineNew = await Flow.Get(http, current.Route + "/ratings/me", ana.Access);
        Check(stale.Status == HttpStatusCode.Conflict && stale.Body!["reason"]!.GetValue<string>() == "outdatedVersion" &&
            staleVerify.Status == HttpStatusCode.Conflict && mineOld.Body!["stars"]!.GetValue<int>() == 5 && mineNew.Body!["stars"] is null &&
            await api.Any(db => db.TrackLyrics.Single().Status == AssociationStatus.AutomaticMatch),
            "no se valora ni se verifica una versión que dejó de ser la asociada: 409, sin trasladar el voto");
        var fresh = await Flow.Send(http, HttpMethod.Put, current.Route + "/ratings/me", ana.Access, new { stars = 4, contentHash = current.Hash });
        Check(fresh.Status == HttpStatusCode.OK && await api.Count<LyricsRating>() == 2, "la misma cuenta puede valorar la versión nueva por separado");

        await using var opaque = new Api(services => services.AddSingleton<ILyricsProvider>(new HashlessProvider()));
        opaque.Lrclib.Respond = _ => Ok("[]");
        var client = opaque.CreateClient();
        var unverifiable = Candidate.Read((await Resolve(client, "opaque00002", "Tema", "Banda", null))["candidates"]!.AsArray().Single()!);
        await Flow.Register(opaque, "ana", "ana@voca.test", Password);
        var token = await Flow.SignIn(opaque, "ana", Password);
        var refused = await Flow.Send(client, HttpMethod.Put, unverifiable.Route + "/ratings/me", token.Access, new { stars = 5, contentHash = UnoHash });
        Check(unverifiable.Hash is null && refused.Status == HttpStatusCode.Conflict && refused.Body!["reason"]!.GetValue<string>() == "unidentifiableVersion" &&
            await opaque.Count<LyricsRating>() == 0 && await opaque.Count<LyricsVersion>() == 1,
            "una versión sin hash verificable no admite valoraciones, y el hash del cliente no crea versiones");
    }

    private static async Task Ranking()
    {
        await using var api = new Api();
        // Tres candidatas con la duración de la grabación y una cuarta de otra grabación (un vivo de 240 s).
        api.Lrclib.Respond = _ => Ok(Rows(Row(1, "Tema", "Banda", "A", 185, synced: "[00:00.00]A"), Row(2, "Tema", "Banda", "B", 185, synced: "[00:00.00]B"),
            Row(3, "Tema", "Banda", "C", 185, synced: "[00:00.00]C"), Row(4, "Tema", "Banda", "Vivo", 240, synced: "[00:00.00]D")));
        var http = api.CreateClient();
        async Task<Candidate[]> Load() => (await Resolve(http, "ranking0001", "Tema", "Banda", 185_000))["candidates"]!.AsArray().Select(c => Candidate.Read(c!)).ToArray();
        var initial = await Load();
        Check(initial.Select(c => c.ExternalId).SequenceEqual(["1", "2", "3", "4"]) && initial.All(c => c.Count == 0 && !c.Recommended),
            "sin valoraciones el orden es el de siempre y nada se recomienda");
        var byId = initial.ToDictionary(c => c.ExternalId);

        await Seed(api, byId["1"], Enumerable.Repeat(5, 1));
        await Seed(api, byId["2"], Enumerable.Repeat(5, 70).Concat(Enumerable.Repeat(4, 30)));
        await Seed(api, byId["4"], Enumerable.Repeat(5, 10));
        var ranked = await Load();
        var again = await Load();
        var listed = (await http.GetFromJsonAsync<JsonObject>($"/api/v1/tracks/{byId["1"].Track}/lyrics"))!["candidates"]!.AsArray().Select(c => Candidate.Read(c!)).ToArray();
        Check(ranked.Select(c => c.ExternalId).SequenceEqual(["2", "1", "3", "4"]) && ranked.SequenceEqual(again) && ranked.SequenceEqual(listed) &&
            ranked[0] is { Average: 4.7, Count: 100, Recommended: true } && ranked[1] is { Average: 5, Count: 1, Recommended: false } &&
            ranked[2] is { Average: null, Count: 0 } && ranked[3] is { Average: 5, Count: 10, Recommended: false } &&
            ranked.Count(c => c.Recommended) == 1,
            "promedio bayesiano: cien votos con 4,7 superan a un solo voto de 5; una duración incompatible no se recomienda ni sube por sus estrellas");
        var summary = await http.GetFromJsonAsync<JsonObject>(byId["2"].Route + "/ratings");
        var lone = await http.GetFromJsonAsync<JsonObject>(byId["1"].Route + "/ratings");
        Check(summary!["recommended"]!.GetValue<bool>() && !lone!["recommended"]!.GetValue<bool>() && Math.Abs(summary["score"]!.GetValue<double>() - 4.6429) < 0.0001,
            "el resumen público coincide con el catálogo en cuál es la recomendada");

        // Con 4 votos de 5 todavía no alcanza el mínimo; con 6 ya es elegible, pero la recomendada sigue siendo una sola.
        await Seed(api, byId["3"], Enumerable.Repeat(5, 4));
        var few = (await Load()).Single(c => c.ExternalId == "3");
        await Seed(api, byId["3"], Enumerable.Repeat(5, 2));
        var enough = await Load();
        Check(few is { Count: 4, Recommended: false } && enough.Single(c => c.ExternalId == "3") is { Count: 6, Recommended: false } &&
            enough.Single(c => c.Recommended).ExternalId == "2" && enough.Select(c => c.ExternalId).SequenceEqual(["2", "3", "1", "4"]),
            "mínimo de votos para recomendar y una sola recomendada por grabación");

        await Flow.Register(api, "moni", "moni@voca.test", Password);
        await Grant(api, "moni", VocaRoles.Moderator);
        var moni = await Flow.SignIn(api, "moni", Password);
        var before = await api.Any(db => db.TrackLyrics.All(l => l.Status == AssociationStatus.AutomaticMatch));
        await Flow.Send(http, HttpMethod.Put, $"/api/v1/moderation/track-lyrics/{byId["1"].Link}/verification", moni.Access, new { versionId = byId["1"].Version });
        var verified = await Load();
        Check(before && verified[0] is { ExternalId: "1", Status: "verified", Recommended: false } && verified.Single(c => c.Recommended).ExternalId == "2",
            "las estrellas nunca verifican una asociación; la verificada va primero y la recomendación sigue dependiendo de los votos");

        await using var low = new Api();
        low.Lrclib.Respond = _ => Ok(Rows(Row(1, "Tema", "Banda", "A", 185, synced: "[00:00.00]A")));
        var only = Candidate.Read((await Resolve(low.CreateClient(), "ranking0002", "Tema", "Banda", 185_000))["candidates"]![0]!);
        await Seed(low, only, Enumerable.Repeat(4, 10).Concat(Enumerable.Repeat(3, 10)));
        var mediocre = Candidate.Read((await Resolve(low.CreateClient(), "ranking0002", "Tema", "Banda", 185_000))["candidates"]![0]!);
        Check(mediocre is { Average: 3.5, Count: 20, Recommended: false }, "con promedio por debajo del mínimo no se recomienda aunque sea la única");

        await using var tuned = new Api(settings: new() { ["Ratings:MinimumRecommendationVotes"] = "1", ["Ratings:MinimumRecommendationAverage"] = "3", ["Ratings:PriorWeight"] = "0" });
        tuned.Lrclib.Respond = _ => Ok(Rows(Row(1, "Tema", "Banda", "A", 185, synced: "[00:00.00]A")));
        var single = Candidate.Read((await Resolve(tuned.CreateClient(), "ranking0003", "Tema", "Banda", 185_000))["candidates"]![0]!);
        await Seed(tuned, single, [4]);
        var configured = (await Resolve(tuned.CreateClient(), "ranking0003", "Tema", "Banda", 185_000))["candidates"]![0]!;
        Check(Candidate.Read(configured).Recommended && configured["rating"]!["score"]!.GetValue<double>() == 4,
            "los umbrales y el peso del promedio de referencia salen de la configuración");
    }

    private static async Task Constraints()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
        var http = api.CreateClient();
        var candidate = Candidate.Read((await Resolve(http, "constraint1", "Tema", "Banda", 185_000))["candidates"]![0]!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);
        var anaId = (await api.User("ana"))!.Id;

        var calls = Enumerable.Range(0, 8).Select(i => Flow.Send(http, HttpMethod.Put, candidate.Route + "/ratings/me", ana.Access,
            new { stars = 1 + i % 5, contentHash = candidate.Hash })).ToArray();
        var results = await Task.WhenAll(calls);
        Check(results.All(r => r.Status == HttpStatusCode.OK) && await api.Count<LyricsRating>() == 1,
            "valoraciones simultáneas de la misma cuenta: todas responden bien y queda un solo voto");

        async Task<bool> Rejected(LyricsRating rating)
        {
            using var scope = api.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<VocaDbContext>();
            db.LyricsRatings.Add(rating);
            try { await db.SaveChangesAsync(); return false; }
            catch (DbUpdateException) { return true; }
        }
        var now = api.Time.GetUtcNow().UtcDateTime;
        LyricsRating Vote(Guid user, int stars) => new()
        {
            Id = Guid.CreateVersion7(), UserId = user, TrackLyricsId = candidate.Link, LyricsVersionId = candidate.Version!.Value,
            Stars = stars, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var otherId = (await SeedUsers(api, 1))[0];
        Check(await Rejected(Vote(anaId, 4)) && await Rejected(Vote(otherId, 6)) && await Rejected(Vote(otherId, 0)) &&
            await Rejected(Vote(Guid.NewGuid(), 4)) && !await Rejected(Vote(otherId, 5)) && await api.Count<LyricsRating>() == 2,
            "la base rechaza un segundo voto de la misma cuenta, estrellas fuera de 1 a 5 y cuentas inexistentes");
    }

    private static async Task Moderation()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
        var http = api.CreateClient();
        var candidate = Candidate.Read((await Resolve(http, "moderation1", "Tema", "Banda", 185_000))["candidates"]![0]!);
        string url = $"/api/v1/moderation/track-lyrics/{candidate.Link}/verification";
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "moni", "moni@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);
        var plain = await Flow.SignIn(api, "moni", Password);

        var anonymous = await http.PutAsJsonAsync(url, new { versionId = candidate.Version });
        var user = await Flow.Send(http, HttpMethod.Put, url, ana.Access, new { versionId = candidate.Version });
        var reports = await Flow.Get(http, "/api/v1/moderation/reports", ana.Access);
        Check(anonymous.StatusCode == HttpStatusCode.Unauthorized && user.Status == HttpStatusCode.Forbidden && reports.Status == HttpStatusCode.Forbidden &&
            (await http.GetAsync("/api/v1/moderation/reports")).StatusCode == HttpStatusCode.Unauthorized &&
            await api.Any(db => db.TrackLyrics.Single().Status == AssociationStatus.AutomaticMatch),
            "verificar y leer reportes exige el rol de moderación: sin sesión 401, sin rol 403");

        // El rol se asigna directamente en la base (no hay credenciales por defecto) y vale desde el siguiente inicio de sesión.
        await Grant(api, "moni", VocaRoles.Moderator);
        var old = await Flow.Send(http, HttpMethod.Put, url, plain.Access, new { versionId = candidate.Version });
        var moni = await Flow.SignIn(api, "moni", Password);
        var moniId = (await api.User("moni"))!.Id;
        var missing = await Flow.Send(http, HttpMethod.Put, url, moni.Access, new { });
        var wrong = await Flow.Send(http, HttpMethod.Put, url, moni.Access, new { versionId = Guid.NewGuid() });
        var unknown = await Flow.Send(http, HttpMethod.Put, $"/api/v1/moderation/track-lyrics/{Guid.NewGuid()}/verification", moni.Access, new { versionId = candidate.Version });
        var done = await Flow.Send(http, HttpMethod.Put, url, moni.Access, new { versionId = candidate.Version, verifiedByUserId = Guid.NewGuid() });
        var shown = Candidate.Read((await Resolve(http, "moderation1", "Tema", "Banda", 185_000))["candidates"]![0]!);
        Check(old.Status == HttpStatusCode.Forbidden && missing.Status == HttpStatusCode.BadRequest && wrong.Status == HttpStatusCode.Conflict &&
            unknown.Status == HttpStatusCode.NotFound && done.Status == HttpStatusCode.OK && done.Body!["status"]!.GetValue<string>() == "verified" &&
            shown.Status == "verified" &&
            await api.Any(db => db.TrackLyrics.Single() is { Status: AssociationStatus.Verified, VerifiedAtUtc: not null } link && link.VerifiedByUserId == moniId),
            "una persona con rol de moderación verifica la versión actual; queda registrado quién y cuándo, según el token");

        var undone = await Flow.Send(http, HttpMethod.Delete, url, moni.Access, null);
        Check(undone.Status == HttpStatusCode.OK && undone.Body!["status"]!.GetValue<string>() == "automaticMatch" &&
            await api.Any(db => db.TrackLyrics.Single() is { Status: AssociationStatus.AutomaticMatch, VerifiedByUserId: null, VerifiedAtUtc: null }),
            "retirar la verificación");

        await Flow.Send(http, HttpMethod.Put, url, moni.Access, new { versionId = candidate.Version });
        await Revoke(api, "moni", VocaRoles.Moderator);
        var afterRevoke = await Flow.Send(http, HttpMethod.Delete, url, moni.Access, null);
        Check(afterRevoke.Status == HttpStatusCode.Forbidden && (await Flow.Get(http, "/api/v1/moderation/reports", moni.Access)).Status == HttpStatusCode.Forbidden &&
            await api.Any(db => db.TrackLyrics.Single().Status == AssociationStatus.Verified),
            "quitar el rol surte efecto enseguida, aunque el access token emitido antes todavía lo declare");
    }

    private static async Task Reports()
    {
        await using var api = new Api();
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
        var http = api.CreateClient();
        var resolved = await Resolve(http, "avisos00001", "Tema", "Banda", 185_000);
        var candidate = Candidate.Read(resolved["candidates"]![0]!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "moni", "moni@voca.test", Password);
        await Grant(api, "moni", VocaRoles.Moderator);
        var ana = await Flow.SignIn(api, "ana", Password);
        var moni = await Flow.SignIn(api, "moni", Password);
        var anaId = (await api.User("ana"))!.Id;
        string url = candidate.Route + "/reports";

        var created = await Flow.Send(http, HttpMethod.Post, url, ana.Access, new { category = "syncLate", description = "  Llega  tarde\u0000 en el estribillo ", userId = Guid.NewGuid() });
        var repeated = await Flow.Send(http, HttpMethod.Post, url, ana.Access, new { category = "SyncLate", description = "otra vez" });
        api.Time.Advance(TimeSpan.FromSeconds(5));
        var second = await Flow.Send(http, HttpMethod.Post, url, ana.Access, new { category = "wrongLyrics" });
        Check(created.Status == HttpStatusCode.Created && created.Body!["category"]!.GetValue<string>() == "syncLate" && created.Body["status"]!.GetValue<string>() == "open" &&
            repeated.Status == HttpStatusCode.OK && repeated.Body!["id"]!.GetValue<string>() == created.Body["id"]!.GetValue<string>() &&
            second.Status == HttpStatusCode.Created && await api.Count<LyricsReport>() == 2 &&
            await api.Any(db => db.LyricsReports.AsEnumerable().All(r => r.UserId == anaId) &&
                db.LyricsReports.AsEnumerable().Single(r => r.Category == ReportCategory.SyncLate).Description == "Llega tarde en el estribillo"),
            "reportar un problema; repetir el mismo reporte no lo duplica y el autor sale del token");

        var bad = new List<HttpStatusCode>();
        foreach (object body in new object[] { new { category = "nope" }, new { category = "2" }, new { }, new { category = "other", description = new string('x', 501) } })
            bad.Add((await Flow.Send(http, HttpMethod.Post, url, ana.Access, body)).Status);
        var missing = await Flow.Send(http, HttpMethod.Post, $"/api/v1/track-lyrics/{Guid.NewGuid()}/versions/{candidate.Version}/reports", ana.Access, new { category = "other" });
        Check(bad.All(s => s == HttpStatusCode.BadRequest) && missing.Status == HttpStatusCode.NotFound && await api.Count<LyricsReport>() == 2,
            "categorías desconocidas, descripciones de más de 500 caracteres o asociaciones inexistentes se rechazan");

        string summary = await http.GetStringAsync(candidate.Route + "/ratings");
        string catalog = (await Resolve(http, "avisos00001", "Tema", "Banda", 185_000)).ToJsonString();
        var hidden = await Flow.Get(http, url, ana.Access);
        var list = await Flow.Get(http, "/api/v1/moderation/reports", moni.Access);
        var rows = list.Body!["reports"]!.AsArray();
        Check(!summary.Contains("estribillo") && !catalog.Contains("estribillo") && !catalog.Contains("report", StringComparison.OrdinalIgnoreCase) &&
            hidden.Status == HttpStatusCode.MethodNotAllowed && list.Status == HttpStatusCode.OK && rows.Count == 2 &&
            rows[0]!["category"]!.GetValue<string>() == "wrongLyrics" && rows[1]!["description"]!.GetValue<string>() == "Llega tarde en el estribillo" &&
            rows[1]!["trackId"]!.GetValue<string>() == resolved["track"]!["id"]!.GetValue<string>() && rows[1]!["isCurrentVersion"]!.GetValue<bool>() &&
            (await Flow.Get(http, "/api/v1/moderation/reports?status=closed", moni.Access)).Body!["reports"]!.AsArray().Count == 0 &&
            (await Flow.Get(http, "/api/v1/moderation/reports?status=3", moni.Access)).Status == HttpStatusCode.BadRequest,
            "los reportes no son públicos: solo los lee la moderación, del más reciente al más antiguo");
        Check(await api.Count<LyricsRating>() == 0 && await api.Any(db => db.TrackLyrics.Single().Status == AssociationStatus.AutomaticMatch),
            "un reporte no cambia valoraciones ni el estado de la asociación");
    }

    private static async Task Deletion()
    {
        var logs = new LogCapture();
        await using var api = new Api(logs.Register);
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno), Row(3, "Tema", "Banda", "Otra", 185, synced: "[00:00.00]Otra")));
        var http = api.CreateClient();
        var resolved = await Resolve(http, "deletion001", "Tema", "Banda", 185_000);
        var first = Candidate.Read(resolved["candidates"]![0]!);
        var second = Candidate.Read(resolved["candidates"]![1]!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "beto", "beto@voca.test", Password);
        await Grant(api, "ana", VocaRoles.Moderator);
        var ana = await Flow.SignIn(api, "ana", Password);
        var beto = await Flow.SignIn(api, "beto", Password);
        var betoId = (await api.User("beto"))!.Id;
        await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, new { stars = 1, contentHash = first.Hash });
        await Flow.Send(http, HttpMethod.Put, second.Route + "/ratings/me", ana.Access, new { stars = 2, contentHash = second.Hash });
        await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", beto.Access, new { stars = 5, contentHash = first.Hash });
        await Flow.Send(http, HttpMethod.Post, first.Route + "/reports", ana.Access, new { category = "incomplete", description = "Falta el final, soy Ana" });
        await Flow.Send(http, HttpMethod.Post, first.Route + "/reports", beto.Access, new { category = "incomplete", description = "También lo noté" });
        await Flow.Send(http, HttpMethod.Put, $"/api/v1/moderation/track-lyrics/{first.Link}/verification", ana.Access, new { versionId = first.Version });
        var before = await http.GetFromJsonAsync<JsonObject>(first.Route + "/ratings");
        int tracks = await api.Count<Track>(), lyrics = await api.Count<Lyrics>(), versions = await api.Count<LyricsVersion>(), links = await api.Count<TrackLyrics>();

        var deleted = await Flow.Send(http, HttpMethod.Delete, "/api/v1/accounts/me", ana.Access, new { currentPassword = Password });
        var after = await http.GetFromJsonAsync<JsonObject>(first.Route + "/ratings");
        var emptied = await http.GetFromJsonAsync<JsonObject>(second.Route + "/ratings");
        Check(before!["count"]!.GetValue<int>() == 2 && before["average"]!.GetValue<double>() == 3 && deleted.Status == HttpStatusCode.NoContent &&
            await api.User("ana") is null && after!["count"]!.GetValue<int>() == 1 && after["average"]!.GetValue<double>() == 5 &&
            emptied!["count"]!.GetValue<int>() == 0 && await api.Any(db => db.LyricsRatings.Single().UserId == betoId),
            "eliminar la cuenta borra sus valoraciones y los promedios lo reflejan; las de otras cuentas siguen");
        Check(await api.Count<LyricsReport>() == 2 &&
            await api.Any(db => db.LyricsReports.AsEnumerable().Count(r => r.UserId is null && r.Description is null && r.Category == ReportCategory.Incomplete) == 1 &&
                db.LyricsReports.AsEnumerable().Count(r => r.UserId == betoId && r.Description == "También lo noté") == 1),
            "sus reportes quedan sin autor y sin el texto que escribió; los de otras cuentas no cambian");
        Check(await api.Count<Track>() == tracks && await api.Count<Lyrics>() == lyrics && await api.Count<LyricsVersion>() == versions &&
            await api.Count<TrackLyrics>() == links &&
            await api.Any(db => db.TrackLyrics.AsEnumerable().Single(l => l.Id == first.Link) is { Status: AssociationStatus.Verified, VerifiedByUserId: null, VerifiedAtUtc: not null }),
            "no se borran pistas, letras, versiones ni asociaciones; lo que verificó sigue verificado, sin su identidad");
        Check((await Flow.Send(http, HttpMethod.Put, first.Route + "/ratings/me", ana.Access, new { stars = 5, contentHash = first.Hash })).Status == HttpStatusCode.Unauthorized,
            "el token de una cuenta eliminada ya no sirve para valorar");
        Check(logs.Events.IsEmpty, "catálogo, registro, sesión, votos, reportes, moderación y baja no generan logs de actividad");
        api.Mail.Fail = true;
        var recovery = await http.PostAsJsonAsync("/api/v1/accounts/forgot-password", new { email = "beto@voca.test" });
        Check(recovery.StatusCode == HttpStatusCode.Accepted && logs.Events.Single().IsSafe(LogLevel.Warning,
            "No se pudo enviar un correo de cuenta."), "un fallo de correo deja solo el aviso operativo, sin identificar la cuenta");
    }

    private static async Task Limits()
    {
        await using var api = new Api(settings: new()
        {
            ["ApiLimits:RatingWritesPerMinute"] = "3", ["ApiLimits:ReportsPerHour"] = "2", ["ApiLimits:VersionRefreshPerHour"] = "1"
        });
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
        var http = api.CreateClient();
        var resolved = await Resolve(http, "limits00001", "Tema", "Banda", 185_000);
        var candidate = Candidate.Read(resolved["candidates"]![0]!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        await Flow.Register(api, "beto", "beto@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);
        var beto = await Flow.SignIn(api, "beto", Password);
        async Task<HttpResponseMessage> From(string address, HttpMethod method, string url, string? token, object? body)
        {
            using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add(RemoteAddressFilter.Header, address);
            if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return await http.SendAsync(request);
        }
        object vote = new { stars = 4, contentHash = candidate.Hash };
        string mine = candidate.Route + "/ratings/me";

        // La misma cuenta desde direcciones distintas comparte un cupo; otra cuenta desde la misma dirección tiene el suyo.
        var writes = new List<HttpStatusCode>();
        foreach (var address in new[] { "203.0.113.1", "203.0.113.2", "203.0.113.3", "203.0.113.4" })
            writes.Add((await From(address, HttpMethod.Put, mine, ana.Access, vote)).StatusCode);
        var blockedDelete = await From("203.0.113.9", HttpMethod.Delete, mine, ana.Access, null);
        var neighbour = await From("203.0.113.4", HttpMethod.Put, mine, beto.Access, vote);
        var reads = await From("203.0.113.4", HttpMethod.Get, mine, ana.Access, null);
        Check(writes.SequenceEqual([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests]) &&
            blockedDelete.StatusCode == HttpStatusCode.TooManyRequests && blockedDelete.Content.Headers.ContentType?.MediaType == "application/problem+json" &&
            neighbour.StatusCode == HttpStatusCode.OK && reads.StatusCode == HttpStatusCode.OK && await api.Count<LyricsRating>() == 2,
            "límite de escrituras por cuenta: cambiar de dirección no lo renueva y no afecta a otra cuenta de la misma red");

        // Sin token válido no hay cuenta que limitar: el cupo es el de la dirección y la respuesta sigue siendo 401.
        var anonymous = new List<HttpStatusCode>();
        for (int i = 0; i < 4; i++) anonymous.Add((await From("198.51.100.7", HttpMethod.Put, mine, i % 2 == 0 ? null : "token-falso", vote)).StatusCode);
        Check(anonymous.SequenceEqual([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests]),
            "las escrituras sin sesión se limitan por dirección antes de llegar a la autorización");

        var reports = new List<HttpStatusCode>();
        foreach (var category in new[] { "syncEarly", "syncLate", "other" })
            reports.Add((await From("203.0.113.1", HttpMethod.Post, candidate.Route + "/reports", ana.Access, new { category })).StatusCode);
        Check(reports.SequenceEqual([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests]) && await api.Count<LyricsReport>() == 2,
            "límite de reportes por cuenta");

        string refresh = $"/api/v1/tracks/{resolved["track"]!["id"]}/lyrics/refresh";
        var firstRefresh = await From("203.0.113.1", HttpMethod.Post, refresh, ana.Access, null);
        var secondRefresh = await From("203.0.113.2", HttpMethod.Post, refresh, ana.Access, null);
        Check(firstRefresh.StatusCode == HttpStatusCode.OK && secondRefresh.StatusCode == HttpStatusCode.TooManyRequests && api.Lrclib.Requests.Count == 1,
            "límite de actualizaciones a pedido por cuenta, sin consultas extra al proveedor");
    }

    private static async Task Refresh()
    {
        await using var api = new Api();
        string content = Uno;
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: content)));
        var http = api.CreateClient();
        var resolved = await Resolve(http, "refresh0001", "Tema", "Banda", 185_000);
        var old = Candidate.Read(resolved["candidates"]![0]!);
        string url = $"/api/v1/tracks/{resolved["track"]!["id"]}/lyrics/refresh";
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var ana = await Flow.SignIn(api, "ana", Password);

        content = "[00:00.00]Uno corregido\n[00:01.50]Dos";
        var anonymous = await http.PostAsync(url, null);
        var early = await Flow.Send(http, HttpMethod.Post, url, ana.Access, null);
        var unknown = await Flow.Send(http, HttpMethod.Post, $"/api/v1/tracks/{Guid.NewGuid()}/lyrics/refresh", ana.Access, null);
        Check(anonymous.StatusCode == HttpStatusCode.Unauthorized && early.Status == HttpStatusCode.OK && early.Body!["lyricsLookup"]!.GetValue<string>() == "cached" &&
            Candidate.Read(early.Body["candidates"]![0]!).Version == old.Version && unknown.Status == HttpStatusCode.NotFound && api.Lrclib.Requests.Count == 1,
            "actualizar a pedido exige cuenta y no consulta al proveedor si la pista se revisó hace menos de una hora");

        // El cuerpo se ignora: el servidor no acepta contenido ni hashes del cliente para crear versiones.
        api.Time.Advance(TimeSpan.FromMinutes(61));
        ana = await Flow.SignIn(api, "ana", Password);
        var done = await Flow.Send(http, HttpMethod.Post, url, ana.Access, new { contentHash = UnoHash, syncedLyrics = "[00:00.00]inventada" });
        var current = Candidate.Read(done.Body!["candidates"]![0]!);
        Check(done.Status == HttpStatusCode.OK && done.Body["lyricsLookup"]!.GetValue<string>() == "fresh" && api.Lrclib.Requests.Count == 2 &&
            current.Link == old.Link && current.Version != old.Version && current.Hash == ContentHash.Compute(content) && await api.Count<LyricsVersion>() == 2,
            "pasada la espera, el servidor consulta al proveedor y registra la versión nueva con su propio hash");
    }

    // El cliente de valoraciones del escritorio contra la API real.
    private static async Task DesktopClient()
    {
        await using var api = new Api(now: DateTimeOffset.UtcNow, settings: new() { ["ApiLimits:ReportsPerHour"] = "4" });
        api.Lrclib.Respond = _ => Ok(Rows(Row(2, "Tema", "Banda", "Estudio", 185, synced: Uno)));
        var resolved = await Resolve(api.CreateClient(), "desktop0001", "Tema", "Banda", 185_000);
        var candidate = Candidate.Read(resolved["candidates"]![0]!);
        var identity = new CloudIdentity(candidate.Track, candidate.Link, candidate.Lyrics, candidate.Version!.Value, "lrclib", "2", candidate.Hash!);
        await Flow.Register(api, "ana", "ana@voca.test", Password);
        var net = new Network(api.Server.CreateHandler());
        var hook = new Hook(net);
        using var http = new HttpClient(hook) { BaseAddress = new Uri("https://localhost/") };
        var user = new SimulatedUser(api, "ana", Password);
        var session = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, user.Open, net, TimeSpan.FromSeconds(30)), new MemoryStore());
        var client = new VocaRatingsClient(http, session);
        var none = CancellationToken.None;

        var publicSummary = await client.GetSummaryAsync(identity, none);
        var guestRate = await client.RateAsync(identity, 5, none);
        var guestMine = await client.GetMineAsync(identity, none);
        Check(publicSummary is { Ok: true, Value: { Count: 0, Average: null, IsCurrentVersion: true } } && guestRate.Outcome == RatingOutcome.SignedOut &&
            guestMine.Outcome == RatingOutcome.SignedOut && net.Requests.Count == 1 && !net.Requests[0].Token && await api.Count<LyricsRating>() == 0,
            "escritorio como invitado: lee las valoraciones públicas sin token y no envía nada al intentar valorar");

        await session.SignInAsync();
        await user.Finished;
        int before = net.Requests.Count;
        var rated = await client.RateAsync(identity, 5, none);
        var mine = await client.GetMineAsync(identity, none);
        var summary = await client.GetSummaryAsync(identity, none);
        var sent = net.Requests.Skip(before).ToArray();
        Check(session.State == AccountState.Authenticated && rated is { Ok: true, Value: 5 } && mine is { Ok: true, Value: 5 } &&
            summary.Value is { Count: 1, Average: 5 } && summary.Value.Distribution.SequenceEqual([0, 0, 0, 0, 1]) &&
            sent.Length == 3 && sent[0].Token && sent[1].Token && !sent[2].Token && net.Requests.All(r => r.Host == "localhost"),
            "escritorio con sesión: valora y lee su voto con el token; la consulta pública va sin token y todo viaja solo a Voca.Api");

        var invalid = await client.RateAsync(identity, 6, none);
        var mismatch = await client.RateAsync(identity with { ContentHash = ContentHash.Compute("otra cosa") }, 1, none);
        var missing = await client.RateAsync(identity with { TrackLyricsId = Guid.NewGuid() }, 1, none);
        Check(invalid.Outcome == RatingOutcome.Invalid && mismatch is { Outcome: RatingOutcome.Conflict, Reason: "contentMismatch" } &&
            missing.Outcome == RatingOutcome.NotFound && (await client.GetMineAsync(identity, none)).Value == 5,
            "escritorio: un hash local distinto da conflicto con su motivo y no cambia el voto guardado");

        net.Mode = NetworkMode.Down;
        var offline = await client.RateAsync(identity, 1, none);
        var offlineSummary = await client.GetSummaryAsync(identity, none);
        net.Mode = NetworkMode.ServerError;
        var failing = await client.DeleteAsync(identity, none);
        net.Mode = NetworkMode.Up;
        Check(offline.Outcome == RatingOutcome.Unavailable && offlineSummary.Outcome == RatingOutcome.Unavailable && failing.Outcome == RatingOutcome.Unavailable &&
            session.State == AccountState.Authenticated && await api.Any(db => db.LyricsRatings.Single().Stars == 5),
            "escritorio sin conexión o con el servidor caído: informa que no se guardó, sin cola ni cierre de sesión");

        using var canceled = new CancellationTokenSource();
        hook.Before = _ => { canceled.Cancel(); return Task.CompletedTask; };
        bool threw = false;
        try { await client.RateAsync(identity, 2, canceled.Token); }
        catch (OperationCanceledException) { threw = true; }
        hook.Before = null;
        Check(threw && await api.Any(db => db.LyricsRatings.Single().Stars == 5), "escritorio: una operación cancelada no informa ningún resultado");

        var reported = await client.ReportAsync(identity, "syncEarly", "  va adelantada  ", none);
        var reportedAgain = await client.ReportAsync(identity, "syncEarly", null, none);
        var badReport = await client.ReportAsync(identity, "no-existe", null, none);
        var second = await client.ReportAsync(identity, "other", null, none);
        var limited = await client.ReportAsync(identity, "incomplete", null, none);
        Check(reported.Ok && reportedAgain.Ok && badReport.Outcome == RatingOutcome.Invalid && second.Ok &&
            limited.Outcome == RatingOutcome.RateLimited && await api.Count<LyricsReport>() == 2 &&
            await api.Any(db => db.LyricsReports.AsEnumerable().Any(r => r.Category == ReportCategory.SyncEarly && r.Description == "va adelantada")),
            "escritorio: envía reportes y reconoce el límite de solicitudes");

        var refreshed = await client.RefreshAsync(identity.TrackId, none);
        Check(refreshed.Ok && refreshed.Value!.Single() == identity with { RevisionStatus = "contentHashed", AssociationStatus = "automaticMatch" },
            "escritorio: pedir la actualización devuelve las identidades vigentes del catálogo");

        var removed = await client.DeleteAsync(identity, none);
        Check(removed.Ok && (await client.GetMineAsync(identity, none)) is { Ok: true, Value: null } && await api.Count<LyricsRating>() == 0,
            "escritorio: quitar la valoración");

        // La cuenta cambia mientras la solicitud está en camino: el resultado no se informa como propio.
        hook.Before = async request => { if (request.Method == HttpMethod.Put) await session.SignOutAsync(); };
        var raced = await client.RateAsync(identity, 3, none);
        hook.Before = null;
        Check(!raced.Ok && raced.Outcome is RatingOutcome.SignedOut or RatingOutcome.AccountChanged && session.State == AccountState.Guest,
            "escritorio: si la sesión cambia durante la operación no se informa como guardada");

        // Sesión que el servidor deja de aceptar: la operación falla como sesión cerrada y la cuenta se actualiza sola.
        var again = new SimulatedUser(api, "ana", Password);
        var expiring = new AccountSession(new VocaAccountBackend(new Uri("https://localhost/"), http, again.Open, net, TimeSpan.FromSeconds(30)), new MemoryStore());
        var expiringClient = new VocaRatingsClient(http, expiring);
        await expiring.SignInAsync();
        await again.Finished;
        using (var scope = api.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<VocaUser>>();
            await users.DeleteAsync((await users.FindByNameAsync("ana"))!);
        }
        var rejected = await expiringClient.RateAsync(identity, 4, none);
        for (int i = 0; i < 100 && expiring.State == AccountState.Authenticated; i++) await Task.Delay(50);
        Check(rejected.Outcome == RatingOutcome.SignedOut && expiring.State != AccountState.Authenticated,
            "escritorio: una sesión rechazada por el servidor se informa como cerrada y la cuenta deja de figurar autenticada");
    }

    private sealed record Candidate(Guid Track, Guid Link, Guid Lyrics, Guid? Version, string ExternalId, string? Hash, double? Average, int Count,
        bool Recommended, string Status)
    {
        public string Route => $"/api/v1/track-lyrics/{Link}/versions/{Version}";

        public static Candidate Read(JsonNode node) => new(Guid.Empty, node["trackLyricsId"]!.GetValue<Guid>(), node["lyricsId"]!.GetValue<Guid>(),
            node["versionId"]?.GetValue<Guid>(), node["externalId"]!.GetValue<string>(), node["contentHash"]?.GetValue<string>(),
            node["rating"]!["average"]?.GetValue<double>(), node["rating"]!["count"]!.GetValue<int>(), node["rating"]!["recommended"]!.GetValue<bool>(),
            node["association"]!["status"]!.GetValue<string>())
        {
            Track = node.Parent?.Parent?["track"]?["id"]?.GetValue<Guid>() ?? node.Parent?.Parent?["trackId"]?.GetValue<Guid>() ?? Guid.Empty
        };
    }

    private static async Task Grant(Api api, string username, string role)
    {
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VocaUser>>();
        var result = await users.AddToRoleAsync((await users.FindByNameAsync(username))!, role);
        if (!result.Succeeded) throw new InvalidOperationException("no se pudo asignar el rol");
    }

    private static async Task Revoke(Api api, string username, string role)
    {
        using var scope = api.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<VocaUser>>();
        await users.RemoveFromRoleAsync((await users.FindByNameAsync(username))!, role);
    }

    private static int seeded;

    // Cuentas mínimas creadas directamente en la base, para reunir muchos votos sin pasar por el registro.
    private static async Task<Guid[]> SeedUsers(Api api, int count)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VocaDbContext>();
        var now = api.Time.GetUtcNow().UtcDateTime;
        var users = Enumerable.Range(0, count).Select(_ =>
        {
            string name = "votante" + Interlocked.Increment(ref seeded);
            return new VocaUser
            {
                UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = name + "@voca.test",
                NormalizedEmail = (name + "@voca.test").ToUpperInvariant(), EmailConfirmed = true, CreatedAtUtc = now, UpdatedAtUtc = now,
                SecurityStamp = Guid.NewGuid().ToString("N")
            };
        }).ToArray();
        db.Users.AddRange(users);
        await db.SaveChangesAsync();
        return [.. users.Select(u => u.Id)];
    }

    private static async Task Seed(Api api, Candidate candidate, IEnumerable<int> stars)
    {
        var votes = stars.ToArray();
        var users = await SeedUsers(api, votes.Length);
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VocaDbContext>();
        var now = api.Time.GetUtcNow().UtcDateTime;
        db.LyricsRatings.AddRange(votes.Select((value, index) => new LyricsRating
        {
            Id = Guid.CreateVersion7(), UserId = users[index], TrackLyricsId = candidate.Link, LyricsVersionId = candidate.Version!.Value,
            Stars = value, CreatedAtUtc = now, UpdatedAtUtc = now
        }));
        await db.SaveChangesAsync();
    }

    // Un proveedor que no entrega contenido: sus versiones no tienen hash.
    private sealed class HashlessProvider : ILyricsProvider
    {
        public string Name => "opaque";
        public Task<IReadOnlyList<LyricsCandidate>> SearchAsync(TrackSearchRequest request, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LyricsCandidate>>([new("opaque", "op-1", "Tema", "Banda", null, null,
                LyricsFormat.Lrc, true, ContentHash: null, ExternalRevision: null)]);
    }

    // Permite intervenir justo antes de que una solicitud del escritorio salga hacia la API.
    private sealed class Hook(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public Func<HttpRequestMessage, Task>? Before { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (Before is { } before) await before(request);
            token.ThrowIfCancellationRequested();
            return await base.SendAsync(request, token);
        }

        protected override void Dispose(bool disposing) { }
    }
}
