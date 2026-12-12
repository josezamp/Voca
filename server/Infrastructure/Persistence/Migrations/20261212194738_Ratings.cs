using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Voca.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Ratings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAtUtc",
                table: "TrackLyrics",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VerifiedByUserId",
                table: "TrackLyrics",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LyricsRatings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrackLyricsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LyricsVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stars = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LyricsRatings", x => x.Id);
                    table.CheckConstraint("CK_LyricsRatings_Stars", "[Stars] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_LyricsRatings_LyricsVersions_LyricsVersionId",
                        column: x => x.LyricsVersionId,
                        principalTable: "LyricsVersions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LyricsRatings_TrackLyrics_TrackLyricsId",
                        column: x => x.TrackLyricsId,
                        principalTable: "TrackLyrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LyricsRatings_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LyricsReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TrackLyricsId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LyricsVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LyricsReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LyricsReports_LyricsVersions_LyricsVersionId",
                        column: x => x.LyricsVersionId,
                        principalTable: "LyricsVersions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LyricsReports_TrackLyrics_TrackLyricsId",
                        column: x => x.TrackLyricsId,
                        principalTable: "TrackLyrics",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LyricsReports_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrackLyrics_VerifiedByUserId",
                table: "TrackLyrics",
                column: "VerifiedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsRatings_LyricsVersionId",
                table: "LyricsRatings",
                column: "LyricsVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsRatings_TrackLyricsId_LyricsVersionId_Stars",
                table: "LyricsRatings",
                columns: new[] { "TrackLyricsId", "LyricsVersionId", "Stars" });

            migrationBuilder.CreateIndex(
                name: "IX_LyricsRatings_UserId_TrackLyricsId_LyricsVersionId",
                table: "LyricsRatings",
                columns: new[] { "UserId", "TrackLyricsId", "LyricsVersionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LyricsReports_LyricsVersionId",
                table: "LyricsReports",
                column: "LyricsVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsReports_Status_CreatedAtUtc",
                table: "LyricsReports",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LyricsReports_TrackLyricsId",
                table: "LyricsReports",
                column: "TrackLyricsId");

            migrationBuilder.CreateIndex(
                name: "IX_LyricsReports_UserId_TrackLyricsId_LyricsVersionId_Category",
                table: "LyricsReports",
                columns: new[] { "UserId", "TrackLyricsId", "LyricsVersionId", "Category" },
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_TrackLyrics_Users_VerifiedByUserId",
                table: "TrackLyrics",
                column: "VerifiedByUserId",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TrackLyrics_Users_VerifiedByUserId",
                table: "TrackLyrics");

            migrationBuilder.DropTable(
                name: "LyricsRatings");

            migrationBuilder.DropTable(
                name: "LyricsReports");

            migrationBuilder.DropIndex(
                name: "IX_TrackLyrics_VerifiedByUserId",
                table: "TrackLyrics");

            migrationBuilder.DropColumn(
                name: "VerifiedAtUtc",
                table: "TrackLyrics");

            migrationBuilder.DropColumn(
                name: "VerifiedByUserId",
                table: "TrackLyrics");
        }
    }
}
