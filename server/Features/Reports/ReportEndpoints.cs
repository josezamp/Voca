using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Features.Accounts;
using Voca.Api.Features.Ratings;
using Voca.Api.Infrastructure.Authentication;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Reports;

public sealed record ReportRequest(string? Category, string? Description);

// Lo que ve quien envió el reporte. Los reportes no son públicos.
public sealed record ReportResponse(Guid Id, ReportCategory Category, ReportStatus Status, DateTime CreatedAtUtc);

// Reportes de problemas: una entidad aparte de las valoraciones. Un reporte no cambia la puntuación,
// no oculta la letra y no sanciona a nadie; queda para que lo lea una persona con rol de moderación.
public sealed class ReportService(VocaDbContext db, RatingService ratings, TimeProvider time)
{
    public static (ReportCategory? Category, string? Description, Dictionary<string, string[]> Errors) Validate(ReportRequest? request)
    {
        var errors = new Dictionary<string, string[]>();
        ReportCategory? category = request?.Category is { Length: > 0 and <= FieldLimits.Enum } text && !char.IsAsciiDigit(text[0]) &&
            Enum.TryParse<ReportCategory>(text, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : null;
        if (category is null) errors["category"] = ["Categoría de reporte no admitida."];
        string? description = null;
        if (request?.Description is { } raw)
        {
            description = raw.Length > FieldLimits.ReportDescription * 4 ? null : TextNormalizer.Clean(raw);
            if (description is null || description.Length > FieldLimits.ReportDescription)
                errors["description"] = [$"Máximo {FieldLimits.ReportDescription} caracteres."];
            else if (description.Length == 0) description = null;
        }
        return (category, description, errors);
    }

    // Created es false si esa persona ya había enviado el mismo aviso: se devuelve el existente, sin duplicar.
    public async Task<(ReportResponse? Report, bool Created)> CreateAsync(Guid userId, Guid associationId, Guid versionId,
        ReportCategory category, string? description, CancellationToken cancellationToken)
    {
        if (await ratings.FindAsync(associationId, versionId, cancellationToken) is null) return (null, false);
        Task<LyricsReport?> Find() => db.LyricsReports.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId &&
            r.TrackLyricsId == associationId && r.LyricsVersionId == versionId && r.Category == category, cancellationToken);
        if (await Find() is { } existing) return (Describe(existing), false);
        var report = new LyricsReport
        {
            Id = Guid.CreateVersion7(), UserId = userId, TrackLyricsId = associationId, LyricsVersionId = versionId,
            Category = category, Description = description, Status = ReportStatus.Open, CreatedAtUtc = time.GetUtcNow().UtcDateTime
        };
        db.LyricsReports.Add(report);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return (Describe(report), true);
        }
        catch (DbUpdateException)
        {
            db.Entry(report).State = EntityState.Detached;
            return await Find() is { } winner ? (Describe(winner), false) : throw new InvalidOperationException("No se pudo registrar el reporte.");
        }
    }

    private static ReportResponse Describe(LyricsReport report) => new(report.Id, report.Category, report.Status, report.CreatedAtUtc);
}

public static class ReportEndpoints
{
    public static void MapReports(this IEndpointRouteBuilder v1)
    {
        v1.MapPost(RatingEndpoints.Route + "/reports", CreateAsync).WithName("CreateReport").WithTags("Reports")
            .WithSummary("Reporta un problema en una versión para una grabación. Requiere cuenta.")
            .WithDescription("Categorías: wrongLyrics, syncEarly, syncLate, incomplete, wrongRecording, other. La descripción es " +
                "opcional (hasta 500 caracteres). Repetir el mismo reporte devuelve el existente. Los reportes no son públicos.")
            .RequireAuthorization(VocaAuth.UserPolicy).RequireRateLimiting(ApiSecurity.ReportsPolicy)
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<Results<Created<ReportResponse>, Ok<ReportResponse>, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult>> CreateAsync(
        Guid associationId, Guid versionId, ReportRequest? request, ClaimsPrincipal principal, AccountService accounts,
        ReportService reports, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        var (category, description, errors) = ReportService.Validate(request);
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors, title: "Reporte inválido.");
        var (report, created) = await reports.CreateAsync(user.Id, associationId, versionId, category!.Value, description, cancellationToken);
        if (report is null) return RatingEndpoints.NotFound();
        return created ? TypedResults.Created((string?)null, report) : TypedResults.Ok(report);
    }
}
