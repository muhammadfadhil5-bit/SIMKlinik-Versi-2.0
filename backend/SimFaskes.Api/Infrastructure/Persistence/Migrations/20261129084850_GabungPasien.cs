using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class GabungPasien : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DigabungKePasienId",
                table: "pasien",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DigabungPada",
                table: "pasien",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DigabungKePasienId",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "DigabungPada",
                table: "pasien");
        }
    }
}
