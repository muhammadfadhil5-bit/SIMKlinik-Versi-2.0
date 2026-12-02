using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceTagihanNonMedis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // MariaDB menjalankan DDL ALTER TABLE secara langsung. Bila percobaan
            // migrasi sebelumnya sempat menambah kolom tetapi gagal sebelum riwayat
            // EF tercatat, start berikutnya tidak boleh berhenti karena kolom duplikat.
            migrationBuilder.Sql("ALTER TABLE `pembayaran` ADD COLUMN IF NOT EXISTS `Administrasi` decimal(12,2) NOT NULL DEFAULT 0.0;");

            // Seluruh operasi dibuat idempoten untuk memulihkan database outlet yang
            // sudah menerima sebagian DDL sebelum catatan migrasi EF tersimpan.
            migrationBuilder.Sql("""
                CREATE TABLE IF NOT EXISTS `item_tambahan_tagihan` (
                    `Id` int NOT NULL AUTO_INCREMENT,
                    `FacilityId` int NOT NULL,
                    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
                    `RefId` int NOT NULL,
                    `KodeTarif` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
                    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
                    `Harga` decimal(14,2) NOT NULL,
                    `Jumlah` int NOT NULL,
                    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
                    `Waktu` datetime(6) NOT NULL,
                    CONSTRAINT `PK_item_tambahan_tagihan` PRIMARY KEY (`Id`)
                ) CHARACTER SET=utf8mb4;
                """);
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS `IX_item_tambahan_tagihan_FacilityId_Konteks_RefId` ON `item_tambahan_tagihan` (`FacilityId`, `Konteks`, `RefId`);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "item_tambahan_tagihan");

            migrationBuilder.DropColumn(
                name: "Administrasi",
                table: "pembayaran");
        }
    }
}
