using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record PromoDto(int Id, string Kode, string Nama, string? Deskripsi, string BerlakuUntuk, string JenisDiskon, decimal NilaiDiskon,
    decimal HargaPaket, decimal MinimalBelanja, decimal MaksimalDiskon, DateOnly? Mulai, DateOnly? Selesai, string KodeObat, string Kategori);

/// <summary>
/// Promo dari pusat yang sedang berlaku di cabang ini (hanya baca; dibuat & diubah tim marketing di cloud ERP).
/// Kasir melihat daftar ini; potongannya dihitung otomatis di server saat transaksi. Versi publik dipakai label promo di landing.
/// </summary>
[ApiController]
[Route("api/promo")]
public class PromoController(AppDbContext db) : ControllerBase
{
    private IQueryable<PromoPusat> Berlaku(int facilityId)
    {
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        return db.PromoPusat.AsNoTracking().Where(p => p.FacilityId == facilityId && p.Aktif
            && (p.Mulai == null || p.Mulai <= hariIni) && (p.Selesai == null || p.Selesai >= hariIni));
    }

    private static PromoDto KeDto(PromoPusat p) => new(p.Id, p.Kode, p.Nama, p.Deskripsi, p.BerlakuUntuk, p.JenisDiskon, p.NilaiDiskon, p.HargaPaket,
        p.MinimalBelanja, p.MaksimalDiskon, p.Mulai, p.Selesai, p.KodeObat, p.Kategori);

    // GET /api/promo  -> promo yang berlaku hari ini di cabang petugas
    [HttpGet]
    [Authorize]
    public async Task<List<PromoDto>> Aktif() =>
        (await Berlaku(User.GetFacilityId()).OrderBy(p => p.Selesai).ToListAsync()).Select(KeDto).ToList();

    // GET /api/promo/publik?fasilitas=KLINIK01  -> label promo di landing / halaman cabang (tanpa login)
    [HttpGet("publik")]
    [AllowAnonymous]
    public async Task<ActionResult<List<PromoDto>>> Publik([FromQuery] string? fasilitas)
    {
        var id = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (id is null) return NotFound("Cabang tidak ditemukan.");
        return (await Berlaku(id.Value).OrderBy(p => p.Selesai).Take(20).ToListAsync()).Select(KeDto).ToList();
    }
}
