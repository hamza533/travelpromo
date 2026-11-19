using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppChatAds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdCaption",
                table: "Publications",
                type: "character varying(2600)",
                maxLength: 2600,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "AdCountries",
                table: "Publications",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            // Ads made before this targeted the United States only.
            migrationBuilder.Sql("""UPDATE "Publications" SET "AdCountries" = ARRAY['US'] WHERE "CreateAd";""");

            migrationBuilder.AddColumn<string>(
                name: "AdGoal",
                table: "Publications",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Reach");

            migrationBuilder.AddColumn<string>(
                name: "AdGreeting",
                table: "AgencyWhatsAppSettings",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ClickToChatAdsEnabled",
                table: "AgencyWhatsAppSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdCaption",
                table: "Publications");

            migrationBuilder.DropColumn(
                name: "AdCountries",
                table: "Publications");

            migrationBuilder.DropColumn(
                name: "AdGoal",
                table: "Publications");

            migrationBuilder.DropColumn(
                name: "AdGreeting",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "ClickToChatAdsEnabled",
                table: "AgencyWhatsAppSettings");
        }
    }
}
