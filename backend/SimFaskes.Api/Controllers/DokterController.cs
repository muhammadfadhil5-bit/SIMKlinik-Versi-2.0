using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record DokterPublik(int Id, string Nama, int PoliId, string? Spesialisasi, int[] Hari, string[] Jam);

[ApiController]
[Route("api/dokter")]
public class DokterController(AppDbContext db) : ControllerBase
{
    // GET /api/dokter/publik?fasilitas=KLINIK02  -> dokter aktif satu cabang dan jadwalnya untuk portal pasien
    [HttpGet("publik")]
    [AllowAnonymous]
    public async Task<ActionResult<List<DokterPublik>>> GetPublik([FromQuery] string? fasilitas)
    {
        var facilityId = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (facilityId is null) return NotFound("Cabang tidak ditemukan.");

        var daftar = await db.Dokter.AsNoTracking()
            .Where(d => d.FacilityId == facilityId && d.Aktif)
            .OrderBy(d => d.PoliId).ThenBy(d => d.Id)
            .ToListAsync();

        return daftar.Select(d => new DokterPublik(d.Id, d.Nama, d.PoliId, d.Spesialisasi,
            d.HariPraktik.Split(',').Select(int.Parse).ToArray(),
            d.JamPraktik.Split(','))).ToList();
    }

    // GET /api/dokter/1/slot-terisi?tanggal=2026-11-20  -> jam yang sudah dipesan
    [HttpGet("{id:int}/slot-terisi")]
    [AllowAnonymous]
    public async Task<List<string>> GetSlotTerisi(int id, [FromQuery] DateOnly tanggal) =>
        await db.Kunjungan.AsNoTracking()
            .Where(k => k.DokterId == id && k.Tanggal == tanggal && k.JamJanji != null && k.Status != StatusKunjungan.Cancelled)
            .Select(k => k.JamJanji!)
            .ToListAsync();
}
