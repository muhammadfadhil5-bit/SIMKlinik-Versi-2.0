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

public record TransferItemDto(int Id, string KodeObat, string NamaObat, string? Satuan, string NoBatch, string Kedaluwarsa, int JumlahKirim,
    int? JumlahDiterima, string? Catatan, bool AdaDiMaster);
public record TransferDto(int Id, string Nomor, string Status, string? DibuatPusatPada, string? DibuatOleh, string? CatatanPusat,
    DateTime DiterimaCabangPada, DateTime? DikonfirmasiPada, string? DikonfirmasiOleh, string? CatatanPenerimaan, List<TransferItemDto> Item);
public record KonfirmasiItem(int ItemId, [Range(0, 1_000_000)] int JumlahDiterima, [StringLength(200)] string? Catatan);
public record KonfirmasiTransferRequest([Required] List<KonfirmasiItem> Item, [StringLength(300)] string? Catatan);
public record BatchDto(long Id, string Obat, string NoBatch, string? Kedaluwarsa, int Sisa, string Sumber, DateTime DiterimaPada);
public record StokMinimumDto(int Id, string? KodePusat, string Nama, string Satuan, int Stok, int StokMinimum, bool Menipis, string? PermintaanAktif);
public record UbahMinimumRequest([Range(0, 1_000_000, ErrorMessage = "Stok minimum 0 sampai 1.000.000.")] int StokMinimum);
public record ItemMinta(int ObatId, [Range(1, 100_000, ErrorMessage = "Jumlah 1 sampai 100.000.")] int Jumlah);
public record MintaStokRequest([Required] List<ItemMinta> Item, [StringLength(300)] string? Catatan);
public record PermintaanDto(int Id, string Kode, string NamaObat, int Jumlah, string? Catatan, string Status, string? CatatanPusat, DateTime DibuatPada, DateTime? DiperbaruiPada, string? OlehNama);
public record KartuStokDto(long Id, string Obat, string Jenis, int Jumlah, int StokSesudah, string? NoBatch, string? Keterangan, DateTime Waktu, string? OlehNama);

