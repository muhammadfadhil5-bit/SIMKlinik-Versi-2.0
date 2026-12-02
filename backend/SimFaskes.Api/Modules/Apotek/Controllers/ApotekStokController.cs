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

public record StokApotekDto(int Id, string? KodePusat, string Nama, string Kategori, string Satuan, int Stok, int BolehDijual, int Kedaluwarsa,
    string? EdTerdekat, bool MendekatiEd, bool Aktif);
public record BatchApotekDto(long Id, int ObatId, string Obat, string NoBatch, string? Kedaluwarsa, int Sisa, string Sumber, int? SisaHari, string Status);
public record PenyesuaianRequest(int ObatId, [Range(0, 1_000_000)] int StokBaru,
    [Required(ErrorMessage = "Alasan penyesuaian wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record OpnameApotekItem(int ObatId, [Range(0, 1_000_000)] int StokFisik);
public record OpnameApotekRequest([Required] List<OpnameApotekItem> Item, [StringLength(300)] string? Catatan);
public record HasilOpnameApotek(int Disesuaikan, int Sama, List<string> Selisih);
public record PengaturanApotekDto(int PeringatanEdHari, decimal TarifRacik, string? KodeTarifRacik);
public record UbahPengaturanApotek([Range(7, 730, ErrorMessage = "Batas peringatan 7 sampai 730 hari.")] int PeringatanEdHari);
public record ReturPusatItemRequest(long BatchId, [Range(1, 1_000_000)] int Jumlah);
public record ReturPusatRequest([Required] List<ReturPusatItemRequest> Item,
    [Required(ErrorMessage = "Alasan retur wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record ReturPusatDto(int Id, string Nomor, DateTime Waktu, string Alasan, string OlehNama, List<ReturPusatItemDto> Item);
public record ReturPusatItemDto(string NamaObat, string NoBatch, string? Kedaluwarsa, int Jumlah);
public record KartuStokApotekDto(long Id, DateTime Waktu, string Obat, string Jenis, int Masuk, int Keluar, int Saldo, string? NoBatch, string? Referensi, string? Oleh);

/// <summary>
/// Stok apotek: setiap perubahan stok tercatat di kartu stok (mutasi_stok) dengan jenis, jumlah, saldo akhir, user, dan referensi.
/// Stok tidak bisa diubah langsung tanpa jejak: lewat "penyesuaian" (alasan wajib) atau "opname" (stok fisik vs sistem).
/// Batch kedaluwarsa tidak bisa dijual; diretur ke Gudang Pusat. Narkotika/psikotropika juga tercatat di buku register.
/// </summary>
[ApiController]
[Route("api/apotek/stok")]
[Authorize(Roles = $"{Roles.Apotek},{Roles.Admin}")]
public class ApotekStokController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private async Task<PengaturanApotek> PengaturanAsync()
    {
        var p = await db.PengaturanApotek.FirstOrDefaultAsync(x => x.FacilityId == FacilityId);
        if (p is null) { p = new PengaturanApotek { FacilityId = FacilityId }; db.PengaturanApotek.Add(p); await db.SaveChangesAsync(); }
        return p;
    }

    private static int? SisaHari(string? ked, DateOnly hariIni)
    {
        if (string.IsNullOrWhiteSpace(ked)) return null;
        if (DateOnly.TryParseExact(ked, "yyyy-MM-dd", out var t)) return t.DayNumber - hariIni.DayNumber;
        if (DateOnly.TryParseExact(ked + "-01", "yyyy-MM-dd", out var b)) return b.AddMonths(1).AddDays(-1).DayNumber - hariIni.DayNumber;
        return null;
    }

    // GET /api/apotek/stok  -> stok per obat: total, yang boleh dijual, jumlah kedaluwarsa, ED terdekat
    [HttpGet]
    public async Task<List<StokApotekDto>> Daftar()
    {
        var atur = await PengaturanAsync();
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        var obat = await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId).OrderBy(o => o.Nama).ToListAsync();
        var batch = await db.StokBatch.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.ObatApotekId != null && b.Sisa > 0).ToListAsync();
        return obat.Select(o =>
        {
            var milik = batch.Where(b => b.ObatApotekId == o.Id).ToList();
            var kedaluwarsa = milik.Where(b => StokBatchService.SudahKedaluwarsa(b.Kedaluwarsa, hariIni)).Sum(b => b.Sisa);
            var terdekat = milik.Where(b => !StokBatchService.SudahKedaluwarsa(b.Kedaluwarsa, hariIni) && !string.IsNullOrWhiteSpace(b.Kedaluwarsa))
                .OrderBy(b => b.Kedaluwarsa).FirstOrDefault()?.Kedaluwarsa;
            var hari = SisaHari(terdekat, hariIni);
            return new StokApotekDto(o.Id, o.KodePusat, o.Nama, o.Kategori, o.Satuan, o.Stok, Math.Max(0, o.Stok - kedaluwarsa), kedaluwarsa,
                terdekat, hari is not null && hari <= atur.PeringatanEdHari, o.Aktif);
        }).ToList();
    }

    // GET /api/apotek/stok/batch?obatId=3&hanyaPeringatan=true  -> batch dengan status Aman / Mendekati ED / Kedaluwarsa
    [HttpGet("batch")]
    public async Task<List<BatchApotekDto>> Batch([FromQuery] int? obatId, [FromQuery] bool hanyaPeringatan = false)
    {
        var atur = await PengaturanAsync();
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        var nama = await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId).ToDictionaryAsync(o => o.Id, o => o.Nama);
        var daftar = await db.StokBatch.AsNoTracking()
            .Where(b => b.FacilityId == FacilityId && b.ObatApotekId != null && b.Sisa > 0 && (obatId == null || b.ObatApotekId == obatId)).ToListAsync();
        return daftar.Select(b =>
        {
            var hari = SisaHari(b.Kedaluwarsa, hariIni);
            var status = StokBatchService.SudahKedaluwarsa(b.Kedaluwarsa, hariIni) ? "Kedaluwarsa" : hari is not null && hari <= atur.PeringatanEdHari ? "Mendekati ED" : "Aman";
            return new BatchApotekDto(b.Id, b.ObatApotekId!.Value, nama.GetValueOrDefault(b.ObatApotekId!.Value, "-"), b.NoBatch, b.Kedaluwarsa, b.Sisa, b.Sumber, hari, status);
        }).Where(b => !hanyaPeringatan || b.Status != "Aman")
          .OrderBy(b => b.Status == "Kedaluwarsa" ? 0 : b.Status == "Mendekati ED" ? 1 : 2).ThenBy(b => b.Kedaluwarsa ?? "9999").ToList();
    }

    // GET / PUT /api/apotek/stok/pengaturan  -> batas hari peringatan ED (Admin cabang) + tarif racik dari pusat (hanya lihat)
    [HttpGet("pengaturan")]
    public async Task<PengaturanApotekDto> Pengaturan()
    {
        var p = await PengaturanAsync();
        return new PengaturanApotekDto(p.PeringatanEdHari, p.TarifRacik, p.KodeTarifRacik);
    }

    [HttpPut("pengaturan")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<PengaturanApotekDto>> UbahPengaturan(UbahPengaturanApotek input)
    {
        var p = await PengaturanAsync();
        if (p.PeringatanEdHari != input.PeringatanEdHari)
            Audit.Catat(db, User, "Pengaturan Apotek", "Peringatan kedaluwarsa", "Batas hari", p.PeringatanEdHari.ToString(), input.PeringatanEdHari.ToString());
        p.PeringatanEdHari = input.PeringatanEdHari;
        await db.SaveChangesAsync();
        return new PengaturanApotekDto(p.PeringatanEdHari, p.TarifRacik, p.KodeTarifRacik);
    }

    /// <summary>Terapkan perubahan stok satu obat ke stok total, batch, kartu stok, register narkotika, dan audit.</summary>
    internal static async Task<string?> UbahStokAsync(AppDbContext db, ClaimsPrincipal user, ObatApotek o, int stokBaru, string jenis, string keterangan)
    {
        var selisih = stokBaru - o.Stok;
        if (selisih == 0) return null;
        var fasilitas = user.GetFacilityId();
        var nama = user.FindFirstValue(AppClaims.Name) ?? "";
        var batch = await StokBatchService.SesuaikanAsync(db, fasilitas, null, o.Id, selisih);
        var lama = o.Stok;
        o.Stok = stokBaru;
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = fasilitas, ObatApotekId = o.Id, Jenis = jenis, Jumlah = selisih, StokSesudah = stokBaru, NoBatch = batch,
            Keterangan = keterangan.Length > 200 ? keterangan[..200] : keterangan, OlehUserId = user.GetUserId(), OlehNama = nama,
        });
        if (o.Terkendali)
            db.RegisterNarkotika.Add(new RegisterNarkotika
            {
                FacilityId = fasilitas, ObatApotekId = o.Id, Jenis = JenisRegister.Penyesuaian, Jumlah = selisih, Saldo = stokBaru,
                Keterangan = keterangan.Length > 200 ? keterangan[..200] : keterangan, OlehUserId = user.GetUserId(), OlehNama = nama,
            });
        Audit.Catat(db, user, "Stok Apotek", $"Obat {o.Nama}", jenis == JenisMutasi.Opname ? "Opname" : "Penyesuaian stok", lama.ToString(), stokBaru.ToString(), keterangan);
        return batch;
    }

    // POST /api/apotek/stok/penyesuaian  -> koreksi stok satu obat dengan ALASAN wajib (masuk kartu stok + audit log)
    [HttpPost("penyesuaian")]
    public async Task<IActionResult> Penyesuaian(PenyesuaianRequest input)
    {
        var o = await db.ObatApotek.FirstOrDefaultAsync(x => x.Id == input.ObatId && x.FacilityId == FacilityId);
        if (o is null) return NotFound("Obat tidak ditemukan.");
        if (o.Stok == input.StokBaru) return BadRequest("Stok baru sama dengan stok sistem.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await UbahStokAsync(db, User, o, input.StokBaru, JenisMutasi.Koreksi, $"Penyesuaian: {input.Alasan.Trim()}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // POST /api/apotek/stok/opname  -> stok fisik vs sistem; selisih disimpan sebagai penyesuaian OPNAME
    [HttpPost("opname")]
    public async Task<ActionResult<HasilOpnameApotek>> Opname(OpnameApotekRequest input)
    {
        if (input.Item.Count == 0) return BadRequest("Isi minimal satu hasil hitung fisik.");
        var ids = input.Item.Select(i => i.ObatId).Distinct().ToList();
        var obat = await db.ObatApotek.Where(o => o.FacilityId == FacilityId && ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        if (obat.Count != ids.Count) return BadRequest("Ada obat yang tidak terdaftar di apotek ini.");
        var catatan = string.IsNullOrWhiteSpace(input.Catatan) ? "Stok opname" : $"Stok opname · {input.Catatan.Trim()}";
        int disesuaikan = 0, sama = 0;
        var selisih = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var item in input.Item.GroupBy(i => i.ObatId).Select(g => g.Last()))
        {
            var o = obat[item.ObatId];
            if (item.StokFisik == o.Stok) { sama++; continue; }
            selisih.Add($"{o.Nama}: sistem {o.Stok} → fisik {item.StokFisik} ({(item.StokFisik - o.Stok > 0 ? "+" : "")}{item.StokFisik - o.Stok})");
            await UbahStokAsync(db, User, o, item.StokFisik, JenisMutasi.Opname, catatan);
            disesuaikan++;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new HasilOpnameApotek(disesuaikan, sama, selisih);
    }

    // GET /api/apotek/stok/kartu?obatId=3&dari=2026-11-01&sampai=2026-11-30  -> kartu stok (masuk/keluar/saldo, user, referensi)
    [HttpGet("kartu")]
    public async Task<List<KartuStokApotekDto>> Kartu([FromQuery] int? obatId, [FromQuery] DateOnly? dari, [FromQuery] DateOnly? sampai)
    {
        var q = db.MutasiStok.AsNoTracking().Where(m => m.FacilityId == FacilityId && m.ObatApotekId != null && (obatId == null || m.ObatApotekId == obatId));
        if (dari is DateOnly d) q = q.Where(m => m.Waktu >= d.ToDateTime(TimeOnly.MinValue));
        if (sampai is DateOnly s) q = q.Where(m => m.Waktu < s.AddDays(1).ToDateTime(TimeOnly.MinValue));
        return await q.OrderByDescending(m => m.Id).Take(1000)
            .Select(m => new KartuStokApotekDto(m.Id, m.Waktu, m.ObatApotek!.Nama, m.Jenis, m.Jumlah > 0 ? m.Jumlah : 0, m.Jumlah < 0 ? -m.Jumlah : 0,
                m.StokSesudah, m.NoBatch, m.Keterangan, m.OlehNama)).ToListAsync();
    }

    // ================= Retur ke Gudang Pusat =================

    // POST /api/apotek/stok/retur-pusat  -> kembalikan batch tertentu ke Gudang Pusat (rusak / mendekati ED / kedaluwarsa / salah kirim)
    [HttpPost("retur-pusat")]
    [Authorize(Roles = Roles.Apotek)]
    public async Task<ActionResult<ReturPusatDto>> ReturKePusat(ReturPusatRequest input)
    {
        if (input.Item.Count == 0) return BadRequest("Pilih minimal satu batch.");
        if (input.Item.Select(i => i.BatchId).Distinct().Count() != input.Item.Count) return BadRequest("Ada batch yang tercatat dua kali.");
        var ids = input.Item.Select(i => i.BatchId).ToList();
        var batch = await db.StokBatch.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.ObatApotekId != null && ids.Contains(b.Id)).ToDictionaryAsync(b => b.Id);
        if (batch.Count != ids.Count) return BadRequest("Ada batch yang tidak ditemukan.");
        var obatIds = batch.Values.Select(b => b.ObatApotekId!.Value).Distinct().ToList();
        var obat = await db.ObatApotek.Where(o => o.FacilityId == FacilityId && obatIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        if (obat.Values.Any(o => string.IsNullOrWhiteSpace(o.KodePusat))) return BadRequest("Obat tanpa kode master pusat tidak bisa diretur ke pusat.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var awalan = $"RTP-{DateTime.Now:yyMMdd}-";
        var urut = await db.ReturPusat.CountAsync(r => r.FacilityId == FacilityId && r.Nomor.StartsWith(awalan)) + 1;
        var retur = new ReturPusat { FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", Alasan = input.Alasan.Trim(), OlehUserId = User.GetUserId(), OlehNama = NamaSaya };
        foreach (var i in input.Item)
        {
            var b = batch[i.BatchId];
            var o = obat[b.ObatApotekId!.Value];
            if (!await StokBatchService.KurangiBatchAsync(db, b.Id, FacilityId, i.Jumlah)) return Conflict($"Sisa batch {b.NoBatch} ({o.Nama}) tidak cukup.");
            var berubah = await db.ObatApotek.Where(x => x.Id == o.Id && x.Stok >= i.Jumlah).ExecuteUpdateAsync(s => s.SetProperty(x => x.Stok, x => x.Stok - i.Jumlah));
            if (berubah == 0) return Conflict($"Stok {o.Nama} tidak cukup.");
            var saldo = await db.ObatApotek.Where(x => x.Id == o.Id).Select(x => x.Stok).FirstAsync();
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = JenisMutasi.ReturPusat, Jumlah = -i.Jumlah, StokSesudah = saldo, NoBatch = $"{b.NoBatch}×{i.Jumlah}",
                Keterangan = $"Retur ke pusat {retur.Nomor}: {retur.Alasan}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
            });
            if (o.Terkendali)
                db.RegisterNarkotika.Add(new RegisterNarkotika
                {
                    FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = JenisRegister.Keluar, Jumlah = -i.Jumlah, Saldo = saldo, NoDokumen = retur.Nomor,
                    Keterangan = $"Retur ke Gudang Pusat (batch {b.NoBatch}): {retur.Alasan}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
                });
            retur.Item.Add(new ReturPusatItem { ObatId = o.Id, KodeObat = o.KodePusat!, NamaObat = o.Nama, NoBatch = b.NoBatch, Kedaluwarsa = b.Kedaluwarsa, Jumlah = i.Jumlah });
        }
        db.ReturPusat.Add(retur);
        // Dikirim ke pusat lewat antrean sinkron (id = nomor retur + cabang → idempoten di pusat).
        Kiriman.CatatData(db, Kiriman.ReturKePusat, $"Retur {retur.Nomor} ({retur.Item.Count} batch)", new
        {
            returId = $"{OutletAktif.Opsi.Kode}-{retur.Nomor}", alasan = retur.Alasan, oleh = NamaSaya,
            items = retur.Item.Select(x => new { itemCode = x.KodeObat, itemName = x.NamaObat, batchNo = x.NoBatch, expiredDate = x.Kedaluwarsa, qty = x.Jumlah }),
        }, id: $"{OutletAktif.Opsi.Kode}-{retur.Nomor}");
        Audit.Catat(db, User, "Retur ke Pusat", $"Retur {retur.Nomor}", "Retur dibuat", null, string.Join(", ", retur.Item.Select(x => $"{x.NamaObat} {x.NoBatch}×{x.Jumlah}")), retur.Alasan);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return KeDto(retur);
    }

    // GET /api/apotek/stok/retur-pusat  -> riwayat retur ke pusat
    [HttpGet("retur-pusat")]
    public async Task<List<ReturPusatDto>> DaftarReturPusat() =>
        (await db.ReturPusat.AsNoTracking().Include(r => r.Item).Where(r => r.FacilityId == FacilityId).OrderByDescending(r => r.Id).Take(100).ToListAsync())
            .Select(KeDto).ToList();

    private static ReturPusatDto KeDto(ReturPusat r) => new(r.Id, r.Nomor, r.Waktu, r.Alasan, r.OlehNama,
        r.Item.Select(i => new ReturPusatItemDto(i.NamaObat, i.NoBatch, i.Kedaluwarsa, i.Jumlah)).ToList());
}
