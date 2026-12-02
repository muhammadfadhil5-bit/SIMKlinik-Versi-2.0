using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class AdminCabangMasterPusat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KodePusat",
                table: "obat_klinik",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KodePusat",
                table: "obat_apotek",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Telepon",
                table: "facility",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KodePusat",
                table: "dokter",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Nik",
                table: "dokter",
                type: "varchar(16)",
                maxLength: 16,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NomorSip",
                table: "dokter",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ResetPusatTerakhir",
                table: "AspNetUsers",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "jadwal_praktik",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    DokterId = table.Column<int>(type: "int", nullable: false),
                    PoliId = table.Column<int>(type: "int", nullable: false),
                    Hari = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Slot = table.Column<string>(type: "varchar(400)", maxLength: 400, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JamMulai = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JamSelesai = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LamaSlotMenit = table.Column<int>(type: "int", nullable: false),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_jadwal_praktik", x => x.Id);
                    table.ForeignKey(
                        name: "FK_jadwal_praktik_dokter_DokterId",
                        column: x => x.DokterId,
                        principalTable: "dokter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_jadwal_praktik_poli_PoliId",
                        column: x => x.PoliId,
                        principalTable: "poli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "pengaturan_cetak",
                columns: table => new
                {
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    LebarStrukMm = table.Column<int>(type: "int", nullable: false),
                    UkuranLabel = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KopStruk = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CatatanKaki = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CetakOtomatis = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pengaturan_cetak", x => x.FacilityId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 6,
                columns: new[] { "KodePusat", "Nik", "NomorSip" },
                values: new object[] { null, null, null });

            migrationBuilder.UpdateData(
                table: "facility",
                keyColumn: "Id",
                keyValue: 1,
                column: "Telepon",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_dokter_FacilityId_KodePusat",
                table: "dokter",
                columns: new[] { "FacilityId", "KodePusat" });

            migrationBuilder.CreateIndex(
                name: "IX_jadwal_praktik_DokterId",
                table: "jadwal_praktik",
                column: "DokterId");

            migrationBuilder.CreateIndex(
                name: "IX_jadwal_praktik_FacilityId_DokterId",
                table: "jadwal_praktik",
                columns: new[] { "FacilityId", "DokterId" });

            migrationBuilder.CreateIndex(
                name: "IX_jadwal_praktik_PoliId",
                table: "jadwal_praktik",
                column: "PoliId");
            // Jadwal lama (kolom PoliId/HariPraktik/JamPraktik di tabel dokter) dipindah ke tabel jadwal_praktik
            // SEBELUM kolomnya dihapus. Jam selesai = slot terakhir + 30 menit (perkiraan untuk form edit).
            migrationBuilder.Sql(@"
INSERT INTO jadwal_praktik (FacilityId, DokterId, PoliId, Hari, Slot, JamMulai, JamSelesai, LamaSlotMenit, Aktif)
SELECT d.FacilityId, d.Id, d.PoliId, d.HariPraktik, d.JamPraktik,
       SUBSTRING_INDEX(d.JamPraktik, ',', 1),
       DATE_FORMAT(ADDTIME(STR_TO_DATE(REPLACE(SUBSTRING_INDEX(d.JamPraktik, ',', -1), '.', ':'), '%H:%i'), '00:30:00'), '%H.%i'),
       30, d.Aktif
FROM dokter d
WHERE d.PoliId IS NOT NULL AND d.HariPraktik <> '' AND d.JamPraktik <> '';");

            migrationBuilder.DropForeignKey(
                name: "FK_dokter_poli_PoliId",
                table: "dokter");

            migrationBuilder.DropIndex(
                name: "IX_dokter_PoliId",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "HariPraktik",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "JamPraktik",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "PoliId",
                table: "dokter");


            // SuperAdmin tidak lagi ada di server cabang: peran lama diganti Admin (admin cabang), akun "superadmin" jadi "admin".
            migrationBuilder.Sql("UPDATE AspNetRoles SET Name = 'Admin', NormalizedName = 'ADMIN' WHERE NormalizedName = 'SUPERADMIN' AND NOT EXISTS (SELECT 1 FROM (SELECT Id FROM AspNetRoles WHERE NormalizedName = 'ADMIN') x);");
            migrationBuilder.Sql("UPDATE AspNetUsers SET UserName = 'admin', NormalizedUserName = 'ADMIN', NamaLengkap = 'Admin Klinik' WHERE NormalizedUserName = 'SUPERADMIN' AND NOT EXISTS (SELECT 1 FROM (SELECT Id FROM AspNetUsers WHERE NormalizedUserName = 'ADMIN') x);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "jadwal_praktik");

            migrationBuilder.DropTable(
                name: "pengaturan_cetak");

            migrationBuilder.DropIndex(
                name: "IX_dokter_FacilityId_KodePusat",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "KodePusat",
                table: "obat_klinik");

            migrationBuilder.DropColumn(
                name: "KodePusat",
                table: "obat_apotek");

            migrationBuilder.DropColumn(
                name: "Telepon",
                table: "facility");

            migrationBuilder.DropColumn(
                name: "KodePusat",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "Nik",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "NomorSip",
                table: "dokter");

            migrationBuilder.DropColumn(
                name: "ResetPusatTerakhir",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<string>(
                name: "HariPraktik",
                table: "dokter",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "JamPraktik",
                table: "dokter",
                type: "varchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "PoliId",
                table: "dokter",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "1,2,3,4,5", "08.00,08.30,09.00,09.30,10.00,10.30,11.00", 1 });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "1,3,5,6", "13.00,13.30,14.00,14.30,15.00,15.30", 1 });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "1,2,4,6", "09.00,09.45,10.30,11.15,13.00,13.45", 2 });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "3,5", "14.00,14.45,15.30,16.15", 2 });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 5,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "2,4", "09.00,09.30,10.00,10.30,11.00", 3 });

            migrationBuilder.UpdateData(
                table: "dokter",
                keyColumn: "Id",
                keyValue: 6,
                columns: new[] { "HariPraktik", "JamPraktik", "PoliId" },
                values: new object[] { "1,3,5", "10.00,10.30,11.00,11.30,13.00", 3 });

            migrationBuilder.CreateIndex(
                name: "IX_dokter_PoliId",
                table: "dokter",
                column: "PoliId");

            migrationBuilder.AddForeignKey(
                name: "FK_dokter_poli_PoliId",
                table: "dokter",
                column: "PoliId",
                principalTable: "poli",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
