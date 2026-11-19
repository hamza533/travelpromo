using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppInbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WhatsAppAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    WabaId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PhoneNumberId = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DisplayPhoneNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    VerifiedName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    QualityRating = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ProtectedAccessToken = table.Column<string>(type: "text", nullable: false),
                    TokenExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProtectedRegistrationPin = table.Column<string>(type: "text", nullable: true),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    LastError = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ConnectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConnectedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DisconnectedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    HistorySyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppAccounts_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WhatsAppConversations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    WhatsAppAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerUserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PreviousCustomerUserIds = table.Column<List<string>>(type: "text[]", nullable: false),
                    CustomerPhone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CustomerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    LastInboundAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastMessageAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastMessagePreview = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    UnreadCount = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AssignedUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AiPaused = table.Column<bool>(type: "boolean", nullable: false),
                    AiPausedReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AiRepliesSinceHuman = table.Column<int>(type: "integer", nullable: false),
                    HandoverAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    HandoverReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SourceTourId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourcePostId = table.Column<Guid>(type: "uuid", nullable: true),
                    SourcePaidAdId = table.Column<Guid>(type: "uuid", nullable: true),
                    CtwaClid = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LeadStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FollowUpOptIn = table.Column<bool>(type: "boolean", nullable: false),
                    OptedOutAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AssistantDueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AssistantClaimedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Lead = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppConversations_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WhatsAppConversations_WhatsAppAccounts_WhatsAppAccountId",
                        column: x => x.WhatsAppAccountId,
                        principalTable: "WhatsAppAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WhatsAppMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Wamid = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Direction = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Author = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    AuthorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Text = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    Transcript = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                    MediaId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MediaMime = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MediaFileId = table.Column<Guid>(type: "uuid", nullable: true),
                    Referral = table.Column<string>(type: "jsonb", nullable: true),
                    Status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Billable = table.Column<bool>(type: "boolean", nullable: true),
                    PricingCategory = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    AiMeta = table.Column<string>(type: "jsonb", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WhatsAppMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WhatsAppMessages_MediaFiles_MediaFileId",
                        column: x => x.MediaFileId,
                        principalTable: "MediaFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WhatsAppMessages_WhatsAppConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "WhatsAppConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppAccounts_AgencyId",
                table: "WhatsAppAccounts",
                column: "AgencyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppAccounts_PhoneNumberId",
                table: "WhatsAppAccounts",
                column: "PhoneNumberId",
                unique: true,
                filter: "\"Status\" = 'Connected'");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppConversations_AgencyId_LastMessageAt",
                table: "WhatsAppConversations",
                columns: new[] { "AgencyId", "LastMessageAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppConversations_AssistantDueAt",
                table: "WhatsAppConversations",
                column: "AssistantDueAt",
                filter: "\"AssistantDueAt\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppConversations_WhatsAppAccountId_CustomerUserId",
                table: "WhatsAppConversations",
                columns: new[] { "WhatsAppAccountId", "CustomerUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppMessages_AgencyId_CreatedAt",
                table: "WhatsAppMessages",
                columns: new[] { "AgencyId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppMessages_ConversationId_SentAt",
                table: "WhatsAppMessages",
                columns: new[] { "ConversationId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppMessages_MediaFileId",
                table: "WhatsAppMessages",
                column: "MediaFileId");

            migrationBuilder.CreateIndex(
                name: "IX_WhatsAppMessages_Wamid",
                table: "WhatsAppMessages",
                column: "Wamid",
                unique: true,
                filter: "\"Wamid\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WhatsAppMessages");

            migrationBuilder.DropTable(
                name: "WhatsAppConversations");

            migrationBuilder.DropTable(
                name: "WhatsAppAccounts");
        }
    }
}
