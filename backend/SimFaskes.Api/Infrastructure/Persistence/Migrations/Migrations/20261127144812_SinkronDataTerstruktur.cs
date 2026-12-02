using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class SinkronDataTerstruktur : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Dokter",
                table: "sinkron_antrean",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Kanal",
                table: "sinkron_antrean",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Penjamin",
                table: "sinkron_antrean",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Poli",
                table: "sinkron_antrean",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Dokter",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "Kanal",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "Penjamin",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "Poli",
                table: "sinkron_antrean");
        }
    }
}
