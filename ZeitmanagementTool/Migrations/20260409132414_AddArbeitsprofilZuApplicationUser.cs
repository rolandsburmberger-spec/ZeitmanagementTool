using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeitmanagementTool.Migrations
{
    /// <inheritdoc />
    public partial class AddArbeitsprofilZuApplicationUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetDienstag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetDonnerstag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetFreitag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetMittwoch",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetMontag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetSamstag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ArbeitetSonntag",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "KernzeitEnde",
                table: "AspNetUsers",
                type: "time(6)",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0));

            migrationBuilder.AddColumn<TimeSpan>(
                name: "KernzeitStart",
                table: "AspNetUsers",
                type: "time(6)",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0));

            migrationBuilder.AddColumn<int>(
                name: "StandardPauseMinuten",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ArbeitetDienstag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetDonnerstag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetFreitag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetMittwoch",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetMontag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetSamstag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ArbeitetSonntag",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "KernzeitEnde",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "KernzeitStart",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "StandardPauseMinuten",
                table: "AspNetUsers");
        }
    }
}
