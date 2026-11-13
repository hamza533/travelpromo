using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PriceBasis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PriceBasis",
                table: "Tours",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "PerPerson");

            migrationBuilder.AddColumn<string>(
                name: "PriceBasis",
                table: "Campaigns",
                type: "character varying(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "PerPerson");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PriceBasis",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "PriceBasis",
                table: "Campaigns");
        }
    }
}
