using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppOneConnectedNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WhatsAppAccounts_AgencyId",
                table: "WhatsAppAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppAccounts_AgencyId",
                table: "WhatsAppAccounts",
                column: "AgencyId",
                unique: true,
                filter: "\"Status\" = 'Connected'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WhatsAppAccounts_AgencyId",
                table: "WhatsAppAccounts");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppAccounts_AgencyId",
                table: "WhatsAppAccounts",
                column: "AgencyId",
                unique: true);
        }
    }
}
