using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

// Data yang boleh dikirim client. FacilityId nggak ada di sini:
// selalu diambil dari token, biar user nggak bisa nulis ke klinik lain.
public record PoliRequest(
    [Required(ErrorMessage = "Kode wajib diisi.")]
    [StringLength(10, ErrorMessage = "Kode maksimal 10 karakter.")]
    string Kode,

    [Required(ErrorMessage = "Nama wajib diisi.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Nama harus 3 sampai 100 karakter.")]
    string Nama,

    [Required(ErrorMessage = "Huruf antrean wajib diisi.")]
    [RegularExpression("^[A-Za-z]$", ErrorMessage = "Huruf antrean harus satu huruf.")]
    string Prefix,

    [Range(typeof(decimal), "1", "9999999999", ErrorMessage = "Tarif harus lebih dari 0.")]
    decimal Tarif,

    [StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    string? Deskripsi,

    bool Aktif = true,

    // Kode tarif di Master Tarif cloud ERP. Diisi = tarif poli mengikuti pusat (nilai Tarif dari client diabaikan).
    [StringLength(40)] string? KodeTarifErp = null);

// Data poli yang aman ditampilkan di portal pasien tanpa login.
public record PoliPublik(int Id, string Kode, string Nama, string Prefix, decimal Tarif, string? Deskripsi, bool Aktif);

[ApiController]
[Route("api/poli")]
[Authorize] // semua endpoint di sini wajib login, kecuali yang diberi [AllowAnonymous]
public class PoliController(AppDbContext db, Outlet.StatusSinkron sinkron) : ControllerBase
{
    /// <summary>Tarif yang dipakai: harga dari cloud bila poli ditautkan ke kode tarif pusat yang dikenal.</summary>
    private (string? Kode, decimal Tarif) TentukanTarif(PoliRequest input)
    {
        var kode = string.IsNullOrWhiteSpace(input.KodeTarifErp) ? null : input.KodeTarifErp.Trim();
        var pusat = kode is null ? null : sinkron.TarifCloud.FirstOrDefault(t => t.Kode == kode);
        return (kode, pusat?.Harga ?? input.Tarif);
    }

    private int FacilityId => User.GetFacilityId();

    // Semua query mulai dari sini, jadi otomatis cuma data klinik si user
    private IQueryable<Poli> PoliKlinikIni => db.Poli.Where(p => p.FacilityId == FacilityId);

    // GET /api/poli/publik?fasilitas=KLINIK02  -> daftar poli satu cabang untuk portal pasien (tanpa login)
    [HttpGet("publik")]
    [AllowAnonymous]
    public async Task<ActionResult<List<PoliPublik>>> GetPublik([FromQuery] string? fasilitas)
    {
        var facilityId = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (facilityId is null) return NotFound("Cabang tidak ditemukan.");

        return await db.Poli
            .Where(p => p.FacilityId == facilityId)
            .OrderBy(p => p.Prefix)
            .Select(p => new PoliPublik(p.Id, p.Kode, p.Nama, p.Prefix, p.Tarif, p.Deskripsi, p.Aktif))
            .ToListAsync();
    }

    // GET /api/poli  -> semua poli (semua role boleh lihat)
    [HttpGet]
    public async Task<List<Poli>> GetAll() =>
        await PoliKlinikIni.OrderBy(p => p.Prefix).ToListAsync();

    // GET /api/poli/1  -> satu poli
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Poli>> GetById(int id)
    {
        var poli = await PoliKlinikIni.FirstOrDefaultAsync(p => p.Id == id);
        return poli is null ? NotFound() : poli;
    }

    // POST /api/poli  -> tambah poli baru (Admin cabang saja)
    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<Poli>> Create(PoliRequest input)
    {
        var kode = input.Kode.Trim().ToUpperInvariant();
        var prefix = input.Prefix.Trim().ToUpperInvariant();

        var bentrok = await CekBentrok(kode, prefix, idDikecualikan: null);
        if (bentrok is not null) return Conflict(bentrok);

        var (kodeTarif, tarif) = TentukanTarif(input);
        var poli = new Poli
        {
            FacilityId = FacilityId,
            Kode = kode,
            Nama = input.Nama.Trim(),
            Prefix = prefix,
            Tarif = tarif,
            KodeTarifErp = kodeTarif,
            Deskripsi = input.Deskripsi?.Trim(),
            Aktif = input.Aktif,
        };
        db.Poli.Add(poli);
        Audit.Catat(db, User, "Master Poli", $"Poli {poli.Kode}", "Data baru", null, $"{poli.Nama} · prefix {poli.Prefix} · Rp{poli.Tarif:N0}");
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = poli.Id }, poli);
    }

    // PUT /api/poli/1  -> ubah poli (Admin cabang saja)
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Update(int id, PoliRequest input)
    {
        var poli = await PoliKlinikIni.FirstOrDefaultAsync(p => p.Id == id);
        if (poli is null) return NotFound();

        var kode = input.Kode.Trim().ToUpperInvariant();
        var prefix = input.Prefix.Trim().ToUpperInvariant();

        var bentrok = await CekBentrok(kode, prefix, idDikecualikan: id);
        if (bentrok is not null) return Conflict(bentrok);

        var lama = $"{poli.Kode} · {poli.Nama} · prefix {poli.Prefix} · Rp{poli.Tarif:N0} · {(poli.Aktif ? "Aktif" : "Nonaktif")}";
        poli.Kode = kode;
        poli.Nama = input.Nama.Trim();
        poli.Prefix = prefix;
        (poli.KodeTarifErp, poli.Tarif) = TentukanTarif(input);
        poli.Deskripsi = input.Deskripsi?.Trim();
        poli.Aktif = input.Aktif;
        var baru = $"{poli.Kode} · {poli.Nama} · prefix {poli.Prefix} · Rp{poli.Tarif:N0} · {(poli.Aktif ? "Aktif" : "Nonaktif")}";
        if (lama != baru) Audit.Catat(db, User, "Master Poli", $"Poli {poli.Kode}", "Data poli", lama, baru);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // DELETE /api/poli/1  -> hapus poli (Admin cabang saja)
    // Catatan: nanti kalau poli udah dipakai kunjungan, lebih aman dinonaktifkan (Aktif = false).
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var poli = await PoliKlinikIni.FirstOrDefaultAsync(p => p.Id == id);
        if (poli is null) return NotFound();

        // Poli yang sudah punya jadwal dokter atau kunjungan tidak dihapus (riwayat), cukup dinonaktifkan.
        if (await db.JadwalPraktik.AnyAsync(j => j.PoliId == id) || await db.Kunjungan.AnyAsync(k => k.PoliId == id))
            return Conflict("Poli sudah dipakai jadwal dokter atau kunjungan. Nonaktifkan saja (ubah status ke tidak aktif).");
        db.Poli.Remove(poli);
        Audit.Catat(db, User, "Master Poli", $"Poli {poli.Kode}", "Dihapus", poli.Nama, null);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // Mengembalikan pesan kalau kode atau huruf antrean sudah dipakai poli lain.
    private async Task<string?> CekBentrok(string kode, string prefix, int? idDikecualikan)
    {
        var lain = PoliKlinikIni.Where(p => p.Id != idDikecualikan);
        if (await lain.AnyAsync(p => p.Kode == kode)) return $"Kode '{kode}' sudah dipakai.";
        if (await lain.AnyAsync(p => p.Prefix == prefix)) return $"Huruf antrean '{prefix}' sudah dipakai.";
        return null;
    }
}
