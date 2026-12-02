using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record MasterTindakanDto(int Id, string? Kode, string? KodeTarif, string Nama, decimal Tarif, string AturanFee, string Konteks = "", List<string>? Poli = null);
public record PetugasTindakanDto(string UserId, string Nama, string Peran, decimal Fee);
public record BhpTindakanDto(int ObatId, string Nama, string Satuan, int Jumlah, decimal Harga, string? NoBatch);
public record TindakanPasienDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string NamaTindakan, string? KodeTarif, decimal Tarif, int Jumlah,
    decimal TotalFee, string? AturanFee, DateTime Waktu, string? Catatan, string Sumber, string Status, string? AlasanBatal, string? DibatalkanOleh,
    string DicatatOleh, List<PetugasTindakanDto> Petugas, List<BhpTindakanDto> Bhp, decimal Subtotal);
public record PetugasTindakanRequest([Required] string UserId, [RegularExpression("^(Dokter|Perawat)$")] string Peran);
public record BhpTindakanRequest(int ObatId, [Range(1, 1000, ErrorMessage = "Jumlah BHP 1 sampai 1000.")] int Jumlah);
public record CatatTindakanRequest([Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId, int TindakanId,
    [Range(1, 50, ErrorMessage = "Jumlah tindakan 1 sampai 50.")] int Jumlah, DateTime? Waktu,
    [Required, MinLength(1, ErrorMessage = "Pilih minimal satu petugas pelaksana.")] List<PetugasTindakanRequest> Petugas,
    List<BhpTindakanRequest>? Bhp, [StringLength(500)] string? Catatan);
public record BatalTindakanRequest([Required(ErrorMessage = "Tulis alasan pembatalan."), StringLength(300)] string Alasan);

/// <summary>
/// Catatan tindakan pasien (rawat jalan & kontrol pasca operasi, IGD, rawat inap): jenis tindakan dari Master Tindakan (tarif pusat),
/// waktu, petugas pelaksana (bisa beberapa dokter/perawat), BHP yang dipakai, catatan. Tindakan masuk tagihan pasien dan
/// menghasilkan jasa medis tiap petugas. Batal/koreksi: tagihan & fee batal, stok BHP kembali, audit log.
/// </summary>
[ApiController]
[Route("api/tindakan")]
[Authorize(Roles = PeranLihat)]
public class TindakanController(AppDbContext db, TindakanService layanan) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Dokter},{Roles.Perawat},{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();

    // GET /api/tindakan/master?konteks=RJ&refId=12  -> Master Tindakan aktif yang berlaku di konteks itu (+ poli kunjungan untuk RJ),
    // dengan tarif + aturan jasa medis dari pusat. Tanpa konteks: semua (dipakai halaman pengaturan).
    [HttpGet("master")]
    public async Task<List<MasterTindakanDto>> Master([FromQuery] string? konteks, [FromQuery] int? refId)
    {
        var semua = await db.TindakanMedis.AsNoTracking().Include(t => t.Poli).ThenInclude(p => p.Poli)
            .Where(t => t.FacilityId == FacilityId && t.Aktif).OrderBy(t => t.Nama).ToListAsync();
        int? poliKunjungan = konteks == "RJ" && refId is int kid
            ? await db.Kunjungan.Where(k => k.Id == kid && k.FacilityId == FacilityId).Select(k => (int?)k.PoliId).FirstOrDefaultAsync() : null;
        var tindakan = semua.Where(t => konteks is null || TindakanService.BolehDipakai(t, konteks, poliKunjungan)).ToList();
        var tarif = await db.TarifPusat.AsNoTracking().Where(t => t.FacilityId == FacilityId).ToDictionaryAsync(t => t.Kode);
        return tindakan.Select(t =>
        {
            var aturan = t.KodeTarif is null ? null : tarif.GetValueOrDefault(t.KodeTarif);
            var contoh = TagihanLayanan.HitungFee(aturan, aturan?.Harga ?? t.Harga, 1, [("-", "-", null, "Dokter"), ("-", "-", null, "Perawat")]);
            return new MasterTindakanDto(t.Id, t.Kode, t.KodeTarif, t.Nama, aturan?.Harga ?? t.Harga,
                aturan?.FeeJenis is null ? "Tanpa jasa medis" : $"{contoh.Uraian} (total Rp{contoh.Total:N0})",
                t.Konteks, t.Poli.Select(p => p.Poli?.Nama ?? "").ToList());
        }).ToList();
    }

