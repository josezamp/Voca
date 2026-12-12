using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Voca.Api.Common;
using Voca.Api.Domain;
using Voca.Api.Features.Accounts;
using Voca.Api.Infrastructure.Authentication;
using Voca.Api.Infrastructure.Persistence;

namespace Voca.Api.Features.Moderation;

public sealed record VerificationRequest(Guid? VersionId);

public sealed record VerificationResponse(Guid TrackLyricsId, Guid? VersionId, AssociationStatus Status, DateTime? VerifiedAtUtc);

public sealed record ModerationReportResponse(Guid Id, Guid TrackId, Guid TrackLyricsId, Guid VersionId, bool IsCurrentVersion,
    ReportCategory Category, string? Description, ReportStatus Status, DateTime CreatedAtUtc, Guid? ReporterId);

public sealed record ModerationReportsResponse(IReadOnlyList<ModerationReportResponse> Reports);

// Operaciones mínimas de moderación: verificar una asociación y leer los reportes. No hay panel ni acciones
// automáticas. Solo responden a cuentas que hoy tienen el rol Moderator o Administrator.
public static class ModerationEndpoints
{
    private const int MaxReports = 100;

    public static void MapModeration(this IEndpointRouteBuilder v1)
    {
        var group = v1.MapGroup("/moderation").WithTags("Moderation").RequireAuthorization(VocaAuth.ModeratorPolicy)
            .RequireRateLimiting(ApiSecurity.ReadPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        group.MapPut("/track-lyrics/{associationId:guid}/verification", VerifyAsync).WithName("VerifyAssociation")
            .WithSummary("Marca como verificada la versión actualmente asociada a la grabación.")
            .WithDescription("`versionId` debe ser la versión actual de la asociación; si cambió, responde 409. Queda registrado " +
                "quién verificó y cuándo. Una versión nueva del proveedor retira la verificación.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        group.MapDelete("/track-lyrics/{associationId:guid}/verification", UnverifyAsync).WithName("UnverifyAssociation")
            .WithSummary("Retira la verificación de una asociación.").ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/reports", ListReportsAsync).WithName("ListReports")
            .WithSummary("Lista los reportes de problemas, del más reciente al más antiguo.")
            .WithDescription("`status` filtra por open (predeterminado) o closed; `take` admite hasta 100.")
            .ProducesValidationProblem();
    }

    private static async Task<Results<Ok<VerificationResponse>, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult>> VerifyAsync(
        Guid associationId, VerificationRequest? request, ClaimsPrincipal principal, AccountService accounts, VocaDbContext db,
        TimeProvider time, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        if (!await accounts.IsModeratorAsync(user)) return Forbidden();
        if (request?.VersionId is not { } versionId)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["versionId"] = ["Indicá la versión que revisaste."] },
                title: "Verificación inválida.");
        if (!await db.TrackLyrics.AnyAsync(l => l.Id == associationId, cancellationToken)) return Missing();
        var now = time.GetUtcNow().UtcDateTime;
        // La condición sobre la versión va en la misma sentencia: si el catálogo la cambió en el medio, no verifica nada.
        int updated = await db.TrackLyrics.Where(l => l.Id == associationId && l.LyricsVersionId == versionId)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, AssociationStatus.Verified)
                .SetProperty(l => l.VerifiedByUserId, (Guid?)user.Id).SetProperty(l => l.VerifiedAtUtc, (DateTime?)now)
                .SetProperty(l => l.UpdatedAtUtc, now), cancellationToken);
        if (updated == 0)
            return TypedResults.Problem(title: "La asociación ya apunta a otra versión. Revisá la versión actual.", statusCode: StatusCodes.Status409Conflict);
        logs.CreateLogger("Voca.Api.Moderation").LogInformation("Asociación {TrackLyricsId} verificada por {UserId}", associationId, user.Id);
        return TypedResults.Ok(new VerificationResponse(associationId, versionId, AssociationStatus.Verified, now));
    }

    private static async Task<Results<Ok<VerificationResponse>, UnauthorizedHttpResult, ProblemHttpResult>> UnverifyAsync(Guid associationId,
        ClaimsPrincipal principal, AccountService accounts, VocaDbContext db, TimeProvider time, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        if (!await accounts.IsModeratorAsync(user)) return Forbidden();
        var now = time.GetUtcNow().UtcDateTime;
        await db.TrackLyrics.Where(l => l.Id == associationId && l.Status == AssociationStatus.Verified)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, AssociationStatus.AutomaticMatch)
                .SetProperty(l => l.VerifiedByUserId, (Guid?)null).SetProperty(l => l.VerifiedAtUtc, (DateTime?)null)
                .SetProperty(l => l.UpdatedAtUtc, now), cancellationToken);
        var link = await db.TrackLyrics.AsNoTracking().FirstOrDefaultAsync(l => l.Id == associationId, cancellationToken);
        if (link is null) return Missing();
        logs.CreateLogger("Voca.Api.Moderation").LogInformation("Verificación de {TrackLyricsId} retirada por {UserId}", associationId, user.Id);
        return TypedResults.Ok(new VerificationResponse(associationId, link.LyricsVersionId, link.Status, link.VerifiedAtUtc));
    }

    private static async Task<Results<Ok<ModerationReportsResponse>, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult>> ListReportsAsync(
        string? status, int? take, ClaimsPrincipal principal, AccountService accounts, VocaDbContext db, CancellationToken cancellationToken)
    {
        if (await accounts.FindActiveAsync(principal) is not { } user) return TypedResults.Unauthorized();
        if (!await accounts.IsModeratorAsync(user)) return Forbidden();
        var wanted = ReportStatus.Open;
        if (status is not null && (status.Length is 0 or > FieldLimits.Enum || char.IsAsciiDigit(status[0]) ||
            !Enum.TryParse(status, ignoreCase: true, out wanted) || !Enum.IsDefined(wanted)))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["status"] = ["Estado no admitido."] }, title: "Consulta inválida.");
        int limit = Math.Clamp(take ?? 50, 1, MaxReports);
        var rows = await (from report in db.LyricsReports.AsNoTracking()
                join link in db.TrackLyrics.AsNoTracking() on report.TrackLyricsId equals link.Id
                where report.Status == wanted
                orderby report.CreatedAtUtc descending, report.Id descending
                select new ModerationReportResponse(report.Id, link.TrackId, report.TrackLyricsId, report.LyricsVersionId,
                    link.LyricsVersionId == report.LyricsVersionId, report.Category, report.Description, report.Status,
                    report.CreatedAtUtc, report.UserId))
            .Take(limit).ToListAsync(cancellationToken);
        return TypedResults.Ok(new ModerationReportsResponse(rows));
    }

    private static ProblemHttpResult Missing() => TypedResults.Problem(title: "La asociación no existe.", statusCode: StatusCodes.Status404NotFound);

    // El token todavía lleva el rol, pero la cuenta ya no lo tiene: quitar un rol surte efecto enseguida.
    private static ProblemHttpResult Forbidden() =>
        TypedResults.Problem(title: "Tu cuenta no tiene permiso para esta operación.", statusCode: StatusCodes.Status403Forbidden);
}