/// <summary>
/// Transfer stok dari gudang pusat ke cabang ini. Dokumen ditarik otomatis dari pusat (notifikasi realtime / polling).
/// Petugas farmasi/apotek mengonfirmasi jumlah yang benar-benar diterima (boleh beda dengan yang dikirim + catatan);
/// setelah itu stok bertambah per batch, tercatat di kartu stok, dan status dikirim balik ke pusat lewat antrean kiriman
/// (tetap jalan saat offline, terkirim saat online). Satu dokumen hanya bisa dikonfirmasi sekali.
/// </summary>
[ApiController]
[Route("api/transfer-stok")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Farmasi},{Roles.Apotek},{Roles.KepalaKlinik}")]
public class TransferStokController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private async Task<Dictionary<string, (int? Klinik, int? Apotek)>> ObatMasterAsync(IEnumerable<string> kode)
    {
        var daftar = kode.Distinct().ToList();
        return OutletAktif.Apotek
            ? (await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.KodePusat != null && daftar.Contains(o.KodePusat))
                .Select(o => new { o.KodePusat, o.Id }).ToListAsync()).ToDictionary(o => o.KodePusat!, o => ((int?)null, (int?)o.Id))
            : (await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.KodePusat != null && daftar.Contains(o.KodePusat))
                .Select(o => new { o.KodePusat, o.Id }).ToListAsync()).ToDictionary(o => o.KodePusat!, o => ((int?)o.Id, (int?)null));
    }

    // GET /api/transfer-stok  -> dokumen transfer (menunggu konfirmasi di atas)
    [HttpGet]
    public async Task<List<TransferDto>> Daftar()
    {
        var daftar = await db.TransferMasuk.AsNoTracking().Include(t => t.Item).Where(t => t.FacilityId == FacilityId)
            .OrderByDescending(t => t.Status == StatusTransfer.Dikirim).ThenByDescending(t => t.Id).Take(100).ToListAsync();
        var master = await ObatMasterAsync(daftar.SelectMany(t => t.Item).Select(i => i.KodeObat));
        return daftar.Select(t => new TransferDto(t.Id, t.Nomor, t.Status, t.DibuatPusatPada, t.DibuatOleh, t.CatatanPusat, t.DiterimaCabangPada,
            t.DikonfirmasiPada, t.DikonfirmasiOleh, t.CatatanPenerimaan,
            t.Item.Select(i => new TransferItemDto(i.Id, i.KodeObat, i.NamaObat, i.Satuan, i.NoBatch, i.Kedaluwarsa, i.JumlahKirim, i.JumlahDiterima,
                i.Catatan, master.ContainsKey(i.KodeObat))).ToList())).ToList();
    }

    // GET /api/transfer-stok/jumlah-menunggu  -> untuk lencana notifikasi di menu
    [HttpGet("jumlah-menunggu")]
    public Task<int> JumlahMenunggu() => db.TransferMasuk.CountAsync(t => t.FacilityId == FacilityId && t.Status == StatusTransfer.Dikirim);

    // POST /api/transfer-stok/5/konfirmasi  -> konfirmasi penerimaan: stok bertambah per batch + kartu stok + kirim status ke pusat
    [HttpPost("{id:int}/konfirmasi")]
    public async Task<ActionResult<TransferDto>> Konfirmasi(int id, KonfirmasiTransferRequest input)
    {
        var t = await db.TransferMasuk.Include(x => x.Item).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (t is null) return NotFound("Dokumen transfer tidak ditemukan.");
        if (t.Status != StatusTransfer.Dikirim) return Conflict($"Transfer ini sudah {t.Status.ToLowerInvariant()}.");
        var isian = input.Item.ToDictionary(i => i.ItemId);
        if (t.Item.Any(i => !isian.ContainsKey(i.Id))) return BadRequest("Isi jumlah diterima untuk semua obat (isi 0 bila tidak datang).");
        if (t.Item.Any(i => isian[i.Id].JumlahDiterima > i.JumlahKirim)) return BadRequest("Jumlah diterima tidak boleh lebih dari jumlah yang dikirim.");
        var sebagian = t.Item.Any(i => isian[i.Id].JumlahDiterima != i.JumlahKirim);
        if (sebagian && string.IsNullOrWhiteSpace(input.Catatan) && t.Item.Where(i => isian[i.Id].JumlahDiterima != i.JumlahKirim).Any(i => string.IsNullOrWhiteSpace(isian[i.Id].Catatan)))
            return BadRequest("Jumlah diterima berbeda dengan yang dikirim: tulis catatan (mis. rusak, kurang, salah kirim).");
        var master = await ObatMasterAsync(t.Item.Select(i => i.KodeObat));
        var belumAda = t.Item.Where(i => isian[i.Id].JumlahDiterima > 0 && !master.ContainsKey(i.KodeObat)).Select(i => i.NamaObat).ToList();
        if (belumAda.Count > 0) return Conflict($"Obat belum ada di master cabang (tunggu sinkron master obat): {string.Join(", ", belumAda)}.");

        await using var tx = await db.Database.BeginTransactionAsync();
        // Tandai dulu secara atomik: dua petugas yang menekan bersamaan tidak bisa menambah stok dua kali.
        var ditandai = await db.TransferMasuk.Where(x => x.Id == id && x.Status == StatusTransfer.Dikirim)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, sebagian ? StatusTransfer.DiterimaSebagian : StatusTransfer.Diterima));
        if (ditandai == 0) return Conflict("Transfer ini baru saja dikonfirmasi petugas lain.");
        t.Status = sebagian ? StatusTransfer.DiterimaSebagian : StatusTransfer.Diterima;
        t.DikonfirmasiPada = DateTime.Now;
        t.DikonfirmasiOleh = NamaSaya;
        t.CatatanPenerimaan = string.IsNullOrWhiteSpace(input.Catatan) ? null : input.Catatan.Trim();

        foreach (var i in t.Item)
        {
            var k = isian[i.Id];
            i.JumlahDiterima = k.JumlahDiterima;
            i.Catatan = string.IsNullOrWhiteSpace(k.Catatan) ? null : k.Catatan.Trim();
            if (k.JumlahDiterima == 0) continue;
            var (klinikId, apotekId) = master[i.KodeObat];
            int sisa;
            if (apotekId is int a)
            {
                await db.ObatApotek.Where(o => o.Id == a).ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + k.JumlahDiterima));
                sisa = await db.ObatApotek.Where(o => o.Id == a).Select(o => o.Stok).FirstAsync();
                // Narkotika/psikotropika: penerimaan wajib tercatat juga di buku register.
                var obat = await db.ObatApotek.AsNoTracking().FirstAsync(o => o.Id == a);
                if (obat.Terkendali)
                    db.RegisterNarkotika.Add(new RegisterNarkotika
                    {
                        FacilityId = FacilityId, ObatApotekId = a, Jenis = JenisRegister.Masuk, Jumlah = k.JumlahDiterima, Saldo = sisa,
                        NoDokumen = t.Nomor, Keterangan = $"Transfer gudang pusat · batch {i.NoBatch}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
                    });
            }
            else
            {
                await db.ObatKlinik.Where(o => o.Id == klinikId).ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + k.JumlahDiterima));
                sisa = await db.ObatKlinik.Where(o => o.Id == klinikId).Select(o => o.Stok).FirstAsync();
            }
            await StokBatchService.TambahAsync(db, FacilityId, klinikId, apotekId, i.NoBatch, i.Kedaluwarsa, k.JumlahDiterima, "TRANSFER PUSAT");
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = FacilityId, ObatKlinikId = klinikId, ObatApotekId = apotekId, Jenis = JenisMutasi.TransferPusat, Jumlah = k.JumlahDiterima,
                StokSesudah = sisa, NoBatch = $"{i.NoBatch}×{k.JumlahDiterima}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
                Keterangan = $"Transfer pusat {t.Nomor}{(k.JumlahDiterima != i.JumlahKirim ? $" (dikirim {i.JumlahKirim})" : "")}",
            });
        }
        // Status dikirim balik ke pusat lewat antrean kiriman (id tetap = idempoten di pusat).
        Kiriman.CatatData(db, Kiriman.KonfirmasiTransfer, $"Konfirmasi {t.Nomor}: {t.Status}", new
        {
            transferId = t.KodePusat, receivedAt = t.DikonfirmasiPada.Value.ToString("yyyy-MM-dd HH:mm:ss"), receivedBy = NamaSaya, note = t.CatatanPenerimaan,
            items = t.Item.Select(i => new { itemCode = i.KodeObat, batchNo = i.NoBatch, qtyReceived = i.JumlahDiterima ?? 0, note = i.Catatan }),
        }, id: $"TRF-{t.KodePusat}".Length > 32 ? Guid.NewGuid().ToString("N") : $"TRF-{t.KodePusat}");
        Audit.Catat(db, User, "Transfer Stok", $"Transfer {t.Nomor}", "Konfirmasi", StatusTransfer.Dikirim, t.Status, t.CatatanPenerimaan);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (await Daftar()).First(x => x.Id == id);
    }

    // GET /api/transfer-stok/batch?obatId=3  -> sisa stok per batch (urut kedaluwarsa)
    [HttpGet("batch")]
    public async Task<List<BatchDto>> Batch([FromQuery] int? obatId)
    {
        var q = db.StokBatch.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.Sisa > 0);
        if (OutletAktif.Apotek) q = q.Where(b => b.ObatApotekId != null && (obatId == null || b.ObatApotekId == obatId));
        else q = q.Where(b => b.ObatKlinikId != null && (obatId == null || b.ObatKlinikId == obatId));
        var daftar = await q.OrderBy(b => b.Kedaluwarsa == null).ThenBy(b => b.Kedaluwarsa).Take(500).ToListAsync();
        var nama = OutletAktif.Apotek
            ? await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId).ToDictionaryAsync(o => o.Id, o => o.Nama)
            : await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId).ToDictionaryAsync(o => o.Id, o => o.Nama);
        return daftar.Select(b => new BatchDto(b.Id, nama.GetValueOrDefault((b.ObatApotekId ?? b.ObatKlinikId) ?? 0, "-"), b.NoBatch, b.Kedaluwarsa, b.Sisa, b.Sumber, b.DiterimaPada)).ToList();
    }

    // GET /api/transfer-stok/kartu-stok?obatId=3  -> kartu stok (klinik atau apotek sesuai jenis cabang)
    [HttpGet("kartu-stok")]
    public async Task<List<KartuStokDto>> KartuStok([FromQuery] int? obatId)
    {
        var q = db.MutasiStok.AsNoTracking().Where(m => m.FacilityId == FacilityId);
        q = OutletAktif.Apotek ? q.Where(m => m.ObatApotekId != null && (obatId == null || m.ObatApotekId == obatId))
            : q.Where(m => m.ObatKlinikId != null && (obatId == null || m.ObatKlinikId == obatId));
        return await q.OrderByDescending(m => m.Id).Take(300)
            .Select(m => new KartuStokDto(m.Id, m.ObatApotek != null ? m.ObatApotek.Nama : m.Obat != null ? m.Obat.Nama : "-", m.Jenis, m.Jumlah, m.StokSesudah,
                m.NoBatch, m.Keterangan, m.Waktu, m.OlehNama)).ToListAsync();
    }

    // ================= Stok minimum & permintaan stok ke Gudang Pusat =================
    // Status akhir (tidak lagi dianggap "sedang diminta").
    private static readonly string[] StatusSelesai = ["Ditolak", "Diterima Cabang", "Diterima Sebagian"];

    // GET /api/transfer-stok/stok-minimum  -> obat aktif cabang + batas minimum + tanda menipis (yang menipis di atas)
    [HttpGet("stok-minimum")]
    public async Task<List<StokMinimumDto>> StokMinimum()
    {
        var aktif = await db.PermintaanStok.AsNoTracking().Where(p => p.FacilityId == FacilityId && !StatusSelesai.Contains(p.Status))
            .Select(p => new { p.ObatKlinikId, p.ObatApotekId, p.Status }).ToListAsync();
        var obat = OutletAktif.Apotek
            ? (await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif).ToListAsync())
                .Select(o => new StokMinimumDto(o.Id, o.KodePusat, o.Nama, o.Satuan, o.Stok, o.StokMinimum, o.StokMinimum > 0 && o.Stok < o.StokMinimum,
                    aktif.FirstOrDefault(a => a.ObatApotekId == o.Id)?.Status))
            : (await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif).ToListAsync())
                .Select(o => new StokMinimumDto(o.Id, o.KodePusat, o.Nama, o.Satuan, o.Stok, o.StokMinimum, o.StokMinimum > 0 && o.Stok < o.StokMinimum,
                    aktif.FirstOrDefault(a => a.ObatKlinikId == o.Id)?.Status));
        return obat.OrderByDescending(o => o.Menipis).ThenBy(o => o.Nama).ToList();
    }

    // PUT /api/transfer-stok/stok-minimum/5  -> atur batas minimum satu obat (Farmasi/Apoteker/Admin cabang)
    [HttpPut("stok-minimum/{obatId:int}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Farmasi},{Roles.Apotek}")]
    public async Task<IActionResult> UbahMinimum(int obatId, UbahMinimumRequest input)
    {
        int lama;
        if (OutletAktif.Apotek)
        {
            var o = await db.ObatApotek.FirstOrDefaultAsync(x => x.Id == obatId && x.FacilityId == FacilityId);
            if (o is null) return NotFound("Obat tidak ditemukan.");
            lama = o.StokMinimum; o.StokMinimum = input.StokMinimum;
            if (lama != input.StokMinimum) Audit.Catat(db, User, "Stok Minimum", $"Obat {o.Nama}", "Stok minimum", lama.ToString(), input.StokMinimum.ToString());
        }
        else
        {
            var o = await db.ObatKlinik.FirstOrDefaultAsync(x => x.Id == obatId && x.FacilityId == FacilityId);
            if (o is null) return NotFound("Obat tidak ditemukan.");
            lama = o.StokMinimum; o.StokMinimum = input.StokMinimum;
            if (lama != input.StokMinimum) Audit.Catat(db, User, "Stok Minimum", $"Obat {o.Nama}", "Stok minimum", lama.ToString(), input.StokMinimum.ToString());
        }
        await db.SaveChangesAsync();
        return NoContent();
    }

    // GET /api/transfer-stok/permintaan  -> riwayat permintaan stok cabang ini
    [HttpGet("permintaan")]
    public async Task<List<PermintaanDto>> Permintaan() =>
        await db.PermintaanStok.AsNoTracking().Where(p => p.FacilityId == FacilityId).OrderByDescending(p => p.Id).Take(200)
            .Select(p => new PermintaanDto(p.Id, p.Kode, p.NamaObat, p.Jumlah, p.Catatan, p.Status, p.CatatanPusat, p.DibuatPada, p.DiperbaruiPada, p.OlehNama)).ToListAsync();

    // POST /api/transfer-stok/permintaan  -> minta stok ke Gudang Pusat (Farmasi/Apoteker). Dikirim lewat antrean sinkron:
    // tetap tersimpan saat offline, terkirim otomatis dengan token cabang saat online.
    [HttpPost("permintaan")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Farmasi},{Roles.Apotek}")]
    public async Task<ActionResult<List<PermintaanDto>>> Minta(MintaStokRequest input)
    {
        var item = input.Item ?? [];
        if (item.Count == 0) return BadRequest("Pilih minimal satu obat.");
        if (item.Select(i => i.ObatId).Distinct().Count() != item.Count) return BadRequest("Ada obat yang tercatat dua kali.");
        var ids = item.Select(i => i.ObatId).ToList();
        var obat = OutletAktif.Apotek
            ? await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif && ids.Contains(o.Id))
                .Select(o => new { o.Id, o.KodePusat, o.Nama, Apotek = true }).ToListAsync()
            : await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif && ids.Contains(o.Id))
                .Select(o => new { o.Id, o.KodePusat, o.Nama, Apotek = false }).ToListAsync();
        if (obat.Count != item.Count) return BadRequest("Ada obat yang tidak aktif di cabang ini.");
        var tanpaKode = obat.Where(o => string.IsNullOrWhiteSpace(o.KodePusat)).Select(o => o.Nama).ToList();
        if (tanpaKode.Count > 0) return BadRequest($"Obat tidak ada di master pusat, jadi tidak bisa diminta: {string.Join(", ", tanpaKode)}.");

        var kodeCabang = (OutletAktif.Opsi.Kode ?? "CBG")[..Math.Min(8, (OutletAktif.Opsi.Kode ?? "CBG").Length)];
        var cap = DateTime.Now.ToString("yyMMddHHmmss");
        var urut = 0;
        foreach (var i in item)
        {
            var o = obat.First(x => x.Id == i.ObatId);
            var p = new PermintaanStok
            {
                FacilityId = FacilityId, Kode = $"RQ-{kodeCabang}-{cap}-{++urut}", ObatKlinikId = o.Apotek ? null : o.Id, ObatApotekId = o.Apotek ? o.Id : null,
                KodeObat = o.KodePusat!, NamaObat = o.Nama, Jumlah = i.Jumlah, Catatan = string.IsNullOrWhiteSpace(input.Catatan) ? null : input.Catatan.Trim(),
                OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
            };
            db.PermintaanStok.Add(p);
            Kiriman.CatatData(db, Kiriman.PermintaanStok, $"Minta {p.NamaObat} {p.Jumlah}", new
            {
                reqId = p.Kode, itemCode = p.KodeObat, qty = p.Jumlah, note = p.Catatan, requestedBy = NamaSaya,
            }, id: p.Kode);
            Audit.Catat(db, User, "Permintaan Stok", $"Obat {p.NamaObat}", "Minta ke pusat", null, $"{p.Jumlah} ({p.Kode})", p.Catatan);
        }
        await db.SaveChangesAsync();
        return (await Permintaan()).Take(item.Count).ToList();
    }
}
