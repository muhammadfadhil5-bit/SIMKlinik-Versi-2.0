using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

// Logika detail pelayanan, pembayaran kasir, dan penyerahan obat farmasi.
// Harga SELALU dihitung di server dari tarif poli dan master obat/lab, bukan dari angka yang dikirim browser.
public class PelayananService(AppDbContext db, KunjunganService kunjungan)
{
    public const string PenjaminBpjs = "BPJS Kesehatan";
    public const int BatasUkuranDetail = 64 * 1024;

    /// <summary>Kunci yang hanya boleh diisi server (lewat pembayaran dan penyerahan obat).</summary>
    public static readonly string[] KunciServer = ["dibayar", "metode", "total", "obatDiserahkan"];

    public async Task<JsonObject> BacaDetailAsync(int kunjunganId)
    {
        var data = await db.KunjunganDetail.AsNoTracking().Where(d => d.KunjunganId == kunjunganId).Select(d => d.Data).FirstOrDefaultAsync();
        return data is null ? new JsonObject() : JsonNode.Parse(data)?.AsObject() ?? new JsonObject();
    }

    /// <summary>Gabungkan perubahan ke detail tersimpan (per kunci paling atas).</summary>
    public async Task SimpanDetailAsync(int kunjunganId, JsonObject perubahan, string userId, bool dariServer = false)
    {
        var detail = await BacaDetailAsync(kunjunganId);
        foreach (var (kunci, nilai) in perubahan)
        {
            if (!dariServer && KunciServer.Contains(kunci)) continue;
            detail[kunci] = nilai?.DeepClone();
        }
        var json = detail.ToJsonString();
        if (json.Length > BatasUkuranDetail) throw new AturanException(400, "Detail pelayanan terlalu besar.");

        var baris = await db.KunjunganDetail.FirstOrDefaultAsync(d => d.KunjunganId == kunjunganId);
        if (baris is null) db.KunjunganDetail.Add(new KunjunganDetail { KunjunganId = kunjunganId, Data = json, OlehUserId = userId });
        else { baris.Data = json; baris.DiubahPada = DateTime.Now; baris.OlehUserId = userId; }
        await db.SaveChangesAsync();
    }

    /// <summary>Baca resep (obatId, jumlah) dan order lab (id) dari detail.</summary>
    private static (List<(int ObatId, int Jumlah)> Resep, List<int> Lab) BacaPesanan(JsonObject detail)
    {
        var resep = (detail["resep"] as JsonArray ?? [])
            .Select(r => (ObatId: r?["obatId"]?.GetValue<int>() ?? 0, Jumlah: r?["jumlah"]?.GetValue<int>() ?? 0))
            .Where(r => r.ObatId > 0 && r.Jumlah > 0).ToList();
        var lab = (detail["labOrders"] as JsonArray ?? [])
            .Select(l => l?["id"]?.GetValue<int>() ?? 0).Where(id => id > 0).ToList();
        return (resep, lab);
    }

