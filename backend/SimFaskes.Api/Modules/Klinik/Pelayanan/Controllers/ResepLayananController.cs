using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ResepLayananDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, string? Alergi,
    int ObatId, string NamaObat, int Jumlah, string Aturan, decimal Harga, string Status, string? PeringatanAlergi,
    string DimintaOleh, DateTime DimintaPada, string? DiprosesOleh, DateTime? DiprosesPada, string? AlasanBatal, string? Racikan = null, bool Bhp = false);
public record MintaObatRequest([Required, RegularExpression("^(IGD|RI)$")] string Konteks, int RefId, int ObatId,
    [Range(1, 1000, ErrorMessage = "Jumlah obat 1 sampai 1000.")] int Jumlah,
    [Required(ErrorMessage = "Isi aturan pakai."), StringLength(150)] string Aturan, [StringLength(300)] string? PeringatanAlergi,
    [StringLength(100)] string? Racikan = null, bool Bhp = false);
public record BatalObatRequest([StringLength(300)] string? Alasan);

/// <summary>
/// Resep obat untuk pasien IGD dan rawat inap: dokter meminta obat, farmasi menyerahkan (stok berkurang, tercatat di kartu stok),
/// lalu obat yang diserahkan masuk tagihan IGD / rawat inap. Rawat jalan tetap memakai resep di detail kunjungan.
/// </summary>
[ApiController]
[Route("api/resep-layanan")]
[Authorize(Roles = PeranLihat)]
public class ResepLayananController(AppDbContext db) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Dokter},{Roles.Perawat},{Roles.Farmasi},{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    /// <summary>Data pasien dan nomor IGD / rawat inap untuk tampilan, sekaligus cek apakah masih boleh diberi obat.</summary>
    private async Task<(int PasienId, string Nomor, bool Aktif)?> KonteksAsync(string konteks, int refId)
    {
        if (konteks == "IGD")
        {
            var i = await db.KunjunganIgd.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == FacilityId)
                .Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync();
            // Setelah disposisi (menunggu bayar) dokter masih boleh memberi obat pulang; ditutup saat sudah dibayar.
            return i is null ? null : (i.PasienId, i.Nomor, i.Status != StatusIgd.Selesai);
        }
        var r = await db.RawatInap.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == FacilityId)
            .Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync();
        return r is null ? null : (r.PasienId, r.Nomor, r.Status == StatusInap.Dirawat);
    }

    private async Task<List<ResepLayananDto>> DaftarAsync(IQueryable<ResepLayanan> q)
    {
        var baris = await q.AsNoTracking().Include(x => x.Pasien).OrderBy(x => x.DimintaPada).ToListAsync();
        // Nomor IGD / rawat inap untuk label (mis. G-003, RI-2611-0001).
        var idIgd = baris.Where(x => x.Konteks == "IGD").Select(x => x.RefId).Distinct().ToList();
        var idRi = baris.Where(x => x.Konteks == "RI").Select(x => x.RefId).Distinct().ToList();
        var nomorIgd = await db.KunjunganIgd.Where(x => idIgd.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Nomor);
        var nomorRi = await db.RawatInap.Where(x => idRi.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Nomor);
        return baris.Select(x => new ResepLayananDto(x.Id, x.Konteks, x.RefId,
            (x.Konteks == "IGD" ? nomorIgd.GetValueOrDefault(x.RefId) : nomorRi.GetValueOrDefault(x.RefId)) ?? "-",
            x.Pasien?.Nama ?? "", x.Pasien?.NoRm ?? "", x.Pasien?.Alergi, x.ObatKlinikId, x.NamaObat, x.Jumlah, x.Aturan, x.Harga, x.Status,
            x.PeringatanAlergi, x.DimintaOleh, x.DimintaPada, x.DiprosesOleh, x.DiprosesPada, x.AlasanBatal, x.Racikan, x.Bhp)).ToList();
    }

    // GET /api/resep-layanan?konteks=IGD&refId=3  -> obat untuk satu pasien IGD / rawat inap
    [HttpGet]
    public Task<List<ResepLayananDto>> Daftar([FromQuery] string konteks, [FromQuery] int refId) =>
        DaftarAsync(db.ResepLayanan.Where(x => x.FacilityId == FacilityId && x.Konteks == konteks && x.RefId == refId));

    // GET /api/resep-layanan/antrean  -> permintaan obat yang menunggu diserahkan farmasi
    [HttpGet("antrean")]
    [Authorize(Roles = $"{Roles.Farmasi},{Roles.KepalaKlinik}")]
    public Task<List<ResepLayananDto>> Antrean() =>
        DaftarAsync(db.ResepLayanan.Where(x => x.FacilityId == FacilityId && x.Status == StatusResepLayanan.Diminta));

    // POST /api/resep-layanan  -> dokter meminta obat untuk pasien IGD / rawat inap
    [HttpPost]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Perawat}")]
    public async Task<ActionResult<List<ResepLayananDto>>> Minta(MintaObatRequest input)
    {
        var konteks = await KonteksAsync(input.Konteks, input.RefId);
        if (konteks is null) return NotFound(input.Konteks == "IGD" ? "Kunjungan IGD tidak ditemukan." : "Data rawat inap tidak ditemukan.");
        if (!konteks.Value.Aktif) return Conflict(input.Konteks == "IGD" ? "Kunjungan IGD ini sudah selesai." : "Pasien sudah pulang dari rawat inap.");
        var obat = await db.ObatKlinik.AsNoTracking().FirstOrDefaultAsync(o => o.Id == input.ObatId && o.FacilityId == FacilityId && o.Aktif);
        if (obat is null) return BadRequest("Obat tidak terdaftar di farmasi klinik ini.");
        if (input.Jumlah > obat.Stok) return Conflict($"Stok {obat.Nama} hanya {obat.Stok}.");
        // Resep obat (termasuk racikan) hanya dari dokter; perawat boleh meminta BHP/alkes (kassa, cairan infus, spuit).
        if (!input.Bhp && !User.HasClaim(AppClaims.Role, Roles.Dokter)) return StatusCode(403, "Resep obat hanya oleh dokter. Perawat meminta BHP/alkes.");

        db.ResepLayanan.Add(new ResepLayanan
        {
            FacilityId = FacilityId, Konteks = input.Konteks, RefId = input.RefId, PasienId = konteks.Value.PasienId,
            ObatKlinikId = obat.Id, NamaObat = obat.Nama, Jumlah = input.Jumlah, Aturan = input.Aturan.Trim(), Harga = obat.Harga,
            PeringatanAlergi = string.IsNullOrWhiteSpace(input.PeringatanAlergi) ? null : input.PeringatanAlergi.Trim(),
            DimintaOleh = NamaSaya, Racikan = string.IsNullOrWhiteSpace(input.Racikan) ? null : input.Racikan.Trim(), Bhp = input.Bhp,
        });
        await db.SaveChangesAsync();
        return await Daftar(input.Konteks, input.RefId);
    }

    // POST /api/resep-layanan/7/batal  -> dokter membatalkan, atau farmasi menolak, permintaan yang belum diserahkan
    [HttpPost("{id:int}/batal")]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Farmasi},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<ResepLayananDto>>> Batal(int id, BatalObatRequest input)
    {
        var r = await db.ResepLayanan.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (r is null) return NotFound("Permintaan obat tidak ditemukan.");
        // Hanya berhasil bila belum diproses petugas lain.
        var berubah = await db.ResepLayanan.Where(x => x.Id == id && x.Status == StatusResepLayanan.Diminta)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, StatusResepLayanan.Batal)
                .SetProperty(x => x.DiprosesOleh, NamaSaya).SetProperty(x => x.DiprosesPada, DateTime.Now)
                .SetProperty(x => x.AlasanBatal, string.IsNullOrWhiteSpace(input.Alasan) ? null : input.Alasan.Trim()));
        if (berubah == 0) return Conflict("Permintaan ini sudah diserahkan atau dibatalkan.");
        return await Daftar(r.Konteks, r.RefId);
    }

    // POST /api/resep-layanan/7/serahkan  -> farmasi menyerahkan obat: stok berkurang dan tercatat di kartu stok
    [HttpPost("{id:int}/serahkan")]
    [Authorize(Roles = $"{Roles.Farmasi},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<ResepLayananDto>>> Serahkan(int id)
    {
        var r = await db.ResepLayanan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (r is null) return NotFound("Permintaan obat tidak ditemukan.");
        var konteks = await KonteksAsync(r.Konteks, r.RefId);

        await using var tx = await db.Database.BeginTransactionAsync();
        var ditandai = await db.ResepLayanan.Where(x => x.Id == id && x.Status == StatusResepLayanan.Diminta)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, StatusResepLayanan.Diserahkan)
                .SetProperty(x => x.DiprosesOleh, NamaSaya).SetProperty(x => x.DiprosesPada, DateTime.Now));
        if (ditandai == 0) return Conflict("Permintaan ini sudah diserahkan atau dibatalkan.");
        // Obat dari batch yang sudah kedaluwarsa tidak boleh diserahkan ke pasien.
        var stokObat = await db.ObatKlinik.Where(o => o.Id == r.ObatKlinikId && o.FacilityId == FacilityId).Select(o => o.Stok).FirstOrDefaultAsync();
        if (await StokBatchService.BolehDijualAsync(db, FacilityId, r.ObatKlinikId, null, stokObat) < r.Jumlah)
            return Conflict($"Stok {r.NamaObat} yang belum kedaluwarsa tidak cukup. Pisahkan batch kedaluwarsa (retur ke pusat) dan minta stok baru.");
        // Syarat stok cukup dicek di database dalam satu perintah, aman walau dua petugas menekan bersamaan.
        var berkurang = await db.ObatKlinik.Where(o => o.Id == r.ObatKlinikId && o.FacilityId == FacilityId && o.Stok >= r.Jumlah)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok - r.Jumlah));
        if (berkurang == 0) return Conflict($"Stok {r.NamaObat} tidak cukup.");  // transaksi dibatalkan otomatis
        var sisa = await db.ObatKlinik.Where(o => o.Id == r.ObatKlinikId).Select(o => o.Stok).FirstAsync();
        var batch = await StokBatchService.KurangiAsync(db, FacilityId, r.ObatKlinikId, null, r.Jumlah, lewatiKedaluwarsa: true);
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = FacilityId, ObatKlinikId = r.ObatKlinikId, Jenis = JenisMutasi.KeluarResep, Jumlah = -r.Jumlah, StokSesudah = sisa, NoBatch = batch,
            Keterangan = $"Resep {(r.Konteks == "IGD" ? "IGD" : "rawat inap")} {konteks?.Nomor}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return await Daftar(r.Konteks, r.RefId);
    }
}
