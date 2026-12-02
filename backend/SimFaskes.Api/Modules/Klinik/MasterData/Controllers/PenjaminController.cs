using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record PenjaminPasienRequest([Required, RegularExpression("^(BPJS Kesehatan|Asuransi Swasta)$", ErrorMessage = "Kategori penjamin: BPJS Kesehatan atau Asuransi Swasta.")] string Kategori,
    [Required(ErrorMessage = "Isi nama penjamin."), StringLength(100)] string Nama, [StringLength(40)] string? NomorKartu, [StringLength(100)] string? Keterangan, bool Aktif = true);
public record ItemPribadiRequest([Required, StringLength(60)] string Kunci,
    [Required(ErrorMessage = "Tulis alasan."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan.")] string Alasan);

/// <summary>
/// Multi-penjamin: daftar penjamin milik pasien (dikelola pendaftaran), rincian tagihan per episode dikelompokkan per penjamin,
/// dan pemindahan item yang tidak ditanggung penjamin ke tagihan pribadi pasien oleh kasir (alasan wajib, audit log).
/// </summary>
[ApiController]
[Route("api/penjamin")]
[Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Kasir},{Roles.KepalaKlinik},{Roles.Dokter},{Roles.Perawat}")]
public class PenjaminController(AppDbContext db, PelayananService pelayanan) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    // GET /api/penjamin/pasien/5  -> pilihan penjamin pasien: Umum + penjamin aktif miliknya
    [HttpGet("pasien/{pasienId:int}")]
    public async Task<ActionResult<List<PilihanPenjamin>>> Daftar(int pasienId)
    {
        try { return await PenjaminLayanan.DaftarAsync(db, FacilityId, pasienId); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    // POST /api/penjamin/pasien/5  -> tambah penjamin pasien (kartu BPJS / polis asuransi)
    [HttpPost("pasien/{pasienId:int}")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<PilihanPenjamin>>> Tambah(int pasienId, PenjaminPasienRequest input)
    {
        if (!await db.Pasien.AnyAsync(p => p.Id == pasienId && p.FacilityId == FacilityId)) return NotFound("Pasien tidak ditemukan.");
        var nama = input.Kategori == KategoriPenjamin.Bpjs ? KategoriPenjamin.Bpjs : input.Nama.Trim();
        if (await db.PenjaminPasien.AnyAsync(x => x.PasienId == pasienId && x.Aktif && x.Kategori == input.Kategori && x.Nama == nama && x.NomorKartu == input.NomorKartu))
            return Conflict("Penjamin itu sudah terdaftar untuk pasien ini.");
        db.PenjaminPasien.Add(new PenjaminPasien
        {
            FacilityId = FacilityId, PasienId = pasienId, Kategori = input.Kategori, Nama = nama,
            NomorKartu = string.IsNullOrWhiteSpace(input.NomorKartu) ? null : input.NomorKartu.Trim(), Keterangan = string.IsNullOrWhiteSpace(input.Keterangan) ? null : input.Keterangan.Trim(),
        });
        Audit.Catat(db, User, "Pasien", $"Penjamin pasien #{pasienId}", "Penjamin baru", null, $"{nama} {input.NomorKartu}".Trim());
        await db.SaveChangesAsync();
        return await Daftar(pasienId);
    }

    // PUT /api/penjamin/5  -> ubah / nonaktifkan penjamin pasien
    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<PilihanPenjamin>>> Ubah(int id, PenjaminPasienRequest input)
    {
        var x = await db.PenjaminPasien.FirstOrDefaultAsync(p => p.Id == id && p.FacilityId == FacilityId);
        if (x is null) return NotFound("Penjamin tidak ditemukan.");
        var lama = $"{x.Nama} {x.NomorKartu} {(x.Aktif ? "aktif" : "nonaktif")}";
        x.Kategori = input.Kategori; x.Nama = input.Kategori == KategoriPenjamin.Bpjs ? KategoriPenjamin.Bpjs : input.Nama.Trim();
        x.NomorKartu = string.IsNullOrWhiteSpace(input.NomorKartu) ? null : input.NomorKartu.Trim();
        x.Keterangan = string.IsNullOrWhiteSpace(input.Keterangan) ? null : input.Keterangan.Trim(); x.Aktif = input.Aktif;
        Audit.Catat(db, User, "Pasien", $"Penjamin pasien #{x.PasienId}", "Penjamin", lama, $"{x.Nama} {x.NomorKartu} {(x.Aktif ? "aktif" : "nonaktif")}");
        await db.SaveChangesAsync();
        return await Daftar(x.PasienId);
    }

    /// <summary>Rincian tagihan episode (dikelompokkan per penjamin) + apakah masih boleh diubah (belum dibayar).</summary>
    private async Task<(RincianTagihan? Rincian, string? Nomor, bool Terbuka)> RincianAsync(string konteks, int refId)
    {
        switch (konteks)
        {
            case "RJ":
                var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == FacilityId);
                if (k is null) return (null, null, false);
                return (await TagihanLayanan.RawatJalanAsync(db, k, await pelayanan.BarisRawatJalanAsync(FacilityId, refId)), k.NomorAntrean,
                    !await db.Pembayaran.AnyAsync(p => p.KunjunganId == refId));
            case "IGD":
                var i = await db.KunjunganIgd.AsNoTracking().FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == FacilityId);
                return i is null ? (null, null, false) : (await TagihanLayanan.IgdAsync(db, i), i.Nomor, i.Status != StatusIgd.Selesai);
            case "RI":
                var r = await db.RawatInap.AsNoTracking().Include(x => x.Catatan).Include(x => x.Segmen).FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == FacilityId);
                return r is null ? (null, null, false) : (await TagihanLayanan.RawatInapAsync(db, r), r.Nomor, r.Status != StatusInap.Pulang);
            default: return (null, null, false);
        }
    }

    // GET /api/penjamin/tagihan/RJ/12  -> rincian tagihan episode per penjamin + total yang dibayar pasien sendiri
    [HttpGet("tagihan/{konteks}/{refId:int}")]
    public async Task<ActionResult<RincianTagihan>> Tagihan(string konteks, int refId)
    {
        var (rincian, _, _) = await RincianAsync(konteks, refId);
        return rincian is null ? NotFound("Tagihan tidak ditemukan.") : rincian;
    }

    // POST /api/penjamin/tagihan/RI/5/pribadi  -> item tidak ditanggung penjamin dipindah ke tagihan pribadi pasien (alasan wajib)
    [HttpPost("tagihan/{konteks}/{refId:int}/pribadi")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RincianTagihan>> KePribadi(string konteks, int refId, ItemPribadiRequest input) => await PindahAsync(konteks, refId, input, true);

    // POST /api/penjamin/tagihan/RI/5/penjamin  -> item dikembalikan ke penjamin (alasan wajib)
    [HttpPost("tagihan/{konteks}/{refId:int}/penjamin")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RincianTagihan>> KePenjamin(string konteks, int refId, ItemPribadiRequest input) => await PindahAsync(konteks, refId, input, false);

    private async Task<ActionResult<RincianTagihan>> PindahAsync(string konteks, int refId, ItemPribadiRequest input, bool kePribadi)
    {
        var (rincian, nomor, terbuka) = await RincianAsync(konteks, refId);
        if (rincian is null) return NotFound("Tagihan tidak ditemukan.");
        if (!terbuka) return Conflict("Tagihan sudah dibayar. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik).");
        var baris = rincian.Baris.FirstOrDefault(b => b.Kunci == input.Kunci);
        if (baris is null) return BadRequest("Item tagihan tidak ditemukan.");
        var ada = await db.ItemPribadi.FirstOrDefaultAsync(p => p.FacilityId == FacilityId && p.Konteks == konteks && p.RefId == refId && p.Kunci == input.Kunci && p.Aktif);
        if (kePribadi)
        {
            if (ada is not null) return Conflict("Item ini sudah di tagihan pribadi.");
            if (!KategoriPenjamin.Menanggung(baris.Kategori)) return BadRequest("Item ini tidak ditanggung penjamin (sudah dibayar pasien).");
            db.ItemPribadi.Add(new ItemPribadi { FacilityId = FacilityId, Konteks = konteks, RefId = refId, Kunci = input.Kunci, NamaItem = baris.Nama, Alasan = input.Alasan.Trim(), OlehNama = NamaSaya });
        }
        else
        {
            if (ada is null) return Conflict("Item ini tidak ada di tagihan pribadi.");
            ada.Aktif = false;
        }
        Audit.Catat(db, User, "Kasir", $"Tagihan {nomor}", $"Penjamin item: {baris.Nama}", kePribadi ? baris.Penjamin : "Pribadi (pasien)",
            kePribadi ? "Pribadi (pasien)" : "Penjamin episode", input.Alasan, konteks, refId);
        await db.SaveChangesAsync();
        await TagihanLayanan.HitungUlangRiBilaMenungguAsync(db, konteks, refId);
        await db.SaveChangesAsync();
        return (await RincianAsync(konteks, refId)).Rincian!;
    }
}
