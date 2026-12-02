using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class ShiftKasirKlinik : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RincianMetode",
                table: "shift_kasir",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ShiftId",
                table: "rawat_inap",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShiftId",
                table: "pembayaran",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ShiftId",
                table: "kunjungan_igd",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RincianMetode",
                table: "shift_kasir");

            migrationBuilder.DropColumn(
                name: "ShiftId",
                table: "rawat_inap");

            migrationBuilder.DropColumn(
                name: "ShiftId",
                table: "pembayaran");

            migrationBuilder.DropColumn(
                name: "ShiftId",
                table: "kunjungan_igd");
        }
    }
}
