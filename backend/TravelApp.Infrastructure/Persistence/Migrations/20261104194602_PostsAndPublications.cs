using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostsAndPublications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Order matters: create the new tables, copy the old variants into them, and only
            // then drop the old table/columns (EF scaffolds the drops first, which loses the data).

            migrationBuilder.CreateTable(
                name: "Posts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    GenerationRound = table.Column<int>(type: "integer", nullable: false),
                    Format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Concept = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Headline = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Caption = table.Column<string>(type: "character varying(2200)", maxLength: 2200, nullable: false),
                    Hashtags = table.Column<List<string>>(type: "text[]", nullable: false),
                    SearchKeywords = table.Column<List<string>>(type: "text[]", nullable: false),
                    AiScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    AiRationale = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Assets = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Posts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Posts_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Posts_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Publications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    PostId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetaAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Platforms = table.Column<int>(type: "integer", nullable: false),
                    Caption = table.Column<string>(type: "character varying(2600)", maxLength: 2600, nullable: false),
                    CreateAd = table.Column<bool>(type: "boolean", nullable: false),
                    DailyBudget = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    ScheduledForUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    FacebookPostId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    InstagramMediaId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    MetaAdId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DispatchedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Publications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Publications_MetaAccounts_MetaAccountId",
                        column: x => x.MetaAccountId,
                        principalTable: "MetaAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Publications_Posts_PostId",
                        column: x => x.PostId,
                        principalTable: "Posts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Posts_AgencyId_Status_SavedAt",
                table: "Posts",
                columns: new[] { "AgencyId", "Status", "SavedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Posts_CampaignId_GenerationRound",
                table: "Posts",
                columns: new[] { "CampaignId", "GenerationRound" });

            migrationBuilder.CreateIndex(
                name: "IX_Publications_AgencyId_ScheduledForUtc",
                table: "Publications",
                columns: new[] { "AgencyId", "ScheduledForUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Publications_MetaAccountId",
                table: "Publications",
                column: "MetaAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Publications_PostId",
                table: "Publications",
                column: "PostId");

            migrationBuilder.CreateIndex(
                name: "IX_Publications_Status_ScheduledForUtc",
                table: "Publications",
                columns: new[] { "Status", "ScheduledForUtc" });

            // ── Data: every video variant becomes a draft Reel post ──────────────────────────
            // Their files live outside media storage, so the assets keep the original URLs
            // (ExternalUrl) and don't count toward the quota.
            migrationBuilder.Sql("""
                INSERT INTO "Posts" ("Id", "AgencyId", "CampaignId", "GenerationRound", "Format", "Concept",
                    "Headline", "Caption", "Hashtags", "SearchKeywords", "AiScore", "AiRationale", "DurationSeconds",
                    "Status", "CreatedAt", "UpdatedAt", "SavedAt", "Assets")
                SELECT v."Id", c."AgencyId", v."CampaignId", v."GenerationRound", 'Reel', v."Concept",
                    v."Hook", v."Caption", v."Hashtags", v."SearchKeywords", v."AiScore", v."AiRationale", v."DurationSeconds",
                    CASE WHEN v."Id" = c."ApprovedVariantId" THEN 'Saved' ELSE 'Draft' END,
                    v."CreatedAt", v."CreatedAt",
                    CASE WHEN v."Id" = c."ApprovedVariantId" THEN c."UpdatedAt" END,
                    jsonb_build_array(jsonb_build_object('Role', 'Video', 'Order', 0, 'MediaFileId', NULL, 'ExternalUrl', v."VideoUrl"))
                    || CASE WHEN v."ThumbnailUrl" IS NOT NULL
                            THEN jsonb_build_array(jsonb_build_object('Role', 'Thumbnail', 'Order', 0, 'MediaFileId', NULL, 'ExternalUrl', v."ThumbnailUrl"))
                            ELSE '[]'::jsonb END
                FROM "VideoVariants" v
                JOIN "Campaigns" c ON c."Id" = v."CampaignId";
                """);

            // Approval/publishing moved to posts; those campaigns are simply back in review.
            migrationBuilder.Sql("""
                UPDATE "Campaigns" SET "Status" = 'AwaitingReview' WHERE "Status" IN ('Approved', 'Published');
                """);

            migrationBuilder.DropTable(
                name: "VideoVariants");

            migrationBuilder.DropColumn(
                name: "ApprovedVariantId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "FacebookPostId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "InstagramMediaId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "MetaAdId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "Campaigns");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Publications");

            migrationBuilder.DropTable(
                name: "Posts");

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedVariantId",
                table: "Campaigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FacebookPostId",
                table: "Campaigns",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstagramMediaId",
                table: "Campaigns",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MetaAdId",
                table: "Campaigns",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedAt",
                table: "Campaigns",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VideoVariants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AiRationale = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AiScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    Caption = table.Column<string>(type: "character varying(2200)", maxLength: 2200, nullable: false),
                    Concept = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DurationSeconds = table.Column<int>(type: "integer", nullable: true),
                    GenerationRound = table.Column<int>(type: "integer", nullable: false),
                    Hashtags = table.Column<List<string>>(type: "text[]", nullable: false),
                    Hook = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    SearchKeywords = table.Column<List<string>>(type: "text[]", nullable: false),
                    ThumbnailUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    VideoUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VideoVariants_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VideoVariants_CampaignId_GenerationRound",
                table: "VideoVariants",
                columns: new[] { "CampaignId", "GenerationRound" });
        }
    }
}
