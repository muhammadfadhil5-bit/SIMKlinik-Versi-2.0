using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record MutasiDto(long Id, string Obat, string Jenis, int Jumlah, int StokSesudah, string? Keterangan, DateTime Waktu, string? Oleh);
public record OpnameItem(int ObatId, [Range(0, 1_000_000)] int StokFisik);
public record OpnameRequest([Required] List<OpnameItem> Item, [StringLength(150)] string? Catatan);
public record TerimaBarangRequest(int ObatId, [Range(1, 1_000_000, ErrorMessage = "Jumlah minimal 1.")] int Jumlah,
    [StringLength(30)] string? Batch, [RegularExpression(@"^\d{4}-\d{2}$", ErrorMessage = "Kedaluwarsa format YYYY-MM.")] string? Kedaluwarsa,
    [StringLength(150)] string? Pemasok);
public record HasilOpname(int Disesuaikan, int Sama);

/// <summary>
/// Stok farmasi klinik: penerimaan barang, stok opname (hitung fisik), dan riwayat mutasi (kartu stok).
/// Setiap perubahan stok tercatat siapa, kapan, berapa, dan sisa sesudahnya.
/// </summary>
[ApiController]
[Route("api/farmasi")]
[Authorize(Roles = $"{Roles.Farmasi},{Roles.KepalaKlinik},{Roles.Admin}")]
public class FarmasiStokController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    // GET /api/farmasi/mutasi?obatId=3  -> riwayat mutasi terbaru (semua obat atau satu obat)
    [HttpGet("mutasi")]
    public async Task<List<MutasiDto>> Mutasi([FromQuery] int? obatId) =>
        await db.MutasiStok.AsNoTracking()
            .Where(m => m.FacilityId == FacilityId && m.ObatKlinikId != null && (obatId == null || m.ObatKlinikId == obatId))
            .OrderByDescending(m => m.Id).Take(200)
            .Select(m => new MutasiDto(m.Id, m.Obat!.Nama, m.Jenis, m.Jumlah, m.StokSesudah, m.Keterangan, m.Waktu, m.OlehNama))
            .ToListAsync();

    // POST /api/farmasi/terima  -> penerimaan barang (stok bertambah, batch & kedaluwarsa diperbarui)
    [HttpPost("terima")]
    [Authorize(Roles = $"{Roles.Farmasi},{Roles.KepalaKlinik},{Roles.Admin}")]
    public async Task<IActionResult> Terima(TerimaBarangRequest input)
    {
        var obat = await db.ObatKlinik.FirstOrDefaultAsync(o => o.Id == input.ObatId && o.FacilityId == FacilityId);
        if (obat is null) return NotFound("Obat tidak ditemukan.");

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.ObatKlinik.Where(o => o.Id == obat.Id).ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + input.Jumlah));
        await db.Entry(obat).ReloadAsync();
        if (!string.IsNullOrWhiteSpace(input.Batch)) obat.Batch = input.Batch.Trim();
        if (!string.IsNullOrWhiteSpace(input.Kedaluwarsa)) obat.Kedaluwarsa = input.Kedaluwarsa;
        var noBatch = string.IsNullOrWhiteSpace(input.Batch) ? $"TERIMA-{DateTime.Now:yyyyMMdd}" : input.Batch.Trim();
        await StokBatchService.TambahAsync(db, FacilityId, obat.Id, null, noBatch, input.Kedaluwarsa, input.Jumlah, "PENERIMAAN");
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = FacilityId, ObatKlinikId = obat.Id, Jenis = JenisMutasi.Masuk, Jumlah = input.Jumlah, StokSesudah = obat.Stok, NoBatch = $"{noBatch}×{input.Jumlah}",
            Keterangan = string.Join(" · ", new[] { input.Pemasok, input.Batch is { Length: > 0 } b ? $"batch {b}" : null }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } k ? k : "Penerimaan barang",
            OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // POST /api/farmasi/opname  -> stok opname: stok sistem disamakan dengan hitung fisik, selisihnya dicatat
    [HttpPost("opname")]
    [Authorize(Roles = $"{Roles.Farmasi},{Roles.KepalaKlinik},{Roles.Admin}")]
    public async Task<ActionResult<HasilOpname>> Opname(OpnameRequest input)
    {
        if (input.Item.Count == 0) return BadRequest("Isi minimal satu hasil hitung fisik.");
        var ids = input.Item.Select(i => i.ObatId).Distinct().ToList();
        var obat = await db.ObatKlinik.Where(o => o.FacilityId == FacilityId && ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        if (obat.Count != ids.Count) return BadRequest("Ada obat yang tidak terdaftar di klinik ini.");

        var catatan = string.IsNullOrWhiteSpace(input.Catatan) ? "Stok opname" : $"Stok opname · {input.Catatan.Trim()}";
        int disesuaikan = 0, sama = 0;
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var item in input.Item.GroupBy(i => i.ObatId).Select(g => g.Last()))
        {
            var o = obat[item.ObatId];
            var selisih = item.StokFisik - o.Stok;
            if (selisih == 0) { sama++; continue; }
            Audit.Catat(db, User, "Stok Farmasi", $"Obat {o.Nama}", "Opname", o.Stok.ToString(), item.StokFisik.ToString(), catatan);
            o.Stok = item.StokFisik;
            var batch = await StokBatchService.SesuaikanAsync(db, FacilityId, o.Id, null, selisih);
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = FacilityId, ObatKlinikId = o.Id, Jenis = JenisMutasi.Opname, Jumlah = selisih, StokSesudah = o.Stok, NoBatch = batch,
                Keterangan = catatan, OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
            });
            disesuaikan++;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new HasilOpname(disesuaikan, sama);
    }

    // ================= Penyesuaian stok, kedaluwarsa, retur ke pusat (farmasi klinik) =================

    // POST /api/farmasi/penyesuaian  -> koreksi stok satu obat dengan ALASAN wajib (kartu stok + audit log)
    [HttpPost("penyesuaian")]
    public async Task<IActionResult> Penyesuaian(PenyesuaianRequest input)
    {
        var o = await db.ObatKlinik.FirstOrDefaultAsync(x => x.Id == input.ObatId && x.FacilityId == FacilityId);
        if (o is null) return NotFound("Obat tidak ditemukan.");
        if (o.Stok == input.StokBaru) return BadRequest("Stok baru sama dengan stok sistem.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var selisih = input.StokBaru - o.Stok;
        var alasan = $"Penyesuaian: {input.Alasan.Trim()}";
        Audit.Catat(db, User, "Stok Farmasi", $"Obat {o.Nama}", "Penyesuaian stok", o.Stok.ToString(), input.StokBaru.ToString(), alasan);
        var batch = await StokBatchService.SesuaikanAsync(db, FacilityId, o.Id, null, selisih);
        o.Stok = input.StokBaru;
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = FacilityId, ObatKlinikId = o.Id, Jenis = JenisMutasi.Koreksi, Jumlah = selisih, StokSesudah = o.Stok, NoBatch = batch,
            Keterangan = alasan.Length > 200 ? alasan[..200] : alasan, OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    private async Task<PengaturanApotek> PengaturanAsync()
    {
        var p = await db.PengaturanApotek.FirstOrDefaultAsync(x => x.FacilityId == FacilityId);
        if (p is null) { p = new PengaturanApotek { FacilityId = FacilityId }; db.PengaturanApotek.Add(p); await db.SaveChangesAsync(); }
        return p;
    }

    // GET /api/farmasi/pengaturan  ·  PUT (Admin cabang)  -> batas hari peringatan mendekati kedaluwarsa
    [HttpGet("pengaturan")]
    public async Task<PengaturanApotekDto> Pengaturan() { var p = await PengaturanAsync(); return new(p.PeringatanEdHari, p.TarifRacik, p.KodeTarifRacik); }

    [HttpPut("pengaturan")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<PengaturanApotekDto>> UbahPengaturan(UbahPengaturanApotek input)
    {
        var p = await PengaturanAsync();
        if (p.PeringatanEdHari != input.PeringatanEdHari)
            Audit.Catat(db, User, "Stok Farmasi", "Peringatan kedaluwarsa", "Batas hari", p.PeringatanEdHari.ToString(), input.PeringatanEdHari.ToString());
        p.PeringatanEdHari = input.PeringatanEdHari;
        await db.SaveChangesAsync();
        return new PengaturanApotekDto(p.PeringatanEdHari, p.TarifRacik, p.KodeTarifRacik);
    }

    private static int? SisaHari(string? ked, DateOnly hariIni)
    {
        if (string.IsNullOrWhiteSpace(ked)) return null;
        if (DateOnly.TryParseExact(ked, "yyyy-MM-dd", out var t)) return t.DayNumber - hariIni.DayNumber;
        if (DateOnly.TryParseExact(ked + "-01", "yyyy-MM-dd", out var b)) return b.AddMonths(1).AddDays(-1).DayNumber - hariIni.DayNumber;
        return null;
    }

    // GET /api/farmasi/batch?hanyaPeringatan=true  -> batch obat klinik dengan status Aman / Mendekati ED / Kedaluwarsa
    [HttpGet("batch")]
    public async Task<List<BatchApotekDto>> Batch([FromQuery] bool hanyaPeringatan = false)
    {
        var atur = await PengaturanAsync();
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        var nama = await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId).ToDictionaryAsync(o => o.Id, o => o.Nama);
        var daftar = await db.StokBatch.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.ObatKlinikId != null && b.Sisa > 0).ToListAsync();
        return daftar.Select(b =>
        {
            var hari = SisaHari(b.Kedaluwarsa, hariIni);
            var status = StokBatchService.SudahKedaluwarsa(b.Kedaluwarsa, hariIni) ? "Kedaluwarsa" : hari is not null && hari <= atur.PeringatanEdHari ? "Mendekati ED" : "Aman";
            return new BatchApotekDto(b.Id, b.ObatKlinikId!.Value, nama.GetValueOrDefault(b.ObatKlinikId!.Value, "-"), b.NoBatch, b.Kedaluwarsa, b.Sisa, b.Sumber, hari, status);
        }).Where(b => !hanyaPeringatan || b.Status != "Aman")
          .OrderBy(b => b.Status == "Kedaluwarsa" ? 0 : b.Status == "Mendekati ED" ? 1 : 2).ThenBy(b => b.Kedaluwarsa ?? "9999").ToList();
    }

    // POST /api/farmasi/retur-pusat  -> kembalikan batch tertentu ke Gudang Pusat (kedaluwarsa / rusak / salah kirim)
    [HttpPost("retur-pusat")]
    [Authorize(Roles = $"{Roles.Farmasi},{Roles.Admin}")]
    public async Task<ActionResult<ReturPusatDto>> ReturKePusat(ReturPusatRequest input)
    {
        if (input.Item.Count == 0) return BadRequest("Pilih minimal satu batch.");
        if (input.Item.Select(i => i.BatchId).Distinct().Count() != input.Item.Count) return BadRequest("Ada batch yang tercatat dua kali.");
        var ids = input.Item.Select(i => i.BatchId).ToList();
        var batch = await db.StokBatch.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.ObatKlinikId != null && ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id);
        if (batch.Count != ids.Count) return BadRequest("Ada batch yang tidak ditemukan.");
        var obatIds = batch.Values.Select(b => b.ObatKlinikId!.Value).Distinct().ToList();
        var obat = await db.ObatKlinik.Where(o => o.FacilityId == FacilityId && obatIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        if (obat.Values.Any(o => string.IsNullOrWhiteSpace(o.KodePusat))) return BadRequest("Obat tanpa kode master pusat tidak bisa diretur ke pusat.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var awalan = $"RTP-{DateTime.Now:yyMMdd}-";
        var urut = await db.ReturPusat.CountAsync(r => r.FacilityId == FacilityId && r.Nomor.StartsWith(awalan)) + 1;
        var retur = new ReturPusat { FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", Alasan = input.Alasan.Trim(), OlehUserId = User.GetUserId(), OlehNama = NamaSaya };
        foreach (var i in input.Item)
        {
            var b = batch[i.BatchId];
            var o = obat[b.ObatKlinikId!.Value];
            if (!await StokBatchService.KurangiBatchAsync(db, b.Id, FacilityId, i.Jumlah)) return Conflict($"Sisa batch {b.NoBatch} ({o.Nama}) tidak cukup.");
            var berubah = await db.ObatKlinik.Where(x => x.Id == o.Id && x.Stok >= i.Jumlah).ExecuteUpdateAsync(s => s.SetProperty(x => x.Stok, x => x.Stok - i.Jumlah));
            if (berubah == 0) return Conflict($"Stok {o.Nama} tidak cukup.");
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = FacilityId, ObatKlinikId = o.Id, Jenis = JenisMutasi.ReturPusat, Jumlah = -i.Jumlah, NoBatch = $"{b.NoBatch}×{i.Jumlah}",
                StokSesudah = await db.ObatKlinik.Where(x => x.Id == o.Id).Select(x => x.Stok).FirstAsync(),
                Keterangan = $"Retur ke pusat {retur.Nomor}: {retur.Alasan}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
            });
            retur.Item.Add(new ReturPusatItem { ObatId = o.Id, KodeObat = o.KodePusat!, NamaObat = o.Nama, NoBatch = b.NoBatch, Kedaluwarsa = b.Kedaluwarsa, Jumlah = i.Jumlah });
        }
        db.ReturPusat.Add(retur);
        Kiriman.CatatData(db, Kiriman.ReturKePusat, $"Retur {retur.Nomor} ({retur.Item.Count} batch)", new
        {
            returId = $"{OutletAktif.Opsi.Kode}-{retur.Nomor}", alasan = retur.Alasan, oleh = NamaSaya,
            items = retur.Item.Select(x => new { itemCode = x.KodeObat, itemName = x.NamaObat, batchNo = x.NoBatch, expiredDate = x.Kedaluwarsa, qty = x.Jumlah }),
        }, id: $"{OutletAktif.Opsi.Kode}-{retur.Nomor}");
        Audit.Catat(db, User, "Retur ke Pusat", $"Retur {retur.Nomor}", "Retur dibuat", null, string.Join(", ", retur.Item.Select(x => $"{x.NamaObat} {x.NoBatch}×{x.Jumlah}")), retur.Alasan);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new ReturPusatDto(retur.Id, retur.Nomor, retur.Waktu, retur.Alasan, retur.OlehNama,
            retur.Item.Select(x => new ReturPusatItemDto(x.NamaObat, x.NoBatch, x.Kedaluwarsa, x.Jumlah)).ToList());
    }

    // GET /api/farmasi/retur-pusat  -> riwayat retur ke pusat
    [HttpGet("retur-pusat")]
    public async Task<List<ReturPusatDto>> DaftarReturPusat() =>
        (await db.ReturPusat.AsNoTracking().Include(r => r.Item).Where(r => r.FacilityId == FacilityId).OrderByDescending(r => r.Id).Take(100).ToListAsync())
            .Select(r => new ReturPusatDto(r.Id, r.Nomor, r.Waktu, r.Alasan, r.OlehNama, r.Item.Select(i => new ReturPusatItemDto(i.NamaObat, i.NoBatch, i.Kedaluwarsa, i.Jumlah)).ToList())).ToList();
}
