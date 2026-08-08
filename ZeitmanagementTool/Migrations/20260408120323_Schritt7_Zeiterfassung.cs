using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class Schritt7_Zeiterfassung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Kommentare_Benutzer_BenutzerId1",
                table: "Kommentare");

            migrationBuilder.DropForeignKey(
                name: "FK_Zeiterfassungen_Benutzer_BenutzerId",
                table: "Zeiterfassungen");

            migrationBuilder.DropIndex(
                name: "IX_Kommentare_BenutzerId1",
                table: "Kommentare");

            migrationBuilder.DropColumn(
                name: "Kommentar",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "BenutzerId1",
                table: "Kommentare");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Endzeit",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime(6)");

            migrationBuilder.AlterColumn<string>(
                name: "BenutzerId",
                table: "Zeiterfassungen",
                type: "varchar(255)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "IstAktiv",
                table: "Zeiterfassungen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IstPausiert",
                table: "Zeiterfassungen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PauseGesamtMinuten",
                table: "Zeiterfassungen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PauseStartzeit",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TagesberichtId",
                table: "Zeiterfassungen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateIndex(
                name: "IX_Zeiterfassungen_TagesberichtId",
                table: "Zeiterfassungen",
                column: "TagesberichtId");

            migrationBuilder.AddForeignKey(
                name: "FK_Zeiterfassungen_AspNetUsers_BenutzerId",
                table: "Zeiterfassungen",
                column: "BenutzerId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Zeiterfassungen_Tagesberichte_TagesberichtId",
                table: "Zeiterfassungen",
                column: "TagesberichtId",
                principalTable: "Tagesberichte",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Zeiterfassungen_AspNetUsers_BenutzerId",
                table: "Zeiterfassungen");

            migrationBuilder.DropForeignKey(
                name: "FK_Zeiterfassungen_Tagesberichte_TagesberichtId",
                table: "Zeiterfassungen");

            migrationBuilder.DropIndex(
                name: "IX_Zeiterfassungen_TagesberichtId",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "IstAktiv",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "IstPausiert",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "PauseGesamtMinuten",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "PauseStartzeit",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "TagesberichtId",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Zeiterfassungen");

            migrationBuilder.AlterColumn<DateTime>(
                name: "Endzeit",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime(6)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "BenutzerId",
                table: "Zeiterfassungen",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(255)")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Kommentar",
                table: "Zeiterfassungen",
                type: "longtext",
                nullable: true)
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
                name: "FK_Kommentare_Benutzer_BenutzerId1",
                table: "Kommentare",
                column: "BenutzerId1",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Zeiterfassungen_Benutzer_BenutzerId",
                table: "Zeiterfassungen",
                column: "BenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
