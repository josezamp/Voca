using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Voca.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Lyrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Artist = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Album = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lyrics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tracks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Artist = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Album = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    DurationMs = table.Column<int>(type: "int", nullable: true),
                    NormalizedTitle = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    NormalizedArtist = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LyricsCheckedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tracks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LyricsVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LyricsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Format = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(35)", maxLength: 35, nullable: true),
                    IsSynchronized = table.Column<bool>(type: "bit", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ExternalRevision = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RevisionStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LyricsVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LyricsVersions_Lyrics_LyricsId",
                        column: x => x.LyricsId,
                        principalTable: "Lyrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrackSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackSources_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrackLyrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LyricsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LyricsVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    MatchMethod = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DurationDifferenceMs = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrackLyrics", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrackLyrics_LyricsVersions_LyricsVersionId",
                        column: x => x.LyricsVersionId,
                        principalTable: "LyricsVersions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TrackLyrics_Lyrics_LyricsId",
                        column: x => x.LyricsId,
                        principalTable: "Lyrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TrackLyrics_Tracks_TrackId",
                        column: x => x.TrackId,
                        principalTable: "Tracks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Lyrics_SourceType_Provider_ExternalId",
                table: "Lyrics",
                columns: new[] { "SourceType", "Provider", "ExternalId" },
                unique: true,
                filter: "[Provider] IS NOT NULL AND [ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsVersions_LyricsId_ContentHash",
                table: "LyricsVersions",
                columns: new[] { "LyricsId", "ContentHash" },
                unique: true,
                filter: "[ContentHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsVersions_LyricsId_VersionNumber",
                table: "LyricsVersions",
                columns: new[] { "LyricsId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackLyrics_LyricsId",
                table: "TrackLyrics",
                column: "LyricsId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackLyrics_LyricsVersionId",
                table: "TrackLyrics",
                column: "LyricsVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TrackLyrics_TrackId_LyricsId",
                table: "TrackLyrics",
                columns: new[] { "TrackId", "LyricsId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tracks_NormalizedArtist_NormalizedTitle",
                table: "Tracks",
                columns: new[] { "NormalizedArtist", "NormalizedTitle" });

            migrationBuilder.CreateIndex(
                name: "IX_TrackSources_Provider_ExternalId",
                table: "TrackSources",
                columns: new[] { "Provider", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrackSources_TrackId",
                table: "TrackSources",
                column: "TrackId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrackLyrics");

            migrationBuilder.DropTable(
                name: "TrackSources");

            migrationBuilder.DropTable(
                name: "LyricsVersions");

            migrationBuilder.DropTable(
                name: "Tracks");

            migrationBuilder.DropTable(
                name: "Lyrics");
        }
    }
}
