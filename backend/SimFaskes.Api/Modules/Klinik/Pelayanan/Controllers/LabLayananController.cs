using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record LabLayananDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, int PemeriksaanId, string Nama, decimal Harga,
    string? Rujukan, string Status, string? Hasil, string? Catatan, string DimintaOleh, DateTime DimintaPada, string? DiprosesOleh, DateTime? DiprosesPada, string? AlasanBatal);
public record OrderLabRequest([Required, RegularExpression("^(IGD|RI)$")] string Konteks, int RefId, int PemeriksaanId, [StringLength(300)] string? Catatan);
public record HasilLabRequest([Required(ErrorMessage = "Isi hasil pemeriksaan."), StringLength(1000)] string Hasil);
public record BatalLabRequest([Required(ErrorMessage = "Tulis alasan pembatalan."), StringLength(300)] string Alasan);

/// <summary>
/// Order lab untuk pasien IGD / rawat inap: dokter meminta, petugas lab mengisi hasil. Harga disalin saat diminta dan
/// masuk tagihan IGD / rawat inap (kecuali dibatalkan sebelum diperiksa). Rawat jalan tetap memakai order lab di detail kunjungan.
/// </summary>
[ApiController]
[Route("api/lab-layanan")]
[Authorize(Roles = PeranLihat)]
public class LabLayananController(AppDbContext db) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Dokter},{Roles.Perawat},{Roles.Laboratorium},{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private async Task<(int PasienId, string Nomor, bool Aktif)?> KonteksAsync(string konteks, int refId)
    {
        if (konteks == "IGD")
        {
            var i = await db.KunjunganIgd.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == FacilityId).Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync();
            return i is null ? null : (i.PasienId, i.Nomor, i.Status != StatusIgd.Selesai);
        }
        var r = await db.RawatInap.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == FacilityId).Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync();
        return r is null ? null : (r.PasienId, r.Nomor, r.Status == StatusInap.Dirawat);
    }

    private async Task<List<LabLayananDto>> DaftarAsync(IQueryable<LabLayanan> q)
    {
        var baris = await q.AsNoTracking().Include(x => x.Pasien).OrderBy(x => x.DimintaPada).ToListAsync();
        var igd = baris.Where(x => x.Konteks == "IGD").Select(x => x.RefId).Distinct().ToList();
        var ri = baris.Where(x => x.Konteks == "RI").Select(x => x.RefId).Distinct().ToList();
        var nIgd = await db.KunjunganIgd.Where(x => igd.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Nomor);
        var nRi = await db.RawatInap.Where(x => ri.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Nomor);
        return baris.Select(x => new LabLayananDto(x.Id, x.Konteks, x.RefId, (x.Konteks == "IGD" ? nIgd.GetValueOrDefault(x.RefId) : nRi.GetValueOrDefault(x.RefId)) ?? "-",
            x.Pasien?.Nama ?? "", x.Pasien?.NoRm ?? "", x.PemeriksaanLabId, x.Nama, x.Harga, x.Rujukan, x.Status, x.Hasil, x.Catatan, x.DimintaOleh, x.DimintaPada,
            x.DiprosesOleh, x.DiprosesPada, x.AlasanBatal)).ToList();
    }

    // GET /api/lab-layanan?konteks=RI&refId=5
    [HttpGet]
    public Task<List<LabLayananDto>> Daftar([FromQuery] string konteks, [FromQuery] int refId) =>
        DaftarAsync(db.LabLayanan.Where(x => x.FacilityId == FacilityId && x.Konteks == konteks && x.RefId == refId));

    // GET /api/lab-layanan/antrean  -> order lab IGD & rawat inap yang menunggu hasil
    [HttpGet("antrean")]
    [Authorize(Roles = $"{Roles.Laboratorium},{Roles.KepalaKlinik}")]
    public Task<List<LabLayananDto>> Antrean() => DaftarAsync(db.LabLayanan.Where(x => x.FacilityId == FacilityId && x.Status == "DIMINTA"));

    // POST /api/lab-layanan  -> dokter meminta pemeriksaan lab
    [HttpPost]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<List<LabLayananDto>>> Order(OrderLabRequest input)
    {
        var k = await KonteksAsync(input.Konteks, input.RefId);
        if (k is null) return NotFound(input.Konteks == "IGD" ? "Kunjungan IGD tidak ditemukan." : "Data rawat inap tidak ditemukan.");
        if (!k.Value.Aktif) return Conflict(input.Konteks == "IGD" ? "Kunjungan IGD ini sudah selesai." : "Pasien sudah pulang dari rawat inap.");
        var lab = await db.PemeriksaanLab.AsNoTracking().FirstOrDefaultAsync(l => l.Id == input.PemeriksaanId && l.FacilityId == FacilityId && l.Aktif);
        if (lab is null) return BadRequest("Pemeriksaan lab tidak terdaftar di klinik ini.");
        db.LabLayanan.Add(new LabLayanan
        {
            FacilityId = FacilityId, Konteks = input.Konteks, RefId = input.RefId, PasienId = k.Value.PasienId, PemeriksaanLabId = lab.Id, Nama = lab.Nama,
            Harga = lab.Harga, Rujukan = lab.Rujukan, Catatan = string.IsNullOrWhiteSpace(input.Catatan) ? null : input.Catatan.Trim(), DimintaOleh = NamaSaya,
        });
        await db.SaveChangesAsync();
        return await Daftar(input.Konteks, input.RefId);
    }

    // POST /api/lab-layanan/4/hasil  -> petugas lab mengisi hasil
    [HttpPost("{id:int}/hasil")]
    [Authorize(Roles = Roles.Laboratorium)]
    public async Task<ActionResult<List<LabLayananDto>>> Hasil(int id, HasilLabRequest input)
    {
        var l = await db.LabLayanan.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (l is null) return NotFound("Order lab tidak ditemukan.");
        if (l.Status == "BATAL") return Conflict("Order lab ini sudah dibatalkan.");
        l.Hasil = input.Hasil.Trim(); l.Status = "SELESAI"; l.DiprosesOleh = NamaSaya; l.DiprosesPada = DateTime.Now;
        await db.SaveChangesAsync();
        return await Daftar(l.Konteks, l.RefId);
    }

    // POST /api/lab-layanan/4/batal  -> dibatalkan sebelum diperiksa (tidak ditagih). Alasan wajib, tercatat di audit log.
    [HttpPost("{id:int}/batal")]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Laboratorium},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<LabLayananDto>>> Batal(int id, BatalLabRequest input)
    {
        var l = await db.LabLayanan.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (l is null) return NotFound("Order lab tidak ditemukan.");
        if (l.Status != "DIMINTA") return Conflict("Hanya order yang belum diperiksa yang bisa dibatalkan.");
        var k = await KonteksAsync(l.Konteks, l.RefId);
        if (l.Konteks == "RI" && await db.RawatInap.AnyAsync(r => r.Id == l.RefId && r.Status == StatusInap.Pulang)
            || l.Konteks == "IGD" && k is { Aktif: false })
            return Conflict("Tagihan sudah dibayar. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik).");
        l.Status = "BATAL"; l.AlasanBatal = input.Alasan.Trim(); l.DiprosesOleh = NamaSaya; l.DiprosesPada = DateTime.Now;
        Audit.Catat(db, User, "Lab", $"Lab {l.Nama} {k?.Nomor}", "Status", "Diminta", "Batal", input.Alasan, l.Konteks, l.RefId);
        await db.SaveChangesAsync();
        await TagihanLayanan.HitungUlangRiBilaMenungguAsync(db, l.Konteks, l.RefId);
        await db.SaveChangesAsync();
        return await Daftar(l.Konteks, l.RefId);
    }
}