    /// <summary>Catat pembayaran di kasir. Bila tidak ada resep, kunjungan langsung selesai.</summary>
    public async Task<Pembayaran> BayarAsync(int facilityId, int kunjunganId, string? metode, string userId, IEnumerable<string> roles)
    {
        var k = await db.Kunjungan.Include(x => x.Poli).AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing) throw new AturanException(409, "Kunjungan ini belum atau sudah tidak di kasir.");
        if (await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId)) throw new AturanException(409, "Kunjungan ini sudah dibayar.");

        var detail = await BacaDetailAsync(kunjunganId);
        var (resep, lab) = BacaPesanan(detail);
        var bpjs = k.Penjamin == PenjaminBpjs;
        var metodeBayar = bpjs ? PenjaminBpjs : (metode?.Trim() is { Length: > 0 and <= 50 } m ? m : throw new AturanException(400, "Pilih metode pembayaran."));

        var obat = await db.ObatKlinik.Where(o => o.FacilityId == facilityId && resep.Select(r => r.ObatId).Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var labMaster = await db.PemeriksaanLab.Where(l => l.FacilityId == facilityId && lab.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
        if (resep.Any(r => !obat.ContainsKey(r.ObatId))) throw new AturanException(400, "Ada obat di resep yang tidak terdaftar di farmasi klinik ini.");
        if (lab.Any(id => !labMaster.ContainsKey(id))) throw new AturanException(400, "Ada pemeriksaan lab yang tidak terdaftar di klinik ini.");

        var item = new List<PembayaranItem> { new() { Jenis = JenisTagihan.Konsultasi, Nama = $"Konsultasi {k.Poli!.Nama}", Harga = k.Poli.Tarif, Jumlah = 1 } };
        item.AddRange(lab.Select(id => new PembayaranItem { Jenis = JenisTagihan.Lab, Nama = labMaster[id].Nama, Harga = labMaster[id].Harga, Jumlah = 1 }));
        item.AddRange(resep.Select(r => new PembayaranItem { Jenis = JenisTagihan.Obat, Nama = obat[r.ObatId].Nama, Harga = obat[r.ObatId].Harga, Jumlah = r.Jumlah }));
        decimal Jumlah(string jenis) => item.Where(i => i.Jenis == jenis).Sum(i => i.Harga * i.Jumlah);

        var bayar = new Pembayaran
        {
            KunjunganId = kunjunganId, FacilityId = facilityId, Tanggal = k.Tanggal, Penjamin = k.Penjamin, MetodeBayar = metodeBayar,
            Konsultasi = Jumlah(JenisTagihan.Konsultasi), Lab = Jumlah(JenisTagihan.Lab), Obat = Jumlah(JenisTagihan.Obat), Item = item, OlehUserId = userId,
        };
        bayar.TotalLayanan = bayar.Konsultasi + bayar.Lab + bayar.Obat;
        bayar.DibayarPasien = bpjs ? 0 : bayar.TotalLayanan;

        await using var tx = await db.Database.BeginTransactionAsync();
        db.Pembayaran.Add(bayar);
        await db.SaveChangesAsync();
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["dibayar"] = true, ["metode"] = metodeBayar, ["total"] = bayar.DibayarPasien }, userId, true);
        if (resep.Count == 0) await kunjungan.PindahStatusAsync(facilityId, kunjunganId, StatusKunjungan.Completed, roles, userId);
        await tx.CommitAsync();
        return bayar;
    }

    /// <summary>Farmasi menyerahkan obat: stok dikurangi di server, lalu kunjungan selesai.</summary>
    public async Task SerahkanObatAsync(int facilityId, int kunjunganId, string userId, IEnumerable<string> roles)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing) throw new AturanException(409, "Kunjungan ini tidak sedang menunggu obat.");
        if (!await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId)) throw new AturanException(409, "Tagihan belum dibayar di kasir.");
        var detail = await BacaDetailAsync(kunjunganId);
        if (detail["obatDiserahkan"]?.GetValue<bool>() == true) throw new AturanException(409, "Obat sudah diserahkan.");
        var (resep, _) = BacaPesanan(detail);

        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var (obatId, jumlah) in resep)
        {
            // Syarat stok cukup dicek di database dalam satu perintah, aman walau dua petugas menekan bersamaan.
            var berubah = await db.ObatKlinik.Where(o => o.Id == obatId && o.FacilityId == facilityId && o.Stok >= jumlah)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok - jumlah));
            if (berubah == 0)
            {
                var nama = await db.ObatKlinik.Where(o => o.Id == obatId).Select(o => o.Nama).FirstOrDefaultAsync() ?? "obat";
                throw new AturanException(409, $"Stok {nama} tidak cukup.");
            }
        }
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["obatDiserahkan"] = true }, userId, true);
        await kunjungan.PindahStatusAsync(facilityId, kunjunganId, StatusKunjungan.Completed, roles, userId);
        await tx.CommitAsync();
    }
}
