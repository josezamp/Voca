using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Voca.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrackMetadataConflicts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MetadataConflictCount",
                table: "Tracks",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MetadataConflictCount",
                table: "Tracks");
        }
    }
}
