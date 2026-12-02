using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatResepKasirDto(int Posisi, int? Komponen, string? Racikan, int ObatId, string Nama, int Jumlah, decimal Harga, int Stok, int KebutuhanTotal,
    bool Cukup, string? ZatAktif, string? Kekuatan, string? BentukSediaan, bool BisaDisubstitusi, SubstitusiDto? Substitusi);
public record SubstitusiDto(int Id, int Posisi, int? Komponen, int ObatAsalId, string NamaAsal, decimal HargaAsal, int ObatBaruId, string NamaBaru, decimal HargaBaru,
    int Jumlah, string Alasan, string OlehNama, DateTime Waktu);
public record PenggantiDto(int ObatId, string Nama, string Satuan, decimal Harga, int Stok, string ZatAktif, string Kekuatan, string BentukSediaan);
public record SubstitusiRequest(int Posisi, int? Komponen, int ObatIdBaru,
    [Required(ErrorMessage = "Tulis alasan penggantian obat."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan penggantian obat.")] string Alasan);
public record KembalikanResepRequest([Required(ErrorMessage = "Tulis catatan untuk dokter."), StringLength(300)] string Catatan);

/// <summary>
/// Substitusi obat oleh kasir SEBELUM pembayaran (resep baru diteruskan ke farmasi setelah dibayar). Kasir melihat stok tiap obat resep;
/// bila kosong/kurang, obat bisa diganti HANYA dengan obat setara: zat aktif, kekuatan, dan bentuk sediaan sama (dicek di server).
/// Selain itu resep dikembalikan ke dokter. Alasan wajib; obat asli + pengganti + alasan + petugas + waktu disimpan dan tercatat di audit log.
/// Harga tagihan otomatis mengikuti obat pengganti (kasir menghitung dari master obat).
/// </summary>
[ApiController]
[Route("api/kasir/resep")]
[Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik},{Roles.Dokter},{Roles.Farmasi}")]
public class ResepKasirController(AppDbContext db, PelayananService pelayanan, KunjunganService kunjungan) : ControllerBase
{
    private const string PeranKasir = $"{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private static int Angka(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : n is JsonValue d && d.TryGetValue<decimal>(out var dd) ? (int)dd : 0;

    /// <summary>Baris obat resep: (posisi, komponen racikan atau null, node obatnya).</summary>
    private static IEnumerable<(int Posisi, int? Komponen, string? Racikan, JsonObject Node)> BarisObat(JsonArray resep)
    {
        for (var i = 0; i < resep.Count; i++)
        {
            if (resep[i] is not JsonObject r) continue;
            if (r["racikan"]?["komponen"] is JsonArray komp)
            {
                for (var j = 0; j < komp.Count; j++)
                    if (komp[j] is JsonObject c) yield return (i, j, r["nama"]?.ToString(), c);
            }
            else yield return (i, null, null, r);
        }
    }

    private async Task<Kunjungan?> KunjunganAsync(int id) => await db.Kunjungan.FirstOrDefaultAsync(k => k.Id == id && k.FacilityId == FacilityId);

    // GET /api/kasir/resep/12  -> obat di resep kunjungan beserta stok (yang belum kedaluwarsa) dan substitusi yang sudah dilakukan
    [HttpGet("{kunjunganId:int}")]
    public async Task<ActionResult<List<ObatResepKasirDto>>> Resep(int kunjunganId)
    {
        if (await KunjunganAsync(kunjunganId) is null) return NotFound("Kunjungan tidak ditemukan.");
        var detail = await pelayanan.BacaDetailAsync(kunjunganId);
        var baris = BarisObat(detail["resep"] as JsonArray ?? []).ToList();
        var ids = baris.Select(b => Angka(b.Node["obatId"])).Where(i => i > 0).Distinct().ToList();
        var obat = await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var stok = new Dictionary<int, int>();
        foreach (var o in obat.Values) stok[o.Id] = await StokBatchService.BolehDijualAsync(db, FacilityId, o.Id, null, o.Stok);
        // Kebutuhan per obat dijumlahkan (obat yang sama di resep biasa & racikan).
        var butuh = baris.GroupBy(b => Angka(b.Node["obatId"])).ToDictionary(g => g.Key, g => g.Sum(b => Angka(b.Node["jumlah"])));
        var subs = (await db.SubstitusiObat.AsNoTracking().Where(s => s.KunjunganId == kunjunganId && s.FacilityId == FacilityId).OrderBy(s => s.Id).ToListAsync())
            .GroupBy(s => (s.Posisi, s.Komponen)).ToDictionary(g => g.Key, g => g.Last());
        return baris.Select(b =>
        {
            var id = Angka(b.Node["obatId"]);
            obat.TryGetValue(id, out var o);
            var s = stok.GetValueOrDefault(id);
            subs.TryGetValue((b.Posisi, b.Komponen), out var sub);
            return new ObatResepKasirDto(b.Posisi, b.Komponen, b.Racikan, id, o?.Nama ?? b.Node["nama"]?.ToString() ?? "-", Angka(b.Node["jumlah"]), o?.Harga ?? 0, s,
                butuh.GetValueOrDefault(id), s >= butuh.GetValueOrDefault(id), o?.ZatAktif, o?.Kekuatan, o?.BentukSediaan, o is not null && ObatSetara.Kunci(o) is not null,
                sub is null ? null : KeDto(sub));
        }).ToList();
    }

    private static SubstitusiDto KeDto(SubstitusiObat s) => new(s.Id, s.Posisi, s.Komponen, s.ObatAsalId, s.NamaAsal, s.HargaAsal, s.ObatBaruId, s.NamaBaru, s.HargaBaru,
        s.Jumlah, s.Alasan, s.OlehNama, s.Waktu);

    // GET /api/kasir/resep/12/substitusi  -> riwayat substitusi kunjungan ini (dilihat dokter, farmasi, kasir)
    [HttpGet("{kunjunganId:int}/substitusi")]
    public async Task<List<SubstitusiDto>> Riwayat(int kunjunganId) =>
        (await db.SubstitusiObat.AsNoTracking().Where(s => s.KunjunganId == kunjunganId && s.FacilityId == FacilityId).OrderBy(s => s.Id).ToListAsync()).Select(KeDto).ToList();

    // GET /api/kasir/resep/pengganti?obatId=3&jumlah=10  -> HANYA obat setara (zat aktif, kekuatan, bentuk sediaan sama), aktif, selain obat itu
    [HttpGet("pengganti")]
    [Authorize(Roles = PeranKasir)]
    public async Task<ActionResult<List<PenggantiDto>>> Pengganti([FromQuery] int obatId, [FromQuery] int jumlah = 0)
    {
        var asal = await db.ObatKlinik.AsNoTracking().FirstOrDefaultAsync(o => o.Id == obatId && o.FacilityId == FacilityId);
        if (asal is null) return NotFound("Obat tidak ditemukan.");
        var kunci = ObatSetara.Kunci(asal);
        if (kunci is null) return new List<PenggantiDto>();   // zat aktif/kekuatan/bentuk tidak lengkap → tidak ada pengganti
        var calon = (await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif && o.Id != obatId).ToListAsync())
            .Where(o => ObatSetara.Kunci(o) == kunci).ToList();
        var hasil = new List<PenggantiDto>();
        foreach (var o in calon)
            hasil.Add(new PenggantiDto(o.Id, o.Nama, o.Satuan, o.Harga, await StokBatchService.BolehDijualAsync(db, FacilityId, o.Id, null, o.Stok), o.ZatAktif!, o.Kekuatan!, o.BentukSediaan!));
        return hasil.OrderByDescending(h => h.Stok >= jumlah).ThenBy(h => h.Harga).ToList();
    }

    // POST /api/kasir/resep/12/ganti  -> ganti satu obat resep dengan obat setara (alasan wajib). Ditolak bila zat aktif/kekuatan/bentuk beda.
    [HttpPost("{kunjunganId:int}/ganti")]
    [Authorize(Roles = PeranKasir)]
    public async Task<ActionResult<List<ObatResepKasirDto>>> Ganti(int kunjunganId, SubstitusiRequest input)
    {
        var k = await KunjunganAsync(kunjunganId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing || await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId))
            return Conflict("Obat hanya bisa diganti sebelum pembayaran (resep belum diteruskan ke farmasi).");
        var detail = await pelayanan.BacaDetailAsync(kunjunganId);
        if (detail["resep"]?.DeepClone() is not JsonArray resep) return BadRequest("Kunjungan ini tidak punya resep.");
        var baris = BarisObat(resep).FirstOrDefault(b => b.Posisi == input.Posisi && b.Komponen == input.Komponen);
        if (baris.Node is null) return BadRequest("Obat resep tidak ditemukan.");

        var asalId = Angka(baris.Node["obatId"]);
        var asal = await db.ObatKlinik.AsNoTracking().FirstOrDefaultAsync(o => o.Id == asalId && o.FacilityId == FacilityId);
        var baru = await db.ObatKlinik.AsNoTracking().FirstOrDefaultAsync(o => o.Id == input.ObatIdBaru && o.FacilityId == FacilityId && o.Aktif);
        if (asal is null || baru is null) return BadRequest("Obat tidak terdaftar di farmasi klinik ini.");
        if (asal.Id == baru.Id) return BadRequest("Obat pengganti sama dengan obat asli.");
        // Aturan inti: hanya obat setara. Zat aktif / kekuatan / bentuk berbeda = keputusan klinis dokter → kembalikan ke dokter.
        if (!ObatSetara.Setara(asal, baru))
            return BadRequest($"{baru.Nama} tidak setara dengan {asal.Nama} (zat aktif, kekuatan, atau bentuk sediaan berbeda). " +
                "Penggantian seperti ini harus diputuskan dokter: kembalikan resep ke dokter.");

        var jumlah = Angka(baris.Node["jumlah"]);
        baris.Node["obatId"] = baru.Id;
        baris.Node["nama"] = baru.Nama;
        if (input.Komponen is null) baris.Node["harga"] = baru.Harga;
        else if (resep[input.Posisi] is JsonObject racik && racik["racikan"]?["komponen"] is JsonArray komp)
        {
            // Harga per bungkus racikan dihitung ulang dari harga komponen terbaru.
            var idKomp = komp.Select(c => Angka(c?["obatId"])).Distinct().ToList();
            var harga = await db.ObatKlinik.Where(o => idKomp.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Harga);
            var total = komp.Sum(c => harga.GetValueOrDefault(Angka(c?["obatId"])) * Angka(c?["jumlah"]));
            var bungkus = Math.Max(1, Angka(racik["jumlah"]));
            racik["harga"] = Math.Round(total / bungkus, 2);
        }

        var s = new SubstitusiObat
        {
            FacilityId = FacilityId, KunjunganId = kunjunganId, Posisi = input.Posisi, Komponen = input.Komponen, ObatAsalId = asal.Id, NamaAsal = asal.Nama,
            HargaAsal = asal.Harga, ObatBaruId = baru.Id, NamaBaru = baru.Nama, HargaBaru = baru.Harga, Jumlah = jumlah, Alasan = input.Alasan.Trim(),
            OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        };
        await using var tx = await db.Database.BeginTransactionAsync();
        db.SubstitusiObat.Add(s);
        Audit.Catat(db, User, "Kasir", $"Resep {k.NomorAntrean}", "Substitusi obat",
            $"{asal.Nama} ×{jumlah} @Rp{asal.Harga:N0}", $"{baru.Nama} ×{jumlah} @Rp{baru.Harga:N0}", s.Alasan, "RJ", kunjunganId);
        await db.SaveChangesAsync();
        await pelayanan.SimpanDetailAsync(kunjunganId, new JsonObject { ["resep"] = resep }, User.GetUserId(), dariServer: true);
        await tx.CommitAsync();
        return await Resep(kunjunganId);
    }

    // POST /api/kasir/resep/12/kembalikan  -> obat tidak tersedia & tidak ada pengganti setara: kunjungan kembali ke dokter dengan catatan
    [HttpPost("{kunjunganId:int}/kembalikan")]
    [Authorize(Roles = PeranKasir)]
    public async Task<IActionResult> Kembalikan(int kunjunganId, KembalikanResepRequest input)
    {
        var k = await KunjunganAsync(kunjunganId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing || await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId))
            return Conflict("Resep hanya bisa dikembalikan ke dokter sebelum pembayaran.");
        var catatan = $"{input.Catatan.Trim()} — {NamaSaya}, {DateTime.Now:dd MMM HH:mm}";
        Audit.Catat(db, User, "Kasir", $"Resep {k.NomorAntrean}", "Status", "Kasir", "Dikembalikan ke dokter", input.Catatan, "RJ", kunjunganId);
        await db.SaveChangesAsync();
        await pelayanan.SimpanDetailAsync(kunjunganId, new JsonObject { ["catatanKasir"] = catatan }, User.GetUserId(), dariServer: true);
        try { await kunjungan.PindahStatusAsync(FacilityId, kunjunganId, StatusKunjungan.InConsultation, User.FindAll(AppClaims.Role).Select(c => c.Value), User.GetUserId()); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        return NoContent();
    }
}
