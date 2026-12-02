using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class TindakanPoliRujukan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Konteks",
                table: "tindakan_medis",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "RJ,IGD,RI")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "PoliDiaturAdmin",
                table: "tindakan_medis",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Konteks",
                table: "tarif_pusat",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "rujukan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Nomor = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KunjunganId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Diagnosis = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Alasan = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RingkasanKlinis = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TerapiDiberikan = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kondisi = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DokterNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DokterUserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FaskesTujuan = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PoliTujuan = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TanggalRencana = table.Column<DateOnly>(type: "date", nullable: true),
                    Penjamin = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NoKartu = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NoRujukanBpjs = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DiajukanPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CatatanKembali = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DikembalikanOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DikembalikanPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DipanggilPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DipanggilOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DifinalkanOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DifinalkanPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DicetakOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DicetakPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    JumlahCetak = table.Column<int>(type: "int", nullable: false),
                    AlasanBatal = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibatalkanOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibatalkanPada = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rujukan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_rujukan_kunjungan_KunjunganId",
                        column: x => x.KunjunganId,
                        principalTable: "kunjungan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rujukan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "surat_keterangan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Nomor = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Jenis = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KunjunganId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Diagnosis = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MulaiIstirahat = table.Column<DateOnly>(type: "date", nullable: true),
                    LamaHari = table.Column<int>(type: "int", nullable: false),
                    Keperluan = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Hasil = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Catatan = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DokterNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DokterUserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DiajukanPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CatatanKembali = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DikembalikanOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DipanggilPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DicetakOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DicetakPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    JumlahCetak = table.Column<int>(type: "int", nullable: false),
                    AlasanBatal = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_surat_keterangan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_surat_keterangan_kunjungan_KunjunganId",
                        column: x => x.KunjunganId,
                        principalTable: "kunjungan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_surat_keterangan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tindakan_poli",
                columns: table => new
                {
                    TindakanMedisId = table.Column<int>(type: "int", nullable: false),
                    PoliId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tindakan_poli", x => new { x.TindakanMedisId, x.PoliId });
                    table.ForeignKey(
                        name: "FK_tindakan_poli_poli_PoliId",
                        column: x => x.PoliId,
                        principalTable: "poli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tindakan_poli_tindakan_medis_TindakanMedisId",
                        column: x => x.TindakanMedisId,
                        principalTable: "tindakan_medis",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_rujukan_FacilityId_Nomor",
                table: "rujukan",
                columns: new[] { "FacilityId", "Nomor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rujukan_FacilityId_Status",
                table: "rujukan",
                columns: new[] { "FacilityId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_rujukan_KunjunganId",
                table: "rujukan",
                column: "KunjunganId");

            migrationBuilder.CreateIndex(
                name: "IX_rujukan_PasienId",
                table: "rujukan",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_surat_keterangan_FacilityId_Nomor",
                table: "surat_keterangan",
                columns: new[] { "FacilityId", "Nomor" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_surat_keterangan_FacilityId_Status",
                table: "surat_keterangan",
                columns: new[] { "FacilityId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_surat_keterangan_KunjunganId",
                table: "surat_keterangan",
                column: "KunjunganId");

            migrationBuilder.CreateIndex(
                name: "IX_surat_keterangan_PasienId",
                table: "surat_keterangan",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_poli_PoliId",
                table: "tindakan_poli",
                column: "PoliId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rujukan");

            migrationBuilder.DropTable(
                name: "surat_keterangan");

            migrationBuilder.DropTable(
                name: "tindakan_poli");

            migrationBuilder.DropColumn(
                name: "Konteks",
                table: "tindakan_medis");

            migrationBuilder.DropColumn(
                name: "PoliDiaturAdmin",
                table: "tindakan_medis");

            migrationBuilder.DropColumn(
                name: "Konteks",
                table: "tarif_pusat");
        }
    }
}
