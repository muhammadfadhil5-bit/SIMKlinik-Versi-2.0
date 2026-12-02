using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class SinkronRealtimePromoTransferBatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Payload",
                table: "sinkron_antrean",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "Percobaan",
                table: "sinkron_antrean",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NoBatch",
                table: "pesanan_apotek_item",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "Diskon",
                table: "penjualan_apotek",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Promo",
                table: "penjualan_apotek",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                table: "penjualan_apotek",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Diskon",
                table: "pembayaran",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Promo",
                table: "pembayaran",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KategoriPusat",
                table: "obat_klinik",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "KategoriPusat",
                table: "obat_apotek",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "ObatKlinikId",
                table: "mutasi_stok",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "NoBatch",
                table: "mutasi_stok",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ObatApotekId",
                table: "mutasi_stok",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "log_sinkron",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Arah = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Tingkat = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Pesan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Detail = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_log_sinkron", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "promo_pusat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    KodePusat = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Deskripsi = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    BerlakuUntuk = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JenisDiskon = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NilaiDiskon = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    HargaPaket = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    MinimalBelanja = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    MaksimalDiskon = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Mulai = table.Column<DateOnly>(type: "date", nullable: true),
                    Selesai = table.Column<DateOnly>(type: "date", nullable: true),
                    KodeObat = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kategori = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DiperbaruiPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_promo_pusat", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "status_sinkron_lokal",
                columns: table => new
                {
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    MasterVersion = table.Column<int>(type: "int", nullable: false),
                    TerakhirTarik = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    TerakhirKirim = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_status_sinkron_lokal", x => x.FacilityId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "stok_batch",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    ObatKlinikId = table.Column<int>(type: "int", nullable: true),
                    ObatApotekId = table.Column<int>(type: "int", nullable: true),
                    NoBatch = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kedaluwarsa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Sisa = table.Column<int>(type: "int", nullable: false),
                    DiterimaPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Sumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stok_batch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_stok_batch_obat_apotek_ObatApotekId",
                        column: x => x.ObatApotekId,
                        principalTable: "obat_apotek",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stok_batch_obat_klinik_ObatKlinikId",
                        column: x => x.ObatKlinikId,
                        principalTable: "obat_klinik",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "transfer_masuk",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    KodePusat = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nomor = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibuatPusatPada = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibuatOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CatatanPusat = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DiterimaCabangPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DikonfirmasiPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DikonfirmasiOleh = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CatatanPenerimaan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transfer_masuk", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "transfer_masuk_item",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TransferMasukId = table.Column<int>(type: "int", nullable: false),
                    KodeObat = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NamaObat = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Satuan = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NoBatch = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kedaluwarsa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JumlahKirim = table.Column<int>(type: "int", nullable: false),
                    JumlahDiterima = table.Column<int>(type: "int", nullable: true),
                    Catatan = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transfer_masuk_item", x => x.Id);
                    table.ForeignKey(
                        name: "FK_transfer_masuk_item_transfer_masuk_TransferMasukId",
                        column: x => x.TransferMasukId,
                        principalTable: "transfer_masuk",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_mutasi_stok_ObatApotekId",
                table: "mutasi_stok",
                column: "ObatApotekId");

            migrationBuilder.CreateIndex(
                name: "IX_log_sinkron_FacilityId_Id",
                table: "log_sinkron",
                columns: new[] { "FacilityId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_promo_pusat_FacilityId_KodePusat",
                table: "promo_pusat",
                columns: new[] { "FacilityId", "KodePusat" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_stok_batch_FacilityId_ObatApotekId_NoBatch",
                table: "stok_batch",
                columns: new[] { "FacilityId", "ObatApotekId", "NoBatch" });

            migrationBuilder.CreateIndex(
                name: "IX_stok_batch_FacilityId_ObatKlinikId_NoBatch",
                table: "stok_batch",
                columns: new[] { "FacilityId", "ObatKlinikId", "NoBatch" });

            migrationBuilder.CreateIndex(
                name: "IX_stok_batch_ObatApotekId",
                table: "stok_batch",
                column: "ObatApotekId");

            migrationBuilder.CreateIndex(
                name: "IX_stok_batch_ObatKlinikId",
                table: "stok_batch",
                column: "ObatKlinikId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_masuk_FacilityId_KodePusat",
                table: "transfer_masuk",
                columns: new[] { "FacilityId", "KodePusat" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transfer_masuk_item_TransferMasukId",
                table: "transfer_masuk_item",
                column: "TransferMasukId");

            migrationBuilder.AddForeignKey(
                name: "FK_mutasi_stok_obat_apotek_ObatApotekId",
                table: "mutasi_stok",
                column: "ObatApotekId",
                principalTable: "obat_apotek",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            // Stok yang sudah ada sebelum fitur batch: dijadikan satu batch "stok awal" per obat, supaya total batch = stok.
            // Obat klinik memakai kolom Batch/Kedaluwarsa lamanya; apotek belum punya batch (STOK-AWAL, tanpa kedaluwarsa).
            migrationBuilder.Sql(@"INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
                SELECT FacilityId, Id, NULL, LEFT(COALESCE(NULLIF(TRIM(Batch), ''), 'STOK-AWAL'), 50), LEFT(NULLIF(TRIM(Kedaluwarsa), ''), 10), Stok, NOW(), 'STOK AWAL'
                FROM obat_klinik WHERE Stok > 0;");
            migrationBuilder.Sql(@"INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
                SELECT FacilityId, NULL, Id, 'STOK-AWAL', NULL, Stok, NOW(), 'STOK AWAL' FROM obat_apotek WHERE Stok > 0;");
            // Penjualan lama belum punya subtotal/diskon: subtotal = total.
            migrationBuilder.Sql("UPDATE penjualan_apotek SET Subtotal = Total WHERE Subtotal = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_mutasi_stok_obat_apotek_ObatApotekId",
                table: "mutasi_stok");

            migrationBuilder.DropTable(
                name: "log_sinkron");

            migrationBuilder.DropTable(
                name: "promo_pusat");

            migrationBuilder.DropTable(
                name: "status_sinkron_lokal");

            migrationBuilder.DropTable(
                name: "stok_batch");

            migrationBuilder.DropTable(
                name: "transfer_masuk_item");

            migrationBuilder.DropTable(
                name: "transfer_masuk");

            migrationBuilder.DropIndex(
                name: "IX_mutasi_stok_ObatApotekId",
                table: "mutasi_stok");

            migrationBuilder.DropColumn(
                name: "Payload",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "Percobaan",
                table: "sinkron_antrean");

            migrationBuilder.DropColumn(
                name: "NoBatch",
                table: "pesanan_apotek_item");

            migrationBuilder.DropColumn(
                name: "Diskon",
                table: "penjualan_apotek");

            migrationBuilder.DropColumn(
                name: "Promo",
                table: "penjualan_apotek");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                table: "penjualan_apotek");

            migrationBuilder.DropColumn(
                name: "Diskon",
                table: "pembayaran");

            migrationBuilder.DropColumn(
                name: "Promo",
                table: "pembayaran");

            migrationBuilder.DropColumn(
                name: "KategoriPusat",
                table: "obat_klinik");

            migrationBuilder.DropColumn(
                name: "KategoriPusat",
                table: "obat_apotek");

            migrationBuilder.DropColumn(
                name: "NoBatch",
                table: "mutasi_stok");

            migrationBuilder.DropColumn(
                name: "ObatApotekId",
                table: "mutasi_stok");

            migrationBuilder.AlterColumn<int>(
                name: "ObatKlinikId",
                table: "mutasi_stok",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
