using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatKlinikDto(int Id, string Nama, string Satuan, decimal Harga, int Stok, string? Batch, string? Kedaluwarsa);
public record LabDto(int Id, string Nama, decimal Harga, string? Rujukan);
public record BayarRequest(string? Metode);
public record PembayaranDto(int KunjunganId, string Penjamin, string MetodeBayar, decimal Konsultasi, decimal Lab, decimal Obat,
    decimal TotalLayanan, decimal DibayarPasien, List<ItemTagihan> Item);
public record ItemTagihan(string Jenis, string Nama, decimal Harga, int Jumlah);

// Data pelayanan klinik di server (sebelumnya di browser): master obat dan lab, detail pelayanan,
// pembayaran kasir, dan penyerahan obat. Data dibatasi ke klinik tempat petugas bertugas.
// Owner tidak diberi akses ke detail pelayanan karena berisi data medis pasien.
[ApiController]
[Route("api/pelayanan")]
[Authorize]
public class PelayananController(AppDbContext db, PelayananService layanan) : ControllerBase
{
    private const string PeranKlinik =
        $"{Roles.Perawat},{Roles.Dokter},{Roles.Laboratorium},{Roles.Kasir},{Roles.Farmasi},{Roles.KepalaKlinik}";
    private const string PeranMaster = $"{PeranKlinik},{Roles.SuperAdmin}";

    private int FacilityId => User.GetFacilityId();
    private IEnumerable<string> Peran => User.Claims.Where(c => c.Type == AppClaims.Role).Select(c => c.Value);

    [HttpGet("obat")]
    [Authorize(Roles = PeranMaster)]
    public async Task<List<ObatKlinikDto>> Obat() =>
        await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif).OrderBy(o => o.Nama)
            .Select(o => new ObatKlinikDto(o.Id, o.Nama, o.Satuan, o.Harga, o.Stok, o.Batch, o.Kedaluwarsa)).ToListAsync();

    [HttpGet("lab")]
    [Authorize(Roles = PeranMaster)]
    public async Task<List<LabDto>> Lab() =>
        await db.PemeriksaanLab.AsNoTracking().Where(l => l.FacilityId == FacilityId && l.Aktif).OrderBy(l => l.Id)
            .Select(l => new LabDto(l.Id, l.Nama, l.Harga, l.Rujukan)).ToListAsync();

    /// <summary>Detail pelayanan semua kunjungan pada satu tanggal: { idKunjungan: { vital, soap, resep, ... } }.</summary>
    [HttpGet("detail")]
    [Authorize(Roles = PeranKlinik)]
    public async Task<Dictionary<int, JsonNode?>> Detail([FromQuery] DateOnly? tanggal)
    {
        var tgl = tanggal ?? KunjunganService.HariIni;
        var baris = await db.KunjunganDetail.AsNoTracking()
            .Where(d => d.Kunjungan!.FacilityId == FacilityId && d.Kunjungan.Tanggal == tgl)
            .Select(d => new { d.KunjunganId, d.Data }).ToListAsync();
        return baris.ToDictionary(d => d.KunjunganId, d => JsonNode.Parse(d.Data));
    }

    /// <summary>Simpan sebagian detail (misalnya tanda vital dari perawat, SOAP dan resep dari dokter, hasil lab).</summary>
    [HttpPut("{id:int}/detail")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Dokter},{Roles.Laboratorium}")]
    public async Task<IActionResult> SimpanDetail(int id, [FromBody] JsonObject perubahan)
    {
        if (!await db.Kunjungan.AnyAsync(k => k.Id == id && k.FacilityId == FacilityId)) return NotFound("Kunjungan tidak ditemukan.");
        try
        {
            await layanan.SimpanDetailAsync(id, perubahan, User.GetUserId());
            return NoContent();
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    [HttpPost("{id:int}/bayar")]
    [Authorize(Roles = Roles.Kasir)]
    public async Task<ActionResult<PembayaranDto>> Bayar(int id, BayarRequest input)
    {
        try
        {
            var p = await layanan.BayarAsync(FacilityId, id, input.Metode, User.GetUserId(), Peran);
            return new PembayaranDto(p.KunjunganId, p.Penjamin, p.MetodeBayar, p.Konsultasi, p.Lab, p.Obat, p.TotalLayanan, p.DibayarPasien,
                p.Item.Select(i => new ItemTagihan(i.Jenis, i.Nama, i.Harga, i.Jumlah)).ToList());
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    [HttpPost("{id:int}/serahkan-obat")]
    [Authorize(Roles = Roles.Farmasi)]
    public async Task<IActionResult> SerahkanObat(int id)
    {
        try
        {
            await layanan.SerahkanObatAsync(FacilityId, id, User.GetUserId(), Peran);
            return NoContent();
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }
}
