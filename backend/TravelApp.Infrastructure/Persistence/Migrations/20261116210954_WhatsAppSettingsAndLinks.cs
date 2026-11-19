using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppSettingsAndLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RefCode",
                table: "Tours",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "");

            // Existing tours get the same code Tour.RefCodeFor computes: "T" + first 5 hex of md5(id).
            migrationBuilder.Sql("""UPDATE "Tours" SET "RefCode" = 'T' || upper(substr(md5("Id"::text), 1, 5));""");

            migrationBuilder.AddColumn<string>(
                name: "InstagramCaption",
                table: "Publications",
                type: "character varying(2600)",
                maxLength: 2600,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Agencies",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AgencyWhatsAppSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinksEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LinkMessageTemplate = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    StatusShareEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgencyWhatsAppSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgencyWhatsAppSettings_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tours_AgencyId_RefCode",
                table: "Tours",
                columns: new[] { "AgencyId", "RefCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgencyWhatsAppSettings_AgencyId",
                table: "AgencyWhatsAppSettings",
                column: "AgencyId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgencyWhatsAppSettings");

            migrationBuilder.DropIndex(
                name: "IX_Tours_AgencyId_RefCode",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "RefCode",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "InstagramCaption",
                table: "Publications");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Agencies");
        }
    }
}
