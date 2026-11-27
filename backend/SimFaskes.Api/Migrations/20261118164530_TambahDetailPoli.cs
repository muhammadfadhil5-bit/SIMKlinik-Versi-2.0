using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class TambahDetailPoli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Deskripsi",
                table: "poli",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Prefix",
                table: "poli",
                type: "varchar(1)",
                maxLength: 1,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "Tarif",
                table: "poli",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Deskripsi", "Prefix", "Tarif" },
                values: new object[] { "Pemeriksaan keluhan sehari-hari, kontrol rutin, dan surat keterangan sehat.", "A", 75000m });

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Deskripsi", "Prefix", "Tarif" },
                values: new object[] { "Pemeriksaan gigi, penambalan, pembersihan karang, dan cabut gigi.", "B", 120000m });

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Deskripsi", "Prefix", "Tarif" },
                values: new object[] { "Layanan ibu hamil, tumbuh kembang anak, dan imunisasi.", "C", 90000m });

            migrationBuilder.CreateIndex(
                name: "IX_poli_FacilityId_Prefix",
                table: "poli",
                columns: new[] { "FacilityId", "Prefix" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_poli_FacilityId_Prefix",
                table: "poli");

            migrationBuilder.DropColumn(
                name: "Deskripsi",
                table: "poli");

            migrationBuilder.DropColumn(
                name: "Prefix",
                table: "poli");

            migrationBuilder.DropColumn(
                name: "Tarif",
                table: "poli");
        }
    }
}
