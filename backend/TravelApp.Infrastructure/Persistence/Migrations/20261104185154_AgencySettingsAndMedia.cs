using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgencySettingsAndMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LogoMediaFileId",
                table: "BrandKits",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowGenerativeVideo",
                table: "Agencies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CaptionLanguage",
                table: "Agencies",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "English");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Agencies",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "Agencies",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultCallToAction",
                table: "Agencies",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Book now");

            migrationBuilder.AddColumn<string>(
                name: "DefaultCurrency",
                table: "Agencies",
                type: "character(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.AddColumn<List<string>>(
                name: "DefaultHashtags",
                table: "Agencies",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Agencies",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "StorageQuotaBytes",
                table: "Agencies",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tagline",
                table: "Agencies",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimeZone",
                table: "Agencies",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "UTC");

            migrationBuilder.AddColumn<string>(
                name: "ToneOfVoice",
                table: "Agencies",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Friendly");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "Agencies",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<bool>(
                name: "UseEmojis",
                table: "Agencies",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "Agencies",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatsAppNumber",
                table: "Agencies",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MediaFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RelativePath = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: true),
                    Height = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFiles_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BrandKits_LogoMediaFileId",
                table: "BrandKits",
                column: "LogoMediaFileId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_AgencyId",
                table: "MediaFiles",
                column: "AgencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_RelativePath",
                table: "MediaFiles",
                column: "RelativePath",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BrandKits_MediaFiles_LogoMediaFileId",
                table: "BrandKits",
                column: "LogoMediaFileId",
                principalTable: "MediaFiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Existing agencies: the column default is year 1; start their history at creation instead.
            migrationBuilder.Sql("""UPDATE "Agencies" SET "UpdatedAt" = "CreatedAt";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BrandKits_MediaFiles_LogoMediaFileId",
                table: "BrandKits");

            migrationBuilder.DropTable(
                name: "MediaFiles");

            migrationBuilder.DropIndex(
                name: "IX_BrandKits_LogoMediaFileId",
                table: "BrandKits");

            migrationBuilder.DropColumn(
                name: "LogoMediaFileId",
                table: "BrandKits");

            migrationBuilder.DropColumn(
                name: "AllowGenerativeVideo",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "CaptionLanguage",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "DefaultCallToAction",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "DefaultCurrency",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "DefaultHashtags",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "StorageQuotaBytes",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Tagline",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "TimeZone",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "ToneOfVoice",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "UseEmojis",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "WhatsAppNumber",
                table: "Agencies");
        }
    }
}
