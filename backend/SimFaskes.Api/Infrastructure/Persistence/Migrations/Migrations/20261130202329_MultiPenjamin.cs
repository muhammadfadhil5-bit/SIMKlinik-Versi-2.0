using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class MultiPenjamin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DitanggungPenjamin",
                table: "rawat_inap",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "NamaPenjamin",
                table: "rawat_inap",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoKartuPenjamin",
                table: "rawat_inap",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<decimal>(
                name: "DitanggungPenjamin",
                table: "pembayaran",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DitanggungPenjamin",
                table: "kunjungan_igd",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "NamaPenjamin",
                table: "kunjungan_igd",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "NoKartuPenjamin",
                table: "kunjungan_igd",
                type: "varchar(40)",
                maxLength: 40,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "item_pribadi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    Konteks = table.Column<string>(type: "varchar(5)", maxLength: 5, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RefId = table.Column<int>(type: "int", nullable: false),
                    Kunci = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NamaItem = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Alasan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OlehNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Waktu = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_pribadi", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "penjamin_pasien",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    PasienId = table.Column<int>(type: "int", nullable: false),
                    Kategori = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NomorKartu = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Keterangan = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Aktif = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DibuatPada = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_penjamin_pasien", x => x.Id);
                    table.ForeignKey(
                        name: "FK_penjamin_pasien_pasien_PasienId",
                        column: x => x.PasienId,
                        principalTable: "pasien",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "periode_penjamin_inap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    RawatInapId = table.Column<int>(type: "int", nullable: false),
                    Kategori = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Nama = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NomorKartu = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PenjaminPasienId = table.Column<int>(type: "int", nullable: true),
                    Mulai = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Selesai = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Alasan = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OlehNama = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_periode_penjamin_inap", x => x.Id);
                    table.ForeignKey(
                        name: "FK_periode_penjamin_inap_rawat_inap_RawatInapId",
                        column: x => x.RawatInapId,
                        principalTable: "rawat_inap",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_item_pribadi_FacilityId_Konteks_RefId",
                table: "item_pribadi",
                columns: new[] { "FacilityId", "Konteks", "RefId" });

            migrationBuilder.CreateIndex(
                name: "IX_penjamin_pasien_FacilityId_PasienId",
                table: "penjamin_pasien",
                columns: new[] { "FacilityId", "PasienId" });

            migrationBuilder.CreateIndex(
                name: "IX_penjamin_pasien_PasienId",
                table: "penjamin_pasien",
                column: "PasienId");

            migrationBuilder.CreateIndex(
                name: "IX_periode_penjamin_inap_RawatInapId",
                table: "periode_penjamin_inap",
                column: "RawatInapId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "item_pribadi");

            migrationBuilder.DropTable(
                name: "penjamin_pasien");

            migrationBuilder.DropTable(
                name: "periode_penjamin_inap");

            migrationBuilder.DropColumn(
                name: "DitanggungPenjamin",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "NamaPenjamin",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "NoKartuPenjamin",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "DitanggungPenjamin",
                table: "pembayaran");

            migrationBuilder.DropColumn(
                name: "DitanggungPenjamin",
                table: "kunjungan_igd");

            migrationBuilder.DropColumn(
                name: "NamaPenjamin",
                table: "kunjungan_igd");

            migrationBuilder.DropColumn(
                name: "NoKartuPenjamin",
                table: "kunjungan_igd");
        }
    }
}
