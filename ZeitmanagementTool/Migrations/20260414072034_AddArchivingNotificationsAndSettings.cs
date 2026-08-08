using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class AddArchivingNotificationsAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAt",
                table: "Kunden",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Kunden",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAt",
                table: "Aufgaben",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ErledigtAm",
                table: "Aufgaben",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Aufgaben",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Benachrichtigungen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Titel = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nachricht = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Typ = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmpfaengerBenutzerId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EmpfaengerRolle = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AufgabeId = table.Column<int>(type: "int", nullable: true),
                    KommentarId = table.Column<int>(type: "int", nullable: true),
                    KundeId = table.Column<int>(type: "int", nullable: true),
                    LinkUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ErstelltAm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Gelesen = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    GelesenAm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    EreignisSchluessel = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Benachrichtigungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Benachrichtigungen_AspNetUsers_EmpfaengerBenutzerId",
                        column: x => x.EmpfaengerBenutzerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Benachrichtigungen_Aufgaben_AufgabeId",
                        column: x => x.AufgabeId,
                        principalTable: "Aufgaben",
                        principalColumn: "AufgabeId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Benachrichtigungen_Kommentare_KommentarId",
                        column: x => x.KommentarId,
                        principalTable: "Kommentare",
                        principalColumn: "KommentarId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Benachrichtigungen_Kunden_KundeId",
                        column: x => x.KundeId,
                        principalTable: "Kunden",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SystemEinstellungen",
                columns: table => new
                {
                    Schluessel = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Wert = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemEinstellungen", x => x.Schluessel);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Kunden_IsArchived",
                table: "Kunden",
                column: "IsArchived");

            migrationBuilder.CreateIndex(
                name: "IX_Aufgaben_IsArchived",
                table: "Aufgaben",
                column: "IsArchived");

            migrationBuilder.CreateIndex(
                name: "IX_Benachrichtigungen_AufgabeId",
                table: "Benachrichtigungen",
                column: "AufgabeId");

            migrationBuilder.CreateIndex(
                name: "IX_Benachrichtigungen_EmpfaengerBenutzerId_EreignisSchluessel",
                table: "Benachrichtigungen",
                columns: new[] { "EmpfaengerBenutzerId", "EreignisSchluessel" });

            migrationBuilder.CreateIndex(
                name: "IX_Benachrichtigungen_EmpfaengerBenutzerId_Gelesen_ErstelltAm",
                table: "Benachrichtigungen",
                columns: new[] { "EmpfaengerBenutzerId", "Gelesen", "ErstelltAm" });

            migrationBuilder.CreateIndex(
                name: "IX_Benachrichtigungen_KommentarId",
                table: "Benachrichtigungen",
                column: "KommentarId");

            migrationBuilder.CreateIndex(
                name: "IX_Benachrichtigungen_KundeId",
                table: "Benachrichtigungen",
                column: "KundeId");

            migrationBuilder.InsertData(
                table: "SystemEinstellungen",
                columns: new[] { "Schluessel", "UpdatedAt", "Wert" },
                values: new object[] { "Aufgaben.ErledigtArchivierungsTage", new DateTime(2026, 4, 14, 7, 20, 34, DateTimeKind.Utc), "7" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Benachrichtigungen");

            migrationBuilder.DropTable(
                name: "SystemEinstellungen");

            migrationBuilder.DropIndex(
                name: "IX_Kunden_IsArchived",
                table: "Kunden");

            migrationBuilder.DropIndex(
                name: "IX_Aufgaben_IsArchived",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                table: "Kunden");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Kunden");

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "ErledigtAm",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Aufgaben");
        }
    }
}
