using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class AddAufgabeMitErsteller : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben");

            migrationBuilder.CreateTable(
                name: "AufgabeMitErsteller",
                columns: table => new
                {
                    AufgabeId = table.Column<int>(type: "int", nullable: false),
                    BenutzerId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AufgabeMitErsteller", x => new { x.AufgabeId, x.BenutzerId });
                    table.ForeignKey(
                        name: "FK_AufgabeMitErsteller_AspNetUsers_BenutzerId",
                        column: x => x.BenutzerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AufgabeMitErsteller_Aufgaben_AufgabeId",
                        column: x => x.AufgabeId,
                        principalTable: "Aufgaben",
                        principalColumn: "AufgabeId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AufgabeMitErsteller_BenutzerId",
                table: "AufgabeMitErsteller",
                column: "BenutzerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben",
                column: "BenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben");

            migrationBuilder.DropTable(
                name: "AufgabeMitErsteller");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_Benutzer_BenutzerId",
                table: "Aufgaben",
                column: "BenutzerId",
                principalTable: "Benutzer",
                principalColumn: "BenutzerId");
        }
    }
}
