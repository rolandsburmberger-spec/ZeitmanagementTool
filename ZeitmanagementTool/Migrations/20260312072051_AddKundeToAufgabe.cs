using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class AddKundeToAufgabe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "KundeId",
                table: "Aufgaben",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Kunden",
                columns: table => new
                {
                    KundeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kunden", x => x.KundeId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Aufgaben_KundeId",
                table: "Aufgaben",
                column: "KundeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Aufgaben_Kunden_KundeId",
                table: "Aufgaben",
                column: "KundeId",
                principalTable: "Kunden",
                principalColumn: "KundeId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Aufgaben_Kunden_KundeId",
                table: "Aufgaben");

            migrationBuilder.DropTable(
                name: "Kunden");

            migrationBuilder.DropIndex(
                name: "IX_Aufgaben_KundeId",
                table: "Aufgaben");

            migrationBuilder.DropColumn(
                name: "KundeId",
                table: "Aufgaben");
        }
    }
}
