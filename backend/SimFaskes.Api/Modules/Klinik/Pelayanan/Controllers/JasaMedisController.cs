using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record BarisJasaMedis(int TindakanId, DateTime Waktu, string Konteks, string NamaPasien, string Tindakan, string Peran, decimal Fee, string Status, string? AlasanBatal);
public record RekapPetugas(string UserId, string Nama, string Peran, int JumlahTindakan, decimal TotalFee, decimal FeeBatal, List<BarisJasaMedis>? Rincian);
public record RekapJasaMedis(string Periode, decimal Total, List<RekapPetugas> Petugas);

/// <summary>
/// Rekap jasa medis per periode (bulan) dari tindakan yang dicatat. Petugas melihat rekapnya sendiri; Kepala Klinik melihat semua
/// petugas cabang. Rekap seluruh cabang (HR & Keuangan) dan payroll ada di cloud ERP, dikirim lewat sinkron.
/// </summary>
[ApiController]
[Route("api/jasa-medis")]
[Authorize]
public class JasaMedisController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    private async Task<RekapJasaMedis> SusunAsync(string? periode, string? userId, bool rinci)
    {
        var p = DateTime.TryParseExact(periode, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var awal) ? awal : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var akhir = p.AddMonths(1);
        var q = db.TindakanPetugas.AsNoTracking().Where(x => x.Tindakan!.FacilityId == FacilityId && x.Tindakan.Waktu >= p && x.Tindakan.Waktu < akhir);
        if (userId is not null) q = q.Where(x => x.UserId == userId);
        var baris = await q.Select(x => new
        {
            x.UserId, x.Nama, x.Peran, x.Fee, x.TindakanPasienId, x.Tindakan!.Waktu, x.Tindakan.Konteks, Pasien = x.Tindakan.Pasien!.Nama,
            x.Tindakan.NamaTindakan, x.Tindakan.Status, x.Tindakan.AlasanBatal,
        }).ToListAsync();
        var petugas = baris.GroupBy(b => b.UserId).Select(g =>
        {
            var aktif = g.Where(b => b.Status == StatusTindakan.Aktif).ToList();
            return new RekapPetugas(g.Key, g.First().Nama, g.First().Peran, aktif.Count, aktif.Sum(b => b.Fee), g.Where(b => b.Status != StatusTindakan.Aktif).Sum(b => b.Fee),
                rinci ? g.OrderByDescending(b => b.Waktu).Select(b => new BarisJasaMedis(b.TindakanPasienId, b.Waktu, b.Konteks, b.Pasien, b.NamaTindakan, b.Peran, b.Fee,
                    b.Status, b.AlasanBatal)).ToList() : null);
        }).OrderByDescending(r => r.TotalFee).ToList();
        return new RekapJasaMedis(p.ToString("yyyy-MM"), petugas.Sum(r => r.TotalFee), petugas);
    }

    // GET /api/jasa-medis/saya?periode=2026-11  -> rekap jasa medis petugas yang login (rincian per tindakan)
    [HttpGet("saya")]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Perawat}")]
    public Task<RekapJasaMedis> Saya([FromQuery] string? periode) => SusunAsync(periode, User.GetUserId(), true);

    // GET /api/jasa-medis?periode=2026-11  -> rekap semua petugas cabang (kepala klinik)
    [HttpGet]
    [Authorize(Roles = Roles.KepalaKlinik)]
    public Task<RekapJasaMedis> Semua([FromQuery] string? periode) => SusunAsync(periode, null, true);
}
