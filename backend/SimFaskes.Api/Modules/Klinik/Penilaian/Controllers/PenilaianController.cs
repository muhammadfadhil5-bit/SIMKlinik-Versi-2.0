using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record UndanganPenilaianDto(string Token, string Url, DateTime KedaluwarsaPada, bool SudahDiisi, string Layanan);
public record FormPenilaianDto(string NamaFasilitas, string Layanan, DateOnly Tanggal, string Status, DateTime KedaluwarsaPada);
public record IsiPenilaianRequest([Range(1, 5, ErrorMessage = "Pilih 1 sampai 5 bintang.")] int Rating,
    [Range(1, 5)] int? NilaiPelayanan, [Range(1, 5)] int? NilaiKebersihan, [Range(1, 5)] int? NilaiWaktuTunggu, [Range(1, 5)] int? NilaiDokter,
    [StringLength(1000)] string? Komentar, [RegularExpression("^(LINK|TABLET)$")] string? Kanal);
public record StatistikKepuasanDto(int Total, int Puas, decimal? Persen);

/// <summary>
/// Penilaian kepuasan pasien. Undangan dibuat otomatis saat kunjungan selesai dibayar (rawat jalan, IGD, pelunasan rawat inap).
/// Pasien mengisi lewat link/QR (tanpa login) atau tablet kasir. Satu kunjungan satu penilaian; token hangus setelah diisi / 7 hari.
/// Statistik publik hanya angka agregat (persentase puas = rating 4–5 ÷ total × 100), tanpa data pasien maupun komentar.
/// </summary>
[ApiController]
[Route("api/penilaian")]
public class PenilaianController(AppDbContext db, IOptions<OutletOptions> opsiOutlet) : ControllerBase
{
    // GET /api/penilaian/undangan?konteks=RJ&refId=12  -> link + token undangan untuk slip/QR atau tablet kasir
    [HttpGet("undangan")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik},{Roles.Pendaftaran}")]
    public async Task<ActionResult<UndanganPenilaianDto>> Undangan([FromQuery] string konteks, [FromQuery] int refId)
    {
        var fid = User.GetFacilityId();
        var p = await db.PenilaianKunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.FacilityId == fid && x.Konteks == konteks && x.RefId == refId);
        if (p is null) return NotFound("Undangan penilaian dibuat setelah kunjungan dibayar / pelunasan.");
        var kode = await db.Facility.Where(f => f.Id == fid).Select(f => f.Kode).FirstAsync();
        // Link publik lewat portal pusat (bisa dibuka dari ponsel pasien); tanpa portal: alamat server ini.
        var dasar = (opsiOutlet.Value.PortalUrl ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');
        return new UndanganPenilaianDto(p.Token, $"{dasar}/nilai/{p.Token}?c={kode}", p.KedaluwarsaPada, p.DiisiPada is not null, p.Layanan);
    }

    private static string Status(PenilaianKunjungan p) =>
        p.DiisiPada is not null ? "TERISI" : p.KedaluwarsaPada < DateTime.Now ? "KEDALUWARSA" : "AKTIF";

    // GET /api/penilaian/isi/{token}  -> data form penilaian (publik, tanpa nama/data pasien)
    [HttpGet("isi/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult<FormPenilaianDto>> Form(string token)
    {
        var p = await db.PenilaianKunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Token == token);
        if (p is null) return NotFound("Link penilaian tidak dikenal.");
        var nama = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? await db.Facility.Where(f => f.Id == p.FacilityId).Select(f => f.Nama).FirstAsync();
        return new FormPenilaianDto(nama, p.Layanan, DateOnly.FromDateTime(p.DibuatPada), Status(p), p.KedaluwarsaPada);
    }

    // POST /api/penilaian/isi/{token}  -> simpan penilaian (sekali saja). Tersinkron ke modul survei Marketing di cloud ERP.
    [HttpPost("isi/{token}")]
    [AllowAnonymous]
    public async Task<IActionResult> Isi(string token, IsiPenilaianRequest input)
    {
        var p = await db.PenilaianKunjungan.Include(x => x.Pasien).FirstOrDefaultAsync(x => x.Token == token);
        if (p is null) return NotFound("Link penilaian tidak dikenal.");
        if (p.DiisiPada is not null) return Conflict("Penilaian untuk kunjungan ini sudah diisi. Terima kasih!");
        if (p.KedaluwarsaPada < DateTime.Now) return Conflict("Link penilaian sudah kedaluwarsa (berlaku 7 hari setelah kunjungan).");
        // Isi sekali, aman walau dua perangkat mengirim bersamaan: hanya baris yang belum diisi yang diperbarui.
        var berubah = await db.PenilaianKunjungan.Where(x => x.Id == p.Id && x.DiisiPada == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DiisiPada, DateTime.Now).SetProperty(x => x.Rating, input.Rating)
                .SetProperty(x => x.NilaiPelayanan, input.NilaiPelayanan).SetProperty(x => x.NilaiKebersihan, input.NilaiKebersihan)
                .SetProperty(x => x.NilaiWaktuTunggu, input.NilaiWaktuTunggu).SetProperty(x => x.NilaiDokter, input.NilaiDokter)
                .SetProperty(x => x.Komentar, string.IsNullOrWhiteSpace(input.Komentar) ? null : input.Komentar.Trim())
                .SetProperty(x => x.Kanal, input.Kanal ?? "LINK"));
        if (berubah == 0) return Conflict("Penilaian untuk kunjungan ini sudah diisi. Terima kasih!");
        var kode = await db.Facility.Where(f => f.Id == p.FacilityId).Select(f => f.Kode).FirstAsync();
        // Ke modul survei Marketing & CRM (komentar hanya terlihat Marketing di ERP).
        Kiriman.CatatData(db, PenilaianService.JenisKiriman, $"Penilaian {input.Rating}★ {p.Layanan}", new
        {
            @ref = $"{kode}-{p.Id}", date = DateTime.Now.ToString("yyyy-MM-dd"), layanan = p.Layanan, konteks = p.Konteks, patientName = p.Pasien?.Nama ?? "-",
            rating = input.Rating, aspek = new { pelayanan = input.NilaiPelayanan, kebersihan = input.NilaiKebersihan, waktuTunggu = input.NilaiWaktuTunggu, dokter = input.NilaiDokter },
            comment = string.IsNullOrWhiteSpace(input.Komentar) ? null : input.Komentar.Trim(), kanal = input.Kanal ?? "LINK",
        });
        await db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/penilaian/statistik?fasilitas=KLINIK01  -> angka agregat untuk landing (publik): total, puas (rating 4–5), persen
    [HttpGet("statistik")]
    [AllowAnonymous]
    public async Task<ActionResult<StatistikKepuasanDto>> Statistik([FromQuery] string? fasilitas)
    {
        var fid = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (fid is null) return NotFound("Cabang tidak ditemukan.");
        var terisi = db.PenilaianKunjungan.Where(x => x.FacilityId == fid && x.Rating != null);
        var total = await terisi.CountAsync();
        var puas = await terisi.CountAsync(x => x.Rating >= 4);
        return new StatistikKepuasanDto(total, puas, PenilaianService.Persen(puas, total));
    }
}
