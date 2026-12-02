using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Satu baris rincian tagihan IGD / rawat inap.</summary>
public record BarisTagihan(string Jenis, string Nama, string? Keterangan, decimal Jumlah, decimal Harga, decimal Subtotal, DateTime? Waktu = null, bool Menunggu = false,
    string Kunci = "", string Penjamin = "", string Kategori = "", bool Pribadi = false);

/// <summary>Jumlah tagihan satu penjamin dalam satu episode. Ditanggung = ditagihkan ke BPJS/asuransi; selain itu dibayar pasien.</summary>
public record KelompokPenjamin(string Penjamin, string Kategori, decimal Total, bool Ditanggung);

/// <summary>Rincian tagihan berjalan (bisa dilihat kapan saja sebelum pulang/bayar). Baris "Menunggu" belum dihitung ke total.</summary>
public record RincianTagihan(List<BarisTagihan> Baris, decimal Kamar, decimal Visite, decimal JasaIgd, decimal Obat, decimal Bhp, decimal Tindakan,
    decimal Lab, decimal Total, int HariRawat, bool AdaObatMenunggu, List<KelompokPenjamin>? Kelompok = null, decimal TotalPasien = 0, decimal TotalPenjamin = 0);

/// <summary>Satu porsi jasa medis untuk satu petugas.</summary>
public record PorsiFee(string UserId, string Nama, string? Email, string Peran, decimal Fee);

public static class JenisBaris
{
    public const string Kamar = "KAMAR";
    public const string Visite = "VISITE";
    public const string JasaIgd = "JASA_IGD";
    public const string Obat = "OBAT";
    public const string Bhp = "BHP";
    public const string Tindakan = "TINDAKAN";
    public const string Lab = "LAB";
    /// <summary>Item non-medis dari kasir (selalu dibayar pasien).</summary>
    public const string Admin = "ADMIN";
}

