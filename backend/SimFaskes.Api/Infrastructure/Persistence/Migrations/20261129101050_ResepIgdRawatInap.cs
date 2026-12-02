using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class ResepIgdRawatInap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BiayaObat",
                table: "rawat_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaObat",
                table: "kunjungan_igd",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "resep_layanan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Konteks = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    ObatKlinikId = table.Column<int>(type: "int", nullable: false),
                    NamaObat = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Jumlah = table.Column<int>(type: "int", nullable: false),
                    Aturan = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Harga = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PeringatanAlergi = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DimintaOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DimintaPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DiprosesOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DiprosesPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    AlasanBatal = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resep_layanan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_resep_layanan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_resep_layanan_FacilityId_Konteks_RefId",
                table: "resep_layanan",
                columns: new[] { "FacilityId", "Konteks", "RefId" });

            migrationBuilder.CreateIndex(
                name: "IX_resep_layanan_FacilityId_Status",
                table: "resep_layanan",
                columns: new[] { "FacilityId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_resep_layanan_PasienId",
                table: "resep_layanan",
                column: "PasienId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "resep_layanan");

            migrationBuilder.DropColumn(
                name: "BiayaObat",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "BiayaObat",
                table: "kunjungan_igd");
        }
    }
}
