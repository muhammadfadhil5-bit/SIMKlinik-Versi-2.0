using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SimFaskes.Api.Migrations
{
    /// <inheritdoc />
    public partial class ReservasiKodeBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "KodeBooking",
                table: "kunjungan",
                type: "varchar(10)",
                maxLength: 10,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_kunjungan_FacilityId_KodeBooking",
                table: "kunjungan",
                columns: new[] { "FacilityId", "KodeBooking" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_kunjungan_FacilityId_KodeBooking",
                table: "kunjungan");

            migrationBuilder.DropColumn(
                name: "KodeBooking",
                table: "kunjungan");
        }
    }
}
