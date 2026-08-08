using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class Schritt6_TagesberichteMaskeErweitert : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<TimeSpan>(
                name: "Endzeit",
                table: "Tagesberichte",
                type: "time(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PauseMinuten",
                table: "Tagesberichte",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SollArbeitszeitMinuten",
                table: "Tagesberichte",
                type: "int",
                nullable: false,
                defaultValue: 480);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "Startzeit",
                table: "Tagesberichte",
                type: "time(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tagesstatus",
                table: "Tagesberichte",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Arbeitstag")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "TagesberichtEintraege",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TagesberichtId = table.Column<int>(type: "int", nullable: false),
                    KundeId = table.Column<int>(type: "int", nullable: false),
                    AufgabeId = table.Column<int>(type: "int", nullable: true),
                    Titel = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Beschreibung = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Von = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Bis = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DauerMinuten = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagesberichtEintraege", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TagesberichtEintraege_Aufgaben_AufgabeId",
                        column: x => x.AufgabeId,
                        principalTable: "Aufgaben",
                        principalColumn: "AufgabeId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TagesberichtEintraege_Kunden_KundeId",
                        column: x => x.KundeId,
                        principalTable: "Kunden",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TagesberichtEintraege_Tagesberichte_TagesberichtId",
                        column: x => x.TagesberichtId,
                        principalTable: "Tagesberichte",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_TagesberichtEintraege_AufgabeId",
                table: "TagesberichtEintraege",
                column: "AufgabeId");

            migrationBuilder.CreateIndex(
                name: "IX_TagesberichtEintraege_KundeId",
                table: "TagesberichtEintraege",
                column: "KundeId");

            migrationBuilder.CreateIndex(
                name: "IX_TagesberichtEintraege_TagesberichtId",
                table: "TagesberichtEintraege",
                column: "TagesberichtId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TagesberichtEintraege");

            migrationBuilder.DropColumn(
                name: "Endzeit",
                table: "Tagesberichte");

            migrationBuilder.DropColumn(
                name: "PauseMinuten",
                table: "Tagesberichte");

            migrationBuilder.DropColumn(
                name: "SollArbeitszeitMinuten",
                table: "Tagesberichte");

            migrationBuilder.DropColumn(
                name: "Startzeit",
                table: "Tagesberichte");

            migrationBuilder.DropColumn(
                name: "Tagesstatus",
                table: "Tagesberichte");
        }
    }
}
