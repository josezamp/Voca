using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Voca.Api.Domain;

namespace Voca.Api.Infrastructure.Persistence;

// Además del catálogo, contiene las tablas de ASP.NET Core Identity (usuarios, roles, claims) y las de
// OpenIddict (clientes, autorizaciones y tokens), que son las sesiones revocables.
public sealed class VocaDbContext(DbContextOptions<VocaDbContext> options)
    : IdentityDbContext<VocaUser, IdentityRole<Guid>, Guid>(options)
{
    private const string ExactCollation = "Latin1_General_100_BIN2";

    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<TrackSource> TrackSources => Set<TrackSource>();
    public DbSet<Lyrics> Lyrics => Set<Lyrics>();
    public DbSet<LyricsVersion> LyricsVersions => Set<LyricsVersion>();
    public DbSet<TrackLyrics> TrackLyrics => Set<TrackLyrics>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<VocaUser>(user =>
        {
            user.ToTable("Users");
            user.Property(u => u.DisplayName).HasMaxLength(FieldLimits.DisplayName);
            user.Property(u => u.Status).HasConversion<string>().HasMaxLength(FieldLimits.Enum);
            user.Property(u => u.TermsVersion).HasMaxLength(FieldLimits.Enum);
            // Identity ya exige nombres únicos; el correo también lo es en la base, no solo en la validación.
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
        });
        model.Entity<IdentityRole<Guid>>().ToTable("Roles");
        model.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        model.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        model.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        model.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");
        model.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
        model.UseOpenIddict();

        model.Entity<Track>(track =>
        {
            track.ToTable("Tracks");
            track.Property(t => t.Title).HasMaxLength(FieldLimits.Text).IsRequired();
            track.Property(t => t.Artist).HasMaxLength(FieldLimits.Text).IsRequired();
            track.Property(t => t.Album).HasMaxLength(FieldLimits.Text);
            track.Property(t => t.NormalizedTitle).HasMaxLength(FieldLimits.Text).IsRequired();
            track.Property(t => t.NormalizedArtist).HasMaxLength(FieldLimits.Text).IsRequired();
            track.HasIndex(t => new { t.NormalizedArtist, t.NormalizedTitle });
        });

        model.Entity<TrackSource>(source =>
        {
            source.ToTable("TrackSources");
            source.Property(s => s.Provider).HasMaxLength(FieldLimits.Provider).IsRequired();
            source.Property(s => s.ExternalId).HasMaxLength(FieldLimits.ExternalId).IsRequired();
            source.HasIndex(s => new { s.Provider, s.ExternalId }).IsUnique();
            source.HasOne(s => s.Track).WithMany(t => t.Sources).HasForeignKey(s => s.TrackId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Lyrics>(lyrics =>
        {
            lyrics.ToTable("Lyrics");
            lyrics.Property(l => l.SourceType).HasConversion<string>().HasMaxLength(FieldLimits.Enum);
            lyrics.Property(l => l.Provider).HasMaxLength(FieldLimits.Provider);
            lyrics.Property(l => l.ExternalId).HasMaxLength(FieldLimits.ExternalId);
            lyrics.Property(l => l.Title).HasMaxLength(FieldLimits.Text);
            lyrics.Property(l => l.Artist).HasMaxLength(FieldLimits.Text);
            lyrics.Property(l => l.Album).HasMaxLength(FieldLimits.Text);
            // Una referencia externa se registra una sola vez aunque la encuentren muchas pistas.
            lyrics.HasIndex(l => new { l.SourceType, l.Provider, l.ExternalId }).IsUnique()
                .HasFilter("[Provider] IS NOT NULL AND [ExternalId] IS NOT NULL");
        });

        model.Entity<LyricsVersion>(version =>
        {
            version.ToTable("LyricsVersions");
            version.Property(v => v.Format).HasConversion<string>().HasMaxLength(FieldLimits.Enum);
            version.Property(v => v.RevisionStatus).HasConversion<string>().HasMaxLength(FieldLimits.Enum);
            version.Property(v => v.Language).HasMaxLength(35);
            version.Property(v => v.ContentHash).HasMaxLength(80);
            version.Property(v => v.ExternalRevision).HasMaxLength(FieldLimits.ExternalId);
            version.HasIndex(v => new { v.LyricsId, v.VersionNumber }).IsUnique();
            version.HasIndex(v => new { v.LyricsId, v.ContentHash }).IsUnique().HasFilter("[ContentHash] IS NOT NULL");
            version.HasOne(v => v.Lyrics).WithMany(l => l.Versions).HasForeignKey(v => v.LyricsId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<TrackLyrics>(link =>
        {
            link.ToTable("TrackLyrics");
            link.Property(l => l.Status).HasConversion<string>().HasMaxLength(FieldLimits.Enum);
            link.Property(l => l.MatchMethod).HasMaxLength(FieldLimits.Enum).IsRequired();
            link.HasIndex(l => new { l.TrackId, l.LyricsId }).IsUnique();
            link.HasIndex(l => l.LyricsId);
            link.HasOne(l => l.Track).WithMany(t => t.Lyrics).HasForeignKey(l => l.TrackId).OnDelete(DeleteBehavior.Cascade);
            link.HasOne(l => l.Lyrics).WithMany().HasForeignKey(l => l.LyricsId).OnDelete(DeleteBehavior.Cascade);
            // SQL Server no admite dos rutas de borrado en cascada hacia la misma fila.
            link.HasOne(l => l.LyricsVersion).WithMany().HasForeignKey(l => l.LyricsVersionId).OnDelete(DeleteBehavior.NoAction);
        });

        // Los identificadores externos distinguen mayúsculas (dos videos de YouTube pueden diferir solo en eso),
        // pero la intercalación por defecto de SQL Server no: se compara byte a byte.
        if (Database.IsSqlServer())
        {
            model.Entity<TrackSource>().Property(s => s.ExternalId).UseCollation(ExactCollation);
            model.Entity<Lyrics>().Property(l => l.ExternalId).UseCollation(ExactCollation);
        }

        // Las fechas se guardan y se leen siempre como UTC.
        var utc = new ValueConverter<DateTime, DateTime>(v => DateTime.SpecifyKind(v, DateTimeKind.Utc),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        var utcNullable = new ValueConverter<DateTime?, DateTime?>(v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
        foreach (var property in model.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            if (property.ClrType == typeof(DateTime)) property.SetValueConverter(utc);
            else if (property.ClrType == typeof(DateTime?)) property.SetValueConverter(utcNullable);
        }
    }
}

public static class FieldLimits
{
    public const int Text = 300;
    public const int Provider = 32;
    public const int ExternalId = 64;
    public const int Enum = 32;
    public const int DisplayName = 50;
}

// Solo para `dotnet ef migrations add` y `migrations script`: ninguno de los dos abre la conexión.
internal sealed class DesignTimeVocaDbContextFactory : IDesignTimeDbContextFactory<VocaDbContext>
{
    public VocaDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<VocaDbContext>()
        .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=VocaDesignTime;Trusted_Connection=True").Options);
}
