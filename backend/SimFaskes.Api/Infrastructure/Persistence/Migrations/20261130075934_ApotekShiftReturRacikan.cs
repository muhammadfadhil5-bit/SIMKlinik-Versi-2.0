using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class ApotekShiftReturRacikan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Diretur",
                table: "penjualan_apotek_item",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NoBatch",
                table: "penjualan_apotek_item",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Racikan",
                table: "penjualan_apotek_item",
                type: "varchar(60)",
                maxLength: 60,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "BiayaRacik",
                table: "penjualan_apotek",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "ShiftId",
                table: "penjualan_apotek",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "pengaturan_apotek",
                columns: table => new
                {
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    PeringatanEdHari = table.Column<int>(type: "int", nullable: false),
                    TarifRacik = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    KodeTarifRacik = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pengaturan_apotek", x => x.FacilityId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "penjualan_racikan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PenjualanId = table.Column<int>(type: "int", nullable: false),
                    Nama = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Bentuk = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JumlahBungkus = table.Column<int>(type: "int", nullable: false),
                    TarifPerBungkus = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    BiayaRacik = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    AturanPakai = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_penjualan_racikan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_penjualan_racikan_penjualan_apotek_PenjualanId",
                        column: x => x.PenjualanId,
                        principalTable: "penjualan_apotek",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "retur_penjualan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Nomor = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PenjualanId = table.Column<int>(type: "int", nullable: false),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Alasan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TotalRefund = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    MetodeBayar = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ShiftId = table.Column<int>(type: "int", nullable: true),
                    OlehUserId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OlehNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_retur_penjualan", x => x.Id);
                    table.ForeignKey(
                        name: "FK_retur_penjualan_penjualan_apotek_PenjualanId",
                        column: x => x.PenjualanId,
                        principalTable: "penjualan_apotek",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "retur_pusat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Nomor = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Alasan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OlehUserId = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OlehNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_retur_pusat", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "shift_kasir",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DibukaPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ModalAwal = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    DitutupPada = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UangFisik = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: true),
                    TotalTunai = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TotalQris = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    TotalDebit = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    ReturTunai = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    KasSeharusnya = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Selisih = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    JumlahTransaksi = table.Column<int>(type: "int", nullable: false),
                    Catatan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shift_kasir", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "sipnap_terkirim",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Bulan = table.Column<string>(type: "varchar(7)", maxLength: 7, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DikirimPada = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Otomatis = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    OlehNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JumlahObat = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sipnap_terkirim", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "retur_penjualan_item",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ReturPenjualanId = table.Column<int>(type: "int", nullable: false),
                    PenjualanItemId = table.Column<int>(type: "int", nullable: false),
                    ObatId = table.Column<int>(type: "int", nullable: false),
                    NamaObat = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Jumlah = table.Column<int>(type: "int", nullable: false),
                    Kondisi = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Refund = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    NoBatch = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_retur_penjualan_item", x => x.Id);
                    table.ForeignKey(
                        name: "FK_retur_penjualan_item_retur_penjualan_ReturPenjualanId",
                        column: x => x.ReturPenjualanId,
                        principalTable: "retur_penjualan",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "retur_pusat_item",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ReturPusatId = table.Column<int>(type: "int", nullable: false),
                    ObatId = table.Column<int>(type: "int", nullable: false),
                    KodeObat = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NamaObat = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NoBatch = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Kedaluwarsa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Jumlah = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_retur_pusat_item", x => x.Id);
                    table.ForeignKey(
                        name: "FK_retur_pusat_item_retur_pusat_ReturPusatId",
                        column: x => x.ReturPusatId,
                        principalTable: "retur_pusat",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_penjualan_racikan_PenjualanId",
                table: "penjualan_racikan",
                column: "PenjualanId");

            migrationBuilder.CreateIndex(
                name: "IX_retur_penjualan_FacilityId_Waktu",
                table: "retur_penjualan",
                columns: new[] { "FacilityId", "Waktu" });

            migrationBuilder.CreateIndex(
                name: "IX_retur_penjualan_PenjualanId",
                table: "retur_penjualan",
                column: "PenjualanId");

            migrationBuilder.CreateIndex(
                name: "IX_retur_penjualan_item_ReturPenjualanId",
                table: "retur_penjualan_item",
                column: "ReturPenjualanId");

            migrationBuilder.CreateIndex(
                name: "IX_retur_pusat_item_ReturPusatId",
                table: "retur_pusat_item",
                column: "ReturPusatId");

            migrationBuilder.CreateIndex(
                name: "IX_shift_kasir_FacilityId_UserId_DitutupPada",
                table: "shift_kasir",
                columns: new[] { "FacilityId", "UserId", "DitutupPada" });

            migrationBuilder.CreateIndex(
                name: "IX_sipnap_terkirim_FacilityId_Bulan",
                table: "sipnap_terkirim",
                columns: new[] { "FacilityId", "Bulan" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pengaturan_apotek");

            migrationBuilder.DropTable(
                name: "penjualan_racikan");

            migrationBuilder.DropTable(
                name: "retur_penjualan_item");

            migrationBuilder.DropTable(
                name: "retur_pusat_item");

            migrationBuilder.DropTable(
                name: "shift_kasir");

            migrationBuilder.DropTable(
                name: "sipnap_terkirim");

            migrationBuilder.DropTable(
                name: "retur_penjualan");

            migrationBuilder.DropTable(
                name: "retur_pusat");

            migrationBuilder.DropColumn(
                name: "Diretur",
                table: "penjualan_apotek_item");

            migrationBuilder.DropColumn(
                name: "NoBatch",
                table: "penjualan_apotek_item");

            migrationBuilder.DropColumn(
                name: "Racikan",
                table: "penjualan_apotek_item");

            migrationBuilder.DropColumn(
                name: "BiayaRacik",
                table: "penjualan_apotek");

            migrationBuilder.DropColumn(
                name: "ShiftId",
                table: "penjualan_apotek");
        }
    }
}
