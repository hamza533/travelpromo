using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ToursAndMediaLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<Guid>>(
                name: "PinnedMediaAssetIds",
                table: "Campaigns",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'::uuid[]");

            migrationBuilder.AddColumn<string>(
                name: "SourcingMode",
                table: "Campaigns",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "StockOnly"); // every existing campaign was made from stock footage

            migrationBuilder.AddColumn<Guid>(
                name: "TourId",
                table: "Campaigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MediaAssets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    OriginalFileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    AiTags = table.Column<List<string>>(type: "text[]", nullable: false),
                    AiDescription = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Embedding = table.Column<float[]>(type: "real[]", nullable: true),
                    FileId = table.Column<Guid>(type: "uuid", nullable: false),
                    PosterFileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Width = table.Column<int>(type: "integer", nullable: true),
                    Height = table.Column<int>(type: "integer", nullable: true),
                    DurationSeconds = table.Column<double>(type: "double precision", nullable: true),
                    ProcessingError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaAssets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaAssets_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MediaAssets_MediaFiles_FileId",
                        column: x => x.FileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MediaAssets_MediaFiles_PosterFileId",
                        column: x => x.PosterFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Tours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Destination = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DurationDays = table.Column<int>(type: "integer", nullable: false),
                    PriceFrom = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    Itinerary = table.Column<string>(type: "text", nullable: false),
                    Highlights = table.Column<List<string>>(type: "text[]", nullable: false),
                    TargetAudience = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tours_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_TourId",
                table: "Campaigns",
                column: "TourId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_AgencyId_Status_CreatedAt",
                table: "MediaAssets",
                columns: new[] { "AgencyId", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_FileId",
                table: "MediaAssets",
                column: "FileId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_PosterFileId",
                table: "MediaAssets",
                column: "PosterFileId");

            migrationBuilder.CreateIndex(
                name: "IX_Tours_AgencyId_UpdatedAt",
                table: "Tours",
                columns: new[] { "AgencyId", "UpdatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Campaigns_Tours_TourId",
                table: "Campaigns",
                column: "TourId",
                principalTable: "Tours",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Seed the catalog: one tour per distinct package (agency + title + destination), with the
            // details of its most recent campaign, and link the campaigns to it.
            migrationBuilder.Sql("""
                WITH latest AS (
                    SELECT DISTINCT ON ("AgencyId", lower("Title"), lower("Destination"))
                           "AgencyId", "Title", "Destination", "DurationDays", "PriceFrom", "Currency",
                           "Itinerary", "Highlights", "TargetAudience", "CreatedAt", "UpdatedAt"
                    FROM "Campaigns"
                    ORDER BY "AgencyId", lower("Title"), lower("Destination"), "UpdatedAt" DESC
                )
                INSERT INTO "Tours" ("Id", "AgencyId", "Title", "Destination", "DurationDays", "PriceFrom", "Currency",
                                     "Itinerary", "Highlights", "TargetAudience", "CreatedAt", "UpdatedAt")
                SELECT gen_random_uuid(), "AgencyId", "Title", "Destination", "DurationDays", "PriceFrom", "Currency",
                       "Itinerary", "Highlights", "TargetAudience", "CreatedAt", "UpdatedAt"
                FROM latest;

                UPDATE "Campaigns" c
                SET "TourId" = t."Id"
                FROM "Tours" t
                WHERE t."AgencyId" = c."AgencyId"
                  AND lower(t."Title") = lower(c."Title")
                  AND lower(t."Destination") = lower(c."Destination");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Campaigns_Tours_TourId",
                table: "Campaigns");

            migrationBuilder.DropTable(
                name: "MediaAssets");

            migrationBuilder.DropTable(
                name: "Tours");

            migrationBuilder.DropIndex(
                name: "IX_Campaigns_TourId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PinnedMediaAssetIds",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "SourcingMode",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "TourId",
                table: "Campaigns");
        }
    }
}
