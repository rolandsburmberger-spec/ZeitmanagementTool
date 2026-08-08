using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class Schritt5_AufgabenRollenUndZuweisung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_Benutzer_ZugewiesenerBenutzerId",
                table: "Aufgaben");

            migrationBuilder.AlterColumn<string>(
                name: "ZugewiesenerBenutzerId",
                table: "Aufgaben",
                type: "varchar(255)",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Aufgaben",
                type: "varchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Prioritaet",
                table: "Aufgaben",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "BenutzerId",
                table: "Aufgaben",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Aufgaben_BenutzerId",
                table: "Aufgaben",
                column: "BenutzerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_AspNetUsers_ZugewiesenerBenutzerId",
                table: "Aufgaben",
                column: "ZugewiesenerBenutzerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben",
                column: "BenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_AspNetUsers_ZugewiesenerBenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropIndex(
                name: "IX_Aufgaben_BenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "BenutzerId",
                table: "Aufgaben");

            migrationBuilder.AlterColumn<int>(
                name: "ZugewiesenerBenutzerId",
                table: "Aufgaben",
                type: "int",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(255)",
                oldNullable: true)
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Aufgaben",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(30)",
                oldMaxLength: 30)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Prioritaet",
                table: "Aufgaben",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_Benutzer_ZugewiesenerBenutzerId",
                table: "Aufgaben",
                column: "ZugewiesenerBenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
