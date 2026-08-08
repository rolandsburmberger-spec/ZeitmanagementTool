using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class AddAufgabenKommentare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Kommentare_Benutzer_BenutzerId",
                table: "Kommentare");

            migrationBuilder.AlterColumn<string>(
                name: "Inhalt",
                table: "Kommentare",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "BenutzerId",
                table: "Kommentare",
                type: "varchar(255)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "BenutzerId1",
                table: "Kommentare",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kommentare_BenutzerId1",
                table: "Kommentare",
                column: "BenutzerId1");

            migrationBuilder.AddForeignKey(
                name: "FK_Kommentare_AspNetUsers_BenutzerId",
                table: "Kommentare",
                column: "BenutzerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Kommentare_Benutzer_BenutzerId1",
                table: "Kommentare",
                column: "BenutzerId1",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Kommentare_AspNetUsers_BenutzerId",
                table: "Kommentare");

            migrationBuilder.DropForeignKey(
                name: "FK_Kommentare_Benutzer_BenutzerId1",
                table: "Kommentare");

            migrationBuilder.DropIndex(
                name: "IX_Kommentare_BenutzerId1",
                table: "Kommentare");

            migrationBuilder.DropColumn(
                name: "BenutzerId1",
                table: "Kommentare");

            migrationBuilder.AlterColumn<string>(
                name: "Inhalt",
                table: "Kommentare",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(2000)",
                oldMaxLength: 2000)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "BenutzerId",
                table: "Kommentare",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(255)")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddForeignKey(
                name: "FK_Kommentare_Benutzer_BenutzerId",
                table: "Kommentare",
                column: "BenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
