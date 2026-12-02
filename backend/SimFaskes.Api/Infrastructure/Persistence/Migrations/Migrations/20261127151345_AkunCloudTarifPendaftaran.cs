using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class AkunCloudTarifPendaftaran : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "TanggalKunjungan",
                table: "sinkron_antrean",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KodeTarifErp",
                table: "poli",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Alamat",
                table: "pasien",
                type: "varchar(300)",
                maxLength: 300,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "IhsNumber",
                table: "pasien",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "JenisKelamin",
                table: "pasien",
                type: "varchar(1)",
                maxLength: 1,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KontakKeluargaHp",
                table: "pasien",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KontakKeluargaNama",
                table: "pasien",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoBpjs",
                table: "pasien",
                type: "varchar(13)",
                maxLength: 13,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "AsalRujukan",
                table: "kunjungan",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoRujukan",
                table: "kunjungan",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoSep",
                table: "kunjungan",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ErpUserId",
                table: "AspNetUsers",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "WajibGantiPassword",
                table: "AspNetUsers",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 1,
                column: "KodeTarifErp",
                value: null);

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 2,
                column: "KodeTarifErp",
                value: null);

            migrationBuilder.UpdateData(
                table: "poli",
                keyColumn: "Id",
                keyValue: 3,
                column: "KodeTarifErp",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ErpUserId",
                table: "AspNetUsers",
                column: "ErpUserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_ErpUserId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "TanggalKunjungan",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "KodeTarifErp",
                table: "poli");

            migrationBuilder.DropColumn(
                name: "Alamat",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "IhsNumber",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "JenisKelamin",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "KontakKeluargaHp",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "KontakKeluargaNama",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "NoBpjs",
                table: "pasien");

            migrationBuilder.DropColumn(
                name: "AsalRujukan",
                table: "kunjungan");

            migrationBuilder.DropColumn(
                name: "NoRujukan",
                table: "kunjungan");

            migrationBuilder.DropColumn(
                name: "NoSep",
                table: "kunjungan");

            migrationBuilder.DropColumn(
                name: "ErpUserId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "WajibGantiPassword",
                table: "AspNetUsers");
        }
    }
}
