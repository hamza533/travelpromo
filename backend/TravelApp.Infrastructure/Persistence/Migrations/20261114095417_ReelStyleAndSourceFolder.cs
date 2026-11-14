using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReelStyleAndSourceFolder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReelStyle",
                table: "Campaigns",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Videos");

            migrationBuilder.AddColumn<Guid>(
                name: "SourceFolderId",
                table: "Campaigns",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_SourceFolderId",
                table: "Campaigns",
                column: "SourceFolderId");

            migrationBuilder.AddForeignKey(
                name: "FK_Campaigns_Folders_SourceFolderId",
                table: "Campaigns",
                column: "SourceFolderId",
                principalTable: "Folders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Campaigns_Folders_SourceFolderId",
                table: "Campaigns");

            migrationBuilder.DropIndex(
                name: "IX_Campaigns_SourceFolderId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "ReelStyle",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "SourceFolderId",
                table: "Campaigns");
        }
    }
}
