using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiGeneratedVideo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GeneratedForCampaignId",
                table: "MediaAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAiGenerated",
                table: "MediaAssets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "AiClipsMonth",
                table: "Campaigns",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AiClipsReserved",
                table: "Campaigns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MonthlyAiClipLimit",
                table: "Agencies",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.CreateTable(
                name: "AiVideoUsages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    ClipsUsed = table.Column<int>(type: "integer", nullable: false),
                    ClipsGenerated = table.Column<int>(type: "integer", nullable: false),
                    SecondsGenerated = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiVideoUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiVideoUsages_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiVideoUsages_AgencyId_Month",
                table: "AiVideoUsages",
                columns: new[] { "AgencyId", "Month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiVideoUsages");

            migrationBuilder.DropColumn(
                name: "GeneratedForCampaignId",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "IsAiGenerated",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "AiClipsMonth",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "AiClipsReserved",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "MonthlyAiClipLimit",
                table: "Agencies");
        }
    }
}
