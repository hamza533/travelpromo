using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WhatsAppAssistant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssistantNotes",
                table: "Tours",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Departures",
                table: "Tours",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "Exclusions",
                table: "Tours",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<List<string>>(
                name: "Inclusions",
                table: "Tours",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AddColumn<string>(
                name: "AfterHoursMessage",
                table: "AgencyWhatsAppSettings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssistantMode",
                table: "AgencyWhatsAppSettings",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Off");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "ClosesAt",
                table: "AgencyWhatsAppSettings",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HandoverMessage",
                table: "AgencyWhatsAppSettings",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KnowledgeText",
                table: "AgencyWhatsAppSettings",
                type: "character varying(10000)",
                maxLength: 10000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxAiRepliesBeforeHandover",
                table: "AgencyWhatsAppSettings",
                type: "integer",
                nullable: false,
                defaultValue: 8);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyByEmailOnHandover",
                table: "AgencyWhatsAppSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "OpenDays",
                table: "AgencyWhatsAppSettings",
                type: "integer",
                nullable: false,
                defaultValue: 127);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "OpensAt",
                table: "AgencyWhatsAppSettings",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "VoiceNotesEnabled",
                table: "AgencyWhatsAppSettings",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "UseForChat",
                table: "AgencyAiSettings",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssistantNotes",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "Departures",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "Exclusions",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "Inclusions",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "AfterHoursMessage",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "AssistantMode",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "ClosesAt",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "HandoverMessage",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "KnowledgeText",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "MaxAiRepliesBeforeHandover",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "NotifyByEmailOnHandover",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "OpenDays",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "OpensAt",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "VoiceNotesEnabled",
                table: "AgencyWhatsAppSettings");

            migrationBuilder.DropColumn(
                name: "UseForChat",
                table: "AgencyAiSettings");
        }
    }
}
