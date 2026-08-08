using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class Schritt7_1_ZeiterfassungUnterbrochen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IstUnterbrochen",
                table: "Zeiterfassungen",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "UnterbrochenAm",
                table: "Zeiterfassungen",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IstUnterbrochen",
                table: "Zeiterfassungen");

            migrationBuilder.DropColumn(
                name: "UnterbrochenAm",
                table: "Zeiterfassungen");
        }
    }
}
