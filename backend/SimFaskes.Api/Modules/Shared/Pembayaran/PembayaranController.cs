using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record StrukKlinikDto(string NamaFasilitas, string? AlamatFasilitas, string Konteks, string Nomor, DateTime? Waktu, string NamaPasien, string Rm,
    string Layanan, string Penjamin, decimal TotalLayanan, decimal DitanggungPenjamin, decimal DibayarPasien, List<BarisStruk> Pembayaran, decimal Kembalian,
    decimal UangDiterima, string Kasir, string? UrlPenilaian);

/// <summary>Master metode bayar (kasir klinik & apotek) dan struk pembayaran klinik dengan rincian split payment per metode + kembalian.</summary>
[ApiController]
[Route("api")]
[Authorize]
public class PembayaranController(AppDbContext db, IOptions<OutletOptions> opsiOutlet) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    // GET /api/metode-bayar  -> master metode bayar (kode + label); tunai satu-satunya yang boleh ada kembalian
    [HttpGet("metode-bayar")]
    public MetodeBayarDto[] MetodeBayar() => PembayaranSplit.Master;

    // GET /api/pembayaran/struk/RJ/12  -> struk pembayaran klinik (RJ = kunjungan poli, IGD, RI = rawat inap, LAB = lab dibayar dulu)
    [HttpGet("pembayaran/struk/{konteks}/{refId:int}")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<StrukKlinikDto>> Struk(string konteks, int refId)
    {
        (string Nomor, DateTime? Waktu, int PasienId, string Layanan, string Penjamin, decimal Total, decimal Ditanggung, decimal Dibayar, string? OlehUserId)? d = konteks switch
        {
            "RJ" => await db.Pembayaran.AsNoTracking().Where(p => p.KunjunganId == refId && p.FacilityId == FacilityId)
                .Select(p => new { p.Kunjungan!.NomorAntrean, p.DibayarPada, p.Kunjungan.PasienId, Poli = p.Kunjungan.Poli!.Nama, p.Penjamin, p.TotalLayanan, p.DitanggungPenjamin, p.DibayarPasien, p.OlehUserId })
                .FirstOrDefaultAsync() is { } p ? (p.NomorAntrean, p.DibayarPada, p.PasienId, p.Poli, p.Penjamin, p.TotalLayanan, p.DitanggungPenjamin, p.DibayarPasien, p.OlehUserId) : null,
            "IGD" => await db.KunjunganIgd.AsNoTracking().Where(i => i.Id == refId && i.FacilityId == FacilityId && i.Status == StatusIgd.Selesai).FirstOrDefaultAsync() is { } i
                ? (i.Nomor, i.DibayarPada, i.PasienId, "IGD", i.NamaPenjamin ?? i.Penjamin, i.DibayarPasien + i.DitanggungPenjamin, i.DitanggungPenjamin, i.DibayarPasien, null) : null,
            "RI" => await db.RawatInap.AsNoTracking().Include(r => r.Kamar).Where(r => r.Id == refId && r.FacilityId == FacilityId && r.Status == StatusInap.Pulang).FirstOrDefaultAsync() is { } r
                ? (r.Nomor, r.DibayarPada, r.PasienId, $"Rawat inap · {r.Kamar?.Nama}", r.NamaPenjamin ?? r.Penjamin, r.Total, r.DitanggungPenjamin, r.DibayarPasien, null) : null,
            // Lab rawat jalan yang dibayar dulu (refId = id pembayaran lab).
            "LAB" => await db.PembayaranLab.AsNoTracking().Where(b => b.Id == refId && b.FacilityId == FacilityId)
                .Join(db.Kunjungan, b => b.KunjunganId, k => k.Id, (b, k) => new { b, k.PasienId, Poli = k.Poli!.Nama })
                .FirstOrDefaultAsync() is { } l
                ? (l.b.Nomor, l.b.DibayarPada, l.PasienId, $"Laboratorium · {l.Poli} ({l.b.Rincian.Replace("\n", "; ")})", l.b.Penjamin, l.b.Total, 0m, l.b.Total, l.b.OlehUserId) : null,
            _ => null,
        };
        if (d is not { } x) return NotFound("Pembayaran tidak ditemukan atau belum lunas.");
        var pasien = await db.Pasien.AsNoTracking().Where(p => p.Id == x.PasienId).Select(p => new { p.Nama, p.NoRm }).FirstAsync();
        var baris = await db.BarisPembayaran.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.Konteks == konteks && b.RefId == refId && !b.Batal)
            .OrderBy(b => b.Id).ToListAsync();
        var kasir = baris.FirstOrDefault()?.OlehUserId ?? x.OlehUserId;
        var namaKasir = kasir is null ? "-" : await db.Users.Where(u => u.Id == kasir).Select(u => u.NamaLengkap).FirstOrDefaultAsync() ?? "-";
        var f = await db.Facility.AsNoTracking().FirstAsync(y => y.Id == FacilityId);
        // QR penilaian kepuasan pasien ikut di struk (undangan dibuat saat dibayar).
        var token = await db.PenilaianKunjungan.Where(p => p.FacilityId == FacilityId && p.Konteks == konteks && p.RefId == refId && p.DiisiPada == null)
            .Select(p => p.Token).FirstOrDefaultAsync();
        var dasar = (opsiOutlet.Value.PortalUrl ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');
        return new StrukKlinikDto((OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? f.Nama, f.Alamat, konteks, x.Nomor, x.Waktu, pasien.Nama, pasien.NoRm,
            x.Layanan, x.Penjamin, x.Total, x.Ditanggung, x.Dibayar,
            baris.Select(b => new BarisStruk(b.Metode, PembayaranSplit.Label(b.Metode), b.Nominal, b.Diterima, b.Kembalian, b.NoReferensi)).ToList(),
            baris.Sum(b => b.Kembalian), baris.Sum(b => b.Diterima), namaKasir, token is null ? null : $"{dasar}/nilai/{token}?c={f.Kode}");
    }
}
