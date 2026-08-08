using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class Schritt5_AufgabeDetailsErsteller : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ErstelltVonBenutzerId",
                table: "Aufgaben",
                type: "varchar(255)",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Aufgaben_ErstelltVonBenutzerId",
                table: "Aufgaben",
                column: "ErstelltVonBenutzerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_AspNetUsers_ErstelltVonBenutzerId",
                table: "Aufgaben",
                column: "ErstelltVonBenutzerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_AspNetUsers_ErstelltVonBenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropIndex(
                name: "IX_Aufgaben_ErstelltVonBenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "ErstelltVonBenutzerId",
                table: "Aufgaben");
        }
    }
}
