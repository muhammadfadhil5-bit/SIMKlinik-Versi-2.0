using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class TindakanJasaMedisTagihanLengkap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KodeTarif",
                table: "tindakan_medis",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "Bhp",
                table: "resep_layanan",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Racikan",
                table: "resep_layanan",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaBhp",
                table: "rawat_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaLab",
                table: "rawat_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaTindakan",
                table: "rawat_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaLab",
                table: "kunjungan_igd",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaTindakan",
                table: "kunjungan_igd",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "KodeTarif",
                table: "kamar",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "Tarif",
                table: "catatan_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "lab_layanan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Konteks = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    PemeriksaanLabId = table.Column<int>(type: "int", nullable: false),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Harga = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Rujukan = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Hasil = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Catatan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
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
                    table.PrimaryKey("PK_lab_layanan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_lab_layanan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "segmen_kamar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    RawatInapId = table.Column<int>(type: "int", nullable: false),
                    KamarId = table.Column<int>(type: "int", nullable: false),
                    NamaKamar = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kelas = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KodeTarif = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TarifPerHari = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    NomorBed = table.Column<int>(type: "int", nullable: false),
                    Mulai = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Selesai = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_segmen_kamar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_segmen_kamar_rawat_inap_RawatInapId",
                        column: x => x.RawatInapId,
                        principalTable: "rawat_inap",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tarif_pusat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Kode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kategori = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Harga = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TarifBpjs = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    BerlakuDi = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KelasKamar = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Icd9 = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FeeJenis = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FeeNilai = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    FeePorsi = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DiperbaruiPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tarif_pusat", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tindakan_pasien",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Konteks = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    TindakanMedisId = table.Column<int>(type: "int", nullable: false),
                    KodeTarif = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NamaTindakan = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Tarif = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Jumlah = table.Column<int>(type: "int", nullable: false),
                    TotalFee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    AturanFee = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Catatan = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Sumber = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AlasanBatal = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibatalkanOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibatalkanPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DicatatOlehUserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DicatatOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DicatatPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tindakan_pasien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tindakan_pasien_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tindakan_bhp",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TindakanPasienId = table.Column<int>(type: "int", nullable: false),
                    ObatKlinikId = table.Column<int>(type: "int", nullable: false),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Satuan = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Jumlah = table.Column<int>(type: "int", nullable: false),
                    Harga = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    NoBatch = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tindakan_bhp", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tindakan_bhp_tindakan_pasien_TindakanPasienId",
                        column: x => x.TindakanPasienId,
                        principalTable: "tindakan_pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tindakan_petugas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TindakanPasienId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Email = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Peran = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Fee = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tindakan_petugas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tindakan_petugas_tindakan_pasien_TindakanPasienId",
                        column: x => x.TindakanPasienId,
                        principalTable: "tindakan_pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_lab_layanan_FacilityId_Konteks_RefId",
                table: "lab_layanan",
                columns: new[] { "FacilityId", "Konteks", "RefId" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_layanan_FacilityId_Status",
                table: "lab_layanan",
                columns: new[] { "FacilityId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_layanan_PasienId",
                table: "lab_layanan",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_segmen_kamar_RawatInapId",
                table: "segmen_kamar",
                column: "RawatInapId");

            migrationBuilder.CreateIndex(
                name: "IX_tarif_pusat_FacilityId_Kode",
                table: "tarif_pusat",
                columns: new[] { "FacilityId", "Kode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_bhp_TindakanPasienId",
                table: "tindakan_bhp",
                column: "TindakanPasienId");

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_pasien_FacilityId_Konteks_RefId",
                table: "tindakan_pasien",
                columns: new[] { "FacilityId", "Konteks", "RefId" });

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_pasien_FacilityId_Waktu",
                table: "tindakan_pasien",
                columns: new[] { "FacilityId", "Waktu" });

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_pasien_PasienId",
                table: "tindakan_pasien",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_petugas_TindakanPasienId",
                table: "tindakan_petugas",
                column: "TindakanPasienId");

            migrationBuilder.CreateIndex(
                name: "IX_tindakan_petugas_UserId",
                table: "tindakan_petugas",
                column: "UserId");

            // Data lama: setiap rawat inap mendapat satu segmen kamar (kamar saat ini sejak masuk) supaya hitungan per segmen tetap benar,
            // dan visite lama memakai tarif yang dulu tertulis di kode (Rp150.000).
            migrationBuilder.Sql(@"INSERT INTO segmen_kamar (RawatInapId, KamarId, NamaKamar, Kelas, KodeTarif, TarifPerHari, NomorBed, Mulai, Selesai)
                SELECT r.Id, r.KamarId, k.Nama, k.Kelas, NULL, k.TarifPerHari, r.NomorBed, r.Masuk, r.Keluar
                FROM rawat_inap r JOIN kamar k ON k.Id = r.KamarId
                WHERE NOT EXISTS (SELECT 1 FROM segmen_kamar s WHERE s.RawatInapId = r.Id)");
            migrationBuilder.Sql("UPDATE catatan_inap SET Tarif = 150000 WHERE Jenis = 'VISITE' AND Tarif = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lab_layanan");

            migrationBuilder.DropTable(
                name: "segmen_kamar");

            migrationBuilder.DropTable(
                name: "tarif_pusat");

            migrationBuilder.DropTable(
                name: "tindakan_bhp");

            migrationBuilder.DropTable(
                name: "tindakan_petugas");

            migrationBuilder.DropTable(
                name: "tindakan_pasien");

            migrationBuilder.DropColumn(
                name: "KodeTarif",
                table: "tindakan_medis");

            migrationBuilder.DropColumn(
                name: "Bhp",
                table: "resep_layanan");

            migrationBuilder.DropColumn(
                name: "Racikan",
                table: "resep_layanan");

            migrationBuilder.DropColumn(
                name: "BiayaBhp",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "BiayaLab",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "BiayaTindakan",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "BiayaLab",
                table: "kunjungan_igd");

            migrationBuilder.DropColumn(
                name: "BiayaTindakan",
                table: "kunjungan_igd");

            migrationBuilder.DropColumn(
                name: "KodeTarif",
                table: "kamar");

            migrationBuilder.DropColumn(
                name: "Tarif",
                table: "catatan_inap");
        }
    }
}