    // GET /api/tindakan/petugas  -> dokter & perawat aktif di cabang ini (calon pelaksana)
    [HttpGet("petugas")]
    public Task<List<PetugasDto>> Petugas() => layanan.PetugasAsync(FacilityId);

    private async Task<List<TindakanPasienDto>> DaftarAsync(IQueryable<TindakanPasien> q)
    {
        var baris = await q.AsNoTracking().Include(t => t.Petugas).Include(t => t.Bhp).Include(t => t.Pasien).AsSplitQuery()
            .OrderByDescending(t => t.Waktu).ToListAsync();
        var nomor = new Dictionary<string, string>();
        foreach (var g in baris.GroupBy(t => (t.Konteks, t.RefId)))
            nomor[$"{g.Key.Konteks}:{g.Key.RefId}"] = (await layanan.EpisodeAsync(FacilityId, g.Key.Konteks, g.Key.RefId)).Nomor;
        return baris.Select(t => new TindakanPasienDto(t.Id, t.Konteks, t.RefId, nomor.GetValueOrDefault($"{t.Konteks}:{t.RefId}") ?? "-", t.Pasien?.Nama ?? "",
            t.NamaTindakan, t.KodeTarif, t.Tarif, t.Jumlah, t.TotalFee, t.AturanFee, t.Waktu, t.Catatan, t.Sumber, t.Status, t.AlasanBatal, t.DibatalkanOleh,
            t.DicatatOleh, t.Petugas.Select(p => new PetugasTindakanDto(p.UserId, p.Nama, p.Peran, p.Fee)).ToList(),
            t.Bhp.Select(b => new BhpTindakanDto(b.ObatKlinikId, b.Nama, b.Satuan, b.Jumlah, b.Harga, b.NoBatch)).ToList(),
            t.Status == StatusTindakan.Aktif ? t.Tarif * t.Jumlah + t.Bhp.Sum(b => b.Harga * b.Jumlah) : 0)).ToList();
    }

    // GET /api/tindakan?konteks=RI&refId=5  -> tindakan satu episode (termasuk yang dibatalkan)
    [HttpGet]
    public async Task<ActionResult<List<TindakanPasienDto>>> Daftar([FromQuery] string konteks, [FromQuery] int refId)
    {
        try { await layanan.EpisodeAsync(FacilityId, konteks, refId); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        return await DaftarAsync(db.TindakanPasien.Where(t => t.FacilityId == FacilityId && t.Konteks == konteks && t.RefId == refId));
    }

    // POST /api/tindakan  -> dokter/perawat mencatat tindakan: masuk tagihan, stok BHP berkurang, jasa medis tiap petugas tercatat
    [HttpPost]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Perawat}")]
    public async Task<ActionResult<List<TindakanPasienDto>>> Catat(CatatTindakanRequest input)
    {
        try
        {
            await layanan.CatatAsync(FacilityId, new CatatTindakanData(input.Konteks, input.RefId, input.TindakanId, input.Jumlah, input.Waktu,
                input.Petugas.Select(p => new PetugasTindakan(p.UserId, p.Peran)).ToList(),
                input.Bhp?.Select(b => new BhpTindakan(b.ObatId, b.Jumlah)).ToList(), input.Catatan), User);
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        return await Daftar(input.Konteks, input.RefId);
    }

    // POST /api/tindakan/7/batal  -> koreksi: tindakan & jasa medisnya batal (alasan wajib, audit log), stok BHP kembali
    [HttpPost("{id:int}/batal")]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Perawat},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<List<TindakanPasienDto>>> Batal(int id, BatalTindakanRequest input)
    {
        var t = await db.TindakanPasien.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (t is null) return NotFound("Tindakan tidak ditemukan.");
        // Perawat hanya membatalkan tindakan yang ia catat sendiri; dokter & kepala klinik boleh mengoreksi semua.
        if (!User.HasClaim(AppClaims.Role, Roles.Dokter) && !User.HasClaim(AppClaims.Role, Roles.KepalaKlinik) && t.DicatatOlehUserId != User.GetUserId())
            return StatusCode(403, "Perawat hanya bisa membatalkan tindakan yang ia catat sendiri. Minta dokter atau kepala klinik.");
        if (t.Sumber != "MANUAL") return Conflict("Tindakan dari pemeriksaan dokter rawat jalan dikoreksi lewat koreksi pembayaran kasir.");
        try { await layanan.BatalAsync(FacilityId, id, input.Alasan, User); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        return await Daftar(t.Konteks, t.RefId);
    }
}
