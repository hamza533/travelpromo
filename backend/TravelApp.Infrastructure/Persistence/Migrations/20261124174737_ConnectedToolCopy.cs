using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConnectedToolCopy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Origin",
                table: "Posts",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Generated");

            migrationBuilder.AddColumn<string>(
                name: "OriginToolName",
                table: "Posts",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CopySource",
                table: "Campaigns",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "Generated");

            migrationBuilder.AddColumn<string>(
                name: "CopyToolName",
                table: "Campaigns",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuppliedPosts",
                table: "Campaigns",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Origin",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "OriginToolName",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "CopySource",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "CopyToolName",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "SuppliedPosts",
                table: "Campaigns");
        }
    }
}
