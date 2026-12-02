using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class TambahKunjungan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "antrean_counter",
                columns: table => new
                {
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    PoliId = table.Column<int>(type: "int", nullable: false),
                    Tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    NomorTerakhir = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_antrean_counter", x => new { x.FacilityId, x.PoliId, x.Tanggal });
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "dokter",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NomorStr = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Spesialisasi = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PoliId = table.Column<int>(type: "int", nullable: false),
                    NoHp = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserId = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HariPraktik = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JamPraktik = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dokter", x => x.Id);
                    table.ForeignKey(
                        name: "FK_dokter_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_dokter_facility_FacilityId",
                        column: x => x.FacilityId,
                        principalTable: "facility",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_dokter_poli_PoliId",
                        column: x => x.PoliId,
                        principalTable: "poli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "pasien",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    NoRm = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nik = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TanggalLahir = table.Column<DateOnly>(type: "date", nullable: false),
                    NoHp = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Alergi = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibuatPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pasien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_pasien_facility_FacilityId",
                        column: x => x.FacilityId,
                        principalTable: "facility",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "kunjungan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    PoliId = table.Column<int>(type: "int", nullable: false),
                    DokterId = table.Column<int>(type: "int", nullable: false),
                    Tanggal = table.Column<DateOnly>(type: "date", nullable: false),
                    NomorUrut = table.Column<int>(type: "int", nullable: false),
                    NomorAntrean = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Penjamin = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Keluhan = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JamJanji = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MetodeBayar = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibuatPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kunjungan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_kunjungan_dokter_DokterId",
                        column: x => x.DokterId,
                        principalTable: "dokter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_kunjungan_facility_FacilityId",
                        column: x => x.FacilityId,
                        principalTable: "facility",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_kunjungan_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_kunjungan_poli_PoliId",
                        column: x => x.PoliId,
                        principalTable: "poli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "kunjungan_riwayat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    KunjunganId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    OlehUserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_kunjungan_riwayat", x => x.Id);
                    table.ForeignKey(
                        name: "FK_kunjungan_riwayat_kunjungan_KunjunganId",
                        column: x => x.KunjunganId,
                        principalTable: "kunjungan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "dokter",
                columns: new[] { "Id", "Aktif", "FacilityId", "HariPraktik", "JamPraktik", "Nama", "NoHp", "NomorStr", "PoliId", "Spesialisasi", "UserId" },
                values: new object[,]
                {
                    { 1, true, 1, "1,2,3,4,5", "08.00,08.30,09.00,09.30,10.00,10.30,11.00", "dr. Rania Maheswari", null, "STR-DEMO-0001", 1, "Dokter Umum", null },
                    { 2, true, 1, "1,3,5,6", "13.00,13.30,14.00,14.30,15.00,15.30", "dr. Bagas Pratama", null, "STR-DEMO-0002", 1, "Dokter Umum", null },
                    { 3, true, 1, "1,2,4,6", "09.00,09.45,10.30,11.15,13.00,13.45", "drg. Salsa Nirmala", null, "STR-DEMO-0003", 2, "Dokter Gigi", null },
                    { 4, true, 1, "3,5", "14.00,14.45,15.30,16.15", "drg. Yoga Ardiansyah", null, "STR-DEMO-0004", 2, "Dokter Gigi", null },
                    { 5, true, 1, "2,4", "09.00,09.30,10.00,10.30,11.00", "dr. Maya Kusuma, Sp.OG", null, "STR-DEMO-0005", 3, "Spesialis Kandungan", null },
                    { 6, true, 1, "1,3,5", "10.00,10.30,11.00,11.30,13.00", "dr. Dimas Wicaksono, Sp.A", null, "STR-DEMO-0006", 3, "Spesialis Anak", null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_dokter_FacilityId_NomorStr",
                table: "dokter",
                columns: new[] { "FacilityId", "NomorStr" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dokter_PoliId",
                table: "dokter",
                column: "PoliId");

            migrationBuilder.CreateIndex(
                name: "IX_dokter_UserId",
                table: "dokter",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_DokterId",
                table: "kunjungan",
                column: "DokterId");

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_FacilityId_Tanggal_NomorAntrean",
                table: "kunjungan",
                columns: new[] { "FacilityId", "Tanggal", "NomorAntrean" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_FacilityId_Tanggal_Status",
                table: "kunjungan",
                columns: new[] { "FacilityId", "Tanggal", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_PasienId",
                table: "kunjungan",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_PoliId",
                table: "kunjungan",
                column: "PoliId");

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_riwayat_KunjunganId",
                table: "kunjungan_riwayat",
                column: "KunjunganId");

            migrationBuilder.CreateIndex(
                name: "IX_pasien_FacilityId_Nama",
                table: "pasien",
                columns: new[] { "FacilityId", "Nama" });

            migrationBuilder.CreateIndex(
                name: "IX_pasien_FacilityId_Nik",
                table: "pasien",
                columns: new[] { "FacilityId", "Nik" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pasien_FacilityId_NoRm",
                table: "pasien",
                columns: new[] { "FacilityId", "NoRm" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "antrean_counter");

            migrationBuilder.DropTable(
                name: "kunjungan_riwayat");

            migrationBuilder.DropTable(
                name: "kunjungan");

            migrationBuilder.DropTable(
                name: "dokter");

            migrationBuilder.DropTable(
                name: "pasien");
        }
    }
}
