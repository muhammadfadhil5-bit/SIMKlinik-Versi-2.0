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

        // Satu baris per dokter per poli, dari jadwal praktik yang diatur admin cabang. Dokter nonaktif (dari pusat) tidak tampil.
        var jadwal = await db.JadwalPraktik.AsNoTracking().Include(j => j.Dokter)
            .Where(j => j.FacilityId == facilityId && j.Aktif && j.Dokter!.Aktif)
            .ToListAsync();

        return jadwal.GroupBy(j => new { j.DokterId, j.PoliId }).OrderBy(g => g.Key.PoliId).ThenBy(g => g.Key.DokterId)
            .Select(g => new DokterPublik(g.Key.DokterId, g.First().Dokter!.Nama, g.Key.PoliId, g.First().Dokter!.Spesialisasi,
                [.. g.SelectMany(j => j.Hari.Split(',', StringSplitOptions.RemoveEmptyEntries)).Select(int.Parse).Distinct().Order()],
                [.. g.SelectMany(j => j.Slot.Split(',', StringSplitOptions.RemoveEmptyEntries)).Distinct().Order()]))
            .ToList();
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
