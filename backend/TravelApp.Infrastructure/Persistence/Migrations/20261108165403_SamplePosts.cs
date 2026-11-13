using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SamplePosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<Guid>>(
                name: "SampleIds",
                table: "Campaigns",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.CreateTable(
                name: "SamplePosts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Scope = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: true),
                    Format = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FileIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    ExampleCaption = table.Column<string>(type: "character varying(2200)", maxLength: 2200, nullable: true),
                    Status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    StyleNotes = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    Pace = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    TextDensity = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    MusicMood = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    Error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SamplePosts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SamplePosts_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SamplePosts_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SamplePosts_AgencyId_Format",
                table: "SamplePosts",
                columns: new[] { "AgencyId", "Format" },
                unique: true,
                filter: "\"Scope\" = 'Agency'");

            migrationBuilder.CreateIndex(
                name: "IX_SamplePosts_AgencyId_Scope_CreatedAt",
                table: "SamplePosts",
                columns: new[] { "AgencyId", "Scope", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SamplePosts_CampaignId",
                table: "SamplePosts",
                column: "CampaignId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SamplePosts");

            migrationBuilder.DropColumn(
                name: "SampleIds",
                table: "Campaigns");
        }
    }
}
