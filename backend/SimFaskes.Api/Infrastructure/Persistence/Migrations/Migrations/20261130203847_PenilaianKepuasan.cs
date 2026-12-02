using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class PenilaianKepuasan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "penilaian_kunjungan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Token = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Konteks = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    Layanan = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibuatPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    KedaluwarsaPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DiisiPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Rating = table.Column<int>(type: "int", nullable: true),
                    NilaiPelayanan = table.Column<int>(type: "int", nullable: true),
                    NilaiKebersihan = table.Column<int>(type: "int", nullable: true),
                    NilaiWaktuTunggu = table.Column<int>(type: "int", nullable: true),
                    NilaiDokter = table.Column<int>(type: "int", nullable: true),
                    Komentar = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kanal = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_penilaian_kunjungan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_penilaian_kunjungan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_penilaian_kunjungan_FacilityId_DiisiPada",
                table: "penilaian_kunjungan",
                columns: new[] { "FacilityId", "DiisiPada" });

            migrationBuilder.CreateIndex(
                name: "IX_penilaian_kunjungan_FacilityId_Konteks_RefId",
                table: "penilaian_kunjungan",
                columns: new[] { "FacilityId", "Konteks", "RefId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_penilaian_kunjungan_PasienId",
                table: "penilaian_kunjungan",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_penilaian_kunjungan_Token",
                table: "penilaian_kunjungan",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "penilaian_kunjungan");
        }
    }
}