/// <summary>
/// Perhitungan tagihan IGD & rawat inap dan jasa medis tindakan. Semua angka dihitung di server dari data snapshot
/// (tarif disalin saat transaksi), sehingga perubahan Master Tarif pusat tidak mengubah tagihan lama.
/// </summary>
public static class TagihanLayanan
{
    /// <summary>Tarif aktif dari Master Tarif pusat untuk kategori tunggal (IGD, Visite). Null = belum ditetapkan pusat.</summary>
    public static Task<TarifPusat?> TarifAsync(AppDbContext db, int facilityId, string kategori) =>
        db.TarifPusat.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Aktif && t.Kategori == kategori).OrderBy(t => t.Kode).FirstOrDefaultAsync();

    // ---------------- Kamar: sensus tengah malam ----------------

    /// <summary>
    /// Hari kamar per segmen dengan sensus tengah malam: setiap pergantian tanggal (lewat jam 00:00) selama pasien berada di kamar itu = 1 hari.
    /// Hari pindah kamar otomatis masuk kamar baru (malam itu dilewati di kamar baru). Masuk dan pulang di hari yang sama = 1 hari,
    /// dibebankan ke kamar terakhir. Contoh: masuk tgl 1, pindah tgl 3, pulang tgl 6 → 2 hari kamar lama + 3 hari kamar baru.
    /// </summary>
    public static List<(SegmenKamar Segmen, int Hari)> HitungKamar(IEnumerable<SegmenKamar> segmen, DateTime sampai)
    {
        var urut = segmen.OrderBy(s => s.Mulai).ThenBy(s => s.Id).ToList();
        var hasil = urut.Select(s => (s, Math.Max(0, ((s.Selesai ?? sampai).Date - s.Mulai.Date).Days))).ToList();
        if (hasil.Count > 0 && hasil.Sum(h => h.Item2) == 0) hasil[^1] = (hasil[^1].s, 1);
        return hasil;
    }

    // ---------------- Jasa medis ----------------

    /// <summary>Porsi fee per peran dari JSON master, mis. {"Dokter":60,"Perawat":40}.</summary>
    public static Dictionary<string, decimal> BacaPorsi(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return (JsonSerializer.Deserialize<Dictionary<string, decimal>>(json) ?? [])
                .Where(p => p.Value > 0).ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// Jasa medis satu tindakan. Total fee = nominal × jumlah, atau persen × tarif × jumlah (aturan Master Tarif pusat).
    /// Total dibagi per porsi peran; beberapa orang dalam satu peran membagi rata porsi peran itu. Bila ada peran di aturan yang tidak
    /// ikut mengerjakan, porsinya dibagi ke peran yang hadir sesuai perbandingan porsi. Bila tidak ada peran pelaksana yang
    /// tercantum di aturan, total dibagi rata ke semua petugas. Pembulatan ke rupiah; sisa pembulatan ke petugas pertama.
    /// </summary>
    public static (decimal Total, string? Uraian, List<PorsiFee> Porsi) HitungFee(TarifPusat? aturan, decimal tarif, int jumlah,
        IReadOnlyList<(string UserId, string Nama, string? Email, string Peran)> petugas)
    {
        var total = aturan?.FeeJenis switch
        {
            "NOMINAL" => aturan.FeeNilai * jumlah,
            "PERSEN" => Math.Round(tarif * jumlah * aturan.FeeNilai / 100m, 0, MidpointRounding.AwayFromZero),
            _ => 0m,
        };
        if (total <= 0 || petugas.Count == 0) return (0, aturan?.FeeJenis is null ? "Tanpa jasa medis" : null, petugas.Select(p => new PorsiFee(p.UserId, p.Nama, p.Email, p.Peran, 0)).ToList());

        var porsi = BacaPorsi(aturan!.FeePorsi);
        var hadir = porsi.Where(p => petugas.Any(x => string.Equals(x.Peran, p.Key, StringComparison.OrdinalIgnoreCase))).ToList();
        var fee = new decimal[petugas.Count];
        if (hadir.Count == 0)
            for (var i = 0; i < fee.Length; i++) fee[i] = Math.Floor(total / petugas.Count);
        else
        {
            var jumlahPorsi = hadir.Sum(h => h.Value);
            foreach (var (peran, nilai) in hadir)
            {
                var bagianPeran = total * nilai / jumlahPorsi;
                var idx = Enumerable.Range(0, petugas.Count).Where(i => string.Equals(petugas[i].Peran, peran, StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var i in idx) fee[i] = Math.Floor(bagianPeran / idx.Count);
            }
        }
        // Sisa pembulatan ke petugas pertama yang mendapat fee (jumlah fee selalu sama dengan total).
        var penerima = Array.FindIndex(fee, f => f > 0);
        if (penerima >= 0) fee[penerima] += total - fee.Sum();
        var uraianDasar = aturan.FeeJenis == "PERSEN" ? $"{aturan.FeeNilai:0.##}% dari tarif" : $"Rp{aturan.FeeNilai:N0}/tindakan";
        var uraianPorsi = porsi.Count == 0 ? "dibagi rata" : string.Join(" / ", porsi.Select(p => $"{p.Key} {p.Value:0.##}%"));
        return (total, $"{uraianDasar} · {uraianPorsi}", petugas.Select((p, i) => new PorsiFee(p.UserId, p.Nama, p.Email, p.Peran, fee[i])).ToList());
    }

    // ---------------- Rincian tagihan ----------------

    private static async Task<List<BarisTagihan>> LayananBersamaAsync(AppDbContext db, int facilityId, string konteks, int refId)
    {
        var baris = new List<BarisTagihan>();
        var resep = await db.ResepLayanan.AsNoTracking().Where(x => x.FacilityId == facilityId && x.Konteks == konteks && x.RefId == refId
            && x.Status != StatusResepLayanan.Batal).OrderBy(x => x.DimintaPada).ToListAsync();
        foreach (var r in resep)
        {
            var menunggu = r.Status == StatusResepLayanan.Diminta;
            baris.Add(new BarisTagihan(r.Bhp ? JenisBaris.Bhp : JenisBaris.Obat, r.NamaObat,
                (r.Racikan is null ? "" : $"{r.Racikan} · ") + (menunggu ? "menunggu diserahkan farmasi" : r.Bhp ? "dari farmasi" : r.Aturan),
                r.Jumlah, r.Harga, menunggu ? 0 : r.Harga * r.Jumlah, r.DiprosesPada ?? r.DimintaPada, menunggu, $"RES:{r.Id}"));
        }
        var tindakan = await db.TindakanPasien.AsNoTracking().Include(t => t.Petugas).Include(t => t.Bhp)
            .Where(t => t.FacilityId == facilityId && t.Konteks == konteks && t.RefId == refId && t.Status == StatusTindakan.Aktif)
            .OrderBy(t => t.Waktu).ToListAsync();
        foreach (var t in tindakan)
        {
            baris.Add(new BarisTagihan(JenisBaris.Tindakan, t.NamaTindakan, string.Join(", ", t.Petugas.Select(p => p.Nama)), t.Jumlah, t.Tarif, t.Tarif * t.Jumlah, t.Waktu,
                Kunci: $"TINDAKAN:{t.Id}"));
            baris.AddRange(t.Bhp.Select(b => new BarisTagihan(JenisBaris.Bhp, b.Nama, $"dipakai saat {t.NamaTindakan}", b.Jumlah, b.Harga, b.Harga * b.Jumlah, t.Waktu,
                Kunci: $"TBHP:{b.Id}")));
        }
        var lab = await db.LabLayanan.AsNoTracking().Where(l => l.FacilityId == facilityId && l.Konteks == konteks && l.RefId == refId && l.Status != "BATAL")
            .OrderBy(l => l.DimintaPada).ToListAsync();
        baris.AddRange(lab.Select(l => new BarisTagihan(JenisBaris.Lab, l.Nama, l.Status == "SELESAI" ? "hasil sudah keluar" : "menunggu hasil", 1, l.Harga, l.Harga, l.DimintaPada,
            Kunci: $"LAB:{l.Id}")));
        return baris;
    }

    /// <summary>Label kelompok tagihan: Umum/Pribadi = dibayar pasien; BPJS/asuransi = nama penjamin.</summary>
    public static string LabelPenjamin(string kategori, string? nama) => kategori switch
    {
        KategoriPenjamin.Pribadi => "Pribadi (tidak ditanggung, dibayar pasien)",
        KategoriPenjamin.Umum => "Umum (dibayar pasien)",
        KategoriPenjamin.Bpjs => "BPJS Kesehatan",
        _ => string.IsNullOrWhiteSpace(nama) ? kategori : $"Asuransi {nama}",
    };

    /// <summary>
    /// Tetapkan penjamin tiap baris (berdasarkan waktunya bila penjamin berganti di tengah episode), lalu baris yang dipindah kasir ke tagihan
    /// pribadi masuk kelompok Pribadi. Hasil: rincian + kelompok per penjamin + total yang dibayar pasien sendiri.
    /// </summary>
    private static async Task<RincianTagihan> SusunAsync(AppDbContext db, int facilityId, string konteks, int refId, List<BarisTagihan> baris, int hari,
        Func<BarisTagihan, (string Kategori, string Nama)> penjamin)
    {
        var pribadi = await db.ItemPribadi.AsNoTracking().Where(p => p.FacilityId == facilityId && p.Konteks == konteks && p.RefId == refId && p.Aktif)
            .Select(p => p.Kunci).ToListAsync();
        // Item non-medis dari kasir (biaya administrasi, materai): selalu dibayar pasien.
        var tambahan = await db.ItemTambahanTagihan.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Konteks == konteks && t.RefId == refId)
            .OrderBy(t => t.Id).ToListAsync();
        baris = [.. baris, .. tambahan.Select(t => new BarisTagihan(JenisBaris.Admin, t.Nama, "non-medis", t.Jumlah, t.Harga, t.Harga * t.Jumlah, t.Waktu,
            Kunci: $"ADMIN:{t.Id}", Kategori: KategoriPenjamin.Pribadi))];
        var hasil = baris.Select(b =>
        {
            if (pribadi.Contains(b.Kunci)) return b with { Kategori = KategoriPenjamin.Pribadi, Penjamin = LabelPenjamin(KategoriPenjamin.Pribadi, null), Pribadi = true };
            var (kat, nama) = b.Kategori.Length > 0 ? (b.Kategori, b.Penjamin) : penjamin(b);
            return b with { Kategori = kat, Penjamin = LabelPenjamin(kat, nama) };
        }).ToList();
        decimal Jumlah(string jenis) => hasil.Where(b => b.Jenis == jenis).Sum(b => b.Subtotal);
        var kelompok = hasil.GroupBy(b => b.Penjamin).Select(g => new KelompokPenjamin(g.Key, g.First().Kategori, g.Sum(b => b.Subtotal),
            KategoriPenjamin.Menanggung(g.First().Kategori))).OrderBy(k => !k.Ditanggung).ThenBy(k => k.Penjamin).ToList();
        var pasien = kelompok.Where(k => !k.Ditanggung).Sum(k => k.Total);
        return new RincianTagihan(hasil, Jumlah(JenisBaris.Kamar), Jumlah(JenisBaris.Visite), Jumlah(JenisBaris.JasaIgd), Jumlah(JenisBaris.Obat),
            Jumlah(JenisBaris.Bhp), Jumlah(JenisBaris.Tindakan), Jumlah(JenisBaris.Lab), hasil.Sum(b => b.Subtotal), hari, hasil.Any(b => b.Menunggu),
            kelompok, pasien, hasil.Sum(b => b.Subtotal) - pasien);
    }

    /// <summary>Periode penjamin rawat inap (urut waktu). Data lama tanpa periode: satu periode dari penjamin episode.</summary>
    public static async Task<List<PeriodePenjaminInap>> PeriodeAsync(AppDbContext db, RawatInap ri)
    {
        var p = await db.PeriodePenjaminInap.AsNoTracking().Where(x => x.RawatInapId == ri.Id).OrderBy(x => x.Mulai).ThenBy(x => x.Id).ToListAsync();
        return p.Count > 0 ? p : [new PeriodePenjaminInap { RawatInapId = ri.Id, Kategori = ri.Penjamin, Nama = ri.NamaPenjamin ?? ri.Penjamin, Mulai = ri.Masuk }];
    }

    /// <summary>
    /// Hari kamar per segmen kamar DAN per periode penjamin (sensus tengah malam): segmen dipotong pada waktu penggantian penjamin,
    /// jadi malam sebelum penggantian ditanggung penjamin lama dan sesudahnya penjamin baru. Total 0 malam → 1 hari ke potongan terakhir.
    /// </summary>
    public static List<(SegmenKamar Segmen, PeriodePenjaminInap Periode, DateTime Mulai, DateTime Selesai, int Hari)> HitungKamarPerPenjamin(
        IEnumerable<SegmenKamar> segmen, List<PeriodePenjaminInap> periode, DateTime sampai)
    {
        var hasil = new List<(SegmenKamar, PeriodePenjaminInap, DateTime, DateTime, int)>();
        foreach (var s in segmen.OrderBy(s => s.Mulai).ThenBy(s => s.Id))
        {
            var akhirSeg = s.Selesai ?? sampai;
            for (var i = 0; i < periode.Count; i++)
            {
                var p = periode[i];
                var mulaiP = i == 0 ? DateTime.MinValue : p.Mulai;           // periode pertama mencakup sejak awal episode
                var akhirP = i == periode.Count - 1 ? DateTime.MaxValue : periode[i + 1].Mulai;
                var a = s.Mulai > mulaiP ? s.Mulai : mulaiP;
                var b = akhirSeg < akhirP ? akhirSeg : akhirP;
                if (b <= a) continue;   // segmen kamar tidak bersinggungan dengan periode penjamin ini
                hasil.Add((s, p, a, b, Math.Max(0, (b.Date - a.Date).Days)));
            }
        }
        if (hasil.Count > 0 && hasil.Sum(h => h.Item5) == 0) hasil[^1] = hasil[^1] with { Item5 = 1 };
        return hasil;
    }

    /// <summary>Rincian tagihan rawat inap: kamar per segmen & penjamin, visite, obat & racikan, BHP, tindakan, lab. ri harus memuat Catatan dan Segmen.</summary>
    public static async Task<RincianTagihan> RawatInapAsync(AppDbContext db, RawatInap ri)
    {
        var sampai = ri.Keluar ?? DateTime.Now;
        var periode = await PeriodeAsync(db, ri);
        var baris = new List<BarisTagihan>();
        var kamar = HitungKamarPerPenjamin(ri.Segmen, periode, sampai);
        baris.AddRange(kamar.Select(k => new BarisTagihan(JenisBaris.Kamar,
            k.Segmen.NamaKamar.Contains(k.Segmen.Kelas, StringComparison.OrdinalIgnoreCase) ? k.Segmen.NamaKamar : $"{k.Segmen.NamaKamar} ({k.Segmen.Kelas})",
            $"{k.Mulai:dd MMM HH:mm} – {(ri.Keluar is null && k.Selesai >= sampai ? "sekarang" : k.Selesai.ToString("dd MMM HH:mm"))} · bed {k.Segmen.NomorBed}",
            k.Hari, k.Segmen.TarifPerHari, k.Hari * k.Segmen.TarifPerHari, k.Mulai, Kunci: $"KAMAR:{k.Segmen.Id}:{k.Periode.Id}",
            Penjamin: k.Periode.Nama, Kategori: k.Periode.Kategori)));
        baris.AddRange(ri.Catatan.Where(c => c.Jenis == "VISITE").OrderBy(c => c.Waktu)
            .Select(c => new BarisTagihan(JenisBaris.Visite, "Visite dokter", c.OlehNama, 1, c.Tarif, c.Tarif, c.Waktu, Kunci: $"VISITE:{c.Id}")));
        baris.AddRange(await LayananBersamaAsync(db, ri.FacilityId, "RI", ri.Id));
        // Item lain ikut penjamin yang berlaku pada waktu item itu (periode terakhir yang mulainya ≤ waktu item).
        PeriodePenjaminInap PadaWaktu(DateTime? w) => periode.LastOrDefault(p => w is null || p.Mulai <= w) ?? periode[0];
        return await SusunAsync(db, ri.FacilityId, "RI", ri.Id, baris, kamar.Sum(k => k.Hari), b => { var p = PadaWaktu(b.Waktu); return (p.Kategori, p.Nama); });
    }

    /// <summary>Simpan total tagihan rawat inap (saat pulang, atau koreksi selama menunggu pelunasan).</summary>
    public static void SimpanTotalRi(RawatInap ri, RincianTagihan r)
    {
        ri.BiayaKamar = r.Kamar; ri.BiayaVisite = r.Visite; ri.BiayaObat = r.Obat; ri.BiayaBhp = r.Bhp;
        ri.BiayaTindakan = r.Tindakan; ri.BiayaLab = r.Lab; ri.Total = r.Total;
    }

    /// <summary>Koreksi layanan (tindakan/lab batal) saat pasien sudah pulang tapi belum lunas: total yang tersimpan dihitung ulang.</summary>
    public static async Task HitungUlangRiBilaMenungguAsync(AppDbContext db, string konteks, int refId)
    {
        if (konteks != "RI") return;
        var ri = await db.RawatInap.Include(r => r.Catatan).Include(r => r.Segmen).FirstOrDefaultAsync(r => r.Id == refId);
        if (ri?.Status == StatusInap.MenungguBayar) SimpanTotalRi(ri, await RawatInapAsync(db, ri));
    }

    /// <summary>Rincian tagihan IGD: jasa pelayanan IGD (tarif pusat, disalin saat disposisi), obat, BHP, tindakan, lab. Satu penjamin per episode IGD.</summary>
    public static async Task<RincianTagihan> IgdAsync(AppDbContext db, KunjunganIgd i)
    {
        var baris = new List<BarisTagihan>();
        if (i.WaktuDisposisi is not null)
            baris.Add(new BarisTagihan(JenisBaris.JasaIgd, "Jasa pelayanan IGD", null, 1, i.Biaya, i.Biaya, i.WaktuDisposisi, Kunci: "JASA_IGD"));
        else
        {
            // Sebelum disposisi: perkiraan dari tarif pusat saat ini (disalin saat disposisi).
            var t = await TarifAsync(db, i.FacilityId, KategoriTarif.Igd);
            baris.Add(new BarisTagihan(JenisBaris.JasaIgd, "Jasa pelayanan IGD", t is null ? "tarif IGD belum ditetapkan pusat" : "ditetapkan saat disposisi",
                1, t?.Harga ?? 0, t?.Harga ?? 0, i.Datang, Kunci: "JASA_IGD"));
        }
        baris.AddRange(await LayananBersamaAsync(db, i.FacilityId, "IGD", i.Id));
        return await SusunAsync(db, i.FacilityId, "IGD", i.Id, baris, 0, _ => (i.Penjamin, i.NamaPenjamin ?? i.Penjamin));
    }

    /// <summary>Rincian tagihan rawat jalan dari baris kasir (konsultasi, tindakan, lab, obat), dikelompokkan per penjamin + item pribadi.</summary>
    public static Task<RincianTagihan> RawatJalanAsync(AppDbContext db, Kunjungan k, List<BarisTagihan> baris) =>
        SusunAsync(db, k.FacilityId, "RJ", k.Id, baris, 0, _ => (k.Penjamin, k.Penjamin));
}
