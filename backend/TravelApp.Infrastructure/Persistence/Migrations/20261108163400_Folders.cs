using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Folders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FolderId",
                table: "Tours",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FolderId",
                table: "Posts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FolderId",
                table: "MediaAssets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Folders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Section = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Folders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Folders_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tours_AgencyId_FolderId",
                table: "Tours",
                columns: new[] { "AgencyId", "FolderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Tours_FolderId",
                table: "Tours",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_Posts_AgencyId_FolderId",
                table: "Posts",
                columns: new[] { "AgencyId", "FolderId" });

            migrationBuilder.CreateIndex(
                name: "IX_Posts_FolderId",
                table: "Posts",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_AgencyId_FolderId",
                table: "MediaAssets",
                columns: new[] { "AgencyId", "FolderId" });

            migrationBuilder.CreateIndex(
                name: "IX_MediaAssets_FolderId",
                table: "MediaAssets",
                column: "FolderId");

            migrationBuilder.CreateIndex(
                name: "IX_Folders_AgencyId_Section_Name",
                table: "Folders",
                columns: new[] { "AgencyId", "Section", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MediaAssets_Folders_FolderId",
                table: "MediaAssets",
                column: "FolderId",
                principalTable: "Folders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Posts_Folders_FolderId",
                table: "Posts",
                column: "FolderId",
                principalTable: "Folders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Tours_Folders_FolderId",
                table: "Tours",
                column: "FolderId",
                principalTable: "Folders",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MediaAssets_Folders_FolderId",
                table: "MediaAssets");

            migrationBuilder.DropForeignKey(
                name: "FK_Posts_Folders_FolderId",
                table: "Posts");

            migrationBuilder.DropForeignKey(
                name: "FK_Tours_Folders_FolderId",
                table: "Tours");

            migrationBuilder.DropTable(
                name: "Folders");

            migrationBuilder.DropIndex(
                name: "IX_Tours_AgencyId_FolderId",
                table: "Tours");

            migrationBuilder.DropIndex(
                name: "IX_Tours_FolderId",
                table: "Tours");

            migrationBuilder.DropIndex(
                name: "IX_Posts_AgencyId_FolderId",
                table: "Posts");

            migrationBuilder.DropIndex(
                name: "IX_Posts_FolderId",
                table: "Posts");

            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_AgencyId_FolderId",
                table: "MediaAssets");

            migrationBuilder.DropIndex(
                name: "IX_MediaAssets_FolderId",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "Tours");

            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "Posts");

            migrationBuilder.DropColumn(
                name: "FolderId",
                table: "MediaAssets");
        }
    }
}
