using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>
/// Tarif pusat di cabang: Master Tindakan dan kamar rawat inap ditautkan ke tarif pusat (kode tarif) sehingga harga, kelas kamar,
/// dan aturan jasa medis mengikuti pusat. Juga berisi tarif CONTOH (sama dengan seed cloud ERP) untuk server tanpa sinkron (dev/uji).
/// </summary>
public static class TarifPusatLokal
{
    public record Contoh(string Kode, string Nama, string Kategori, decimal Harga, decimal Bpjs, string BerlakuDi, string? Kelas = null, string? Icd9 = null,
        string? FeeJenis = null, decimal FeeNilai = 0, string? Porsi = null);

    private const string Perawat100 = """{"Perawat":100}""";
    private const string Dokter100 = """{"Dokter":100}""";
    private const string Dokter70 = """{"Dokter":70,"Perawat":30}""";

    /// <summary>Sama dengan systemTariffs di seed cloud ERP (kode tarif = kunci penautan).</summary>
    public static readonly Contoh[] Daftar =
    [
        new("IGD-01", "Jasa Pelayanan IGD", KategoriTarif.Igd, 150_000, 0, "Semua Klinik"),
        new("VST-01", "Visite Dokter Rawat Inap", KategoriTarif.Visite, 150_000, 0, "Semua Klinik"),
        new("KMR-VIP-01", "Kamar Rawat Inap VIP / Hari", KategoriTarif.Kamar, 850_000, 500_000, "Klinik Utama", "VIP"),
        new("KMR-K1-01", "Kamar Rawat Inap Kelas 1 / Hari", KategoriTarif.Kamar, 500_000, 300_000, "Klinik Utama", "Kelas 1"),
        new("KMR-K2-01", "Kamar Rawat Inap Kelas 2 / Hari", KategoriTarif.Kamar, 350_000, 200_000, "Klinik Utama", "Kelas 2"),
        new("KMR-K3-01", "Kamar Rawat Inap Kelas 3 / Hari", KategoriTarif.Kamar, 200_000, 150_000, "Klinik Utama", "Kelas 3"),
        new("TND-NEB-01", "Tindakan Nebulisasi Dewasa/Anak", KategoriTarif.Tindakan, 85_000, 65_000, "Semua Klinik", null, "93.94", "NOMINAL", 10_000, Perawat100),
        new("TND-INJ-01", "Injeksi obat", KategoriTarif.Tindakan, 25_000, 0, "Semua Klinik", null, "99.29", "NOMINAL", 5_000, Perawat100),
        new("TND-HCT-01", "Jahit luka (hecting) sampai 5 jahitan", KategoriTarif.Tindakan, 100_000, 0, "Semua Klinik", null, "86.59", "PERSEN", 30, Dokter70),
        new("TND-LKA-01", "Perawatan luka / ganti balut (kassa)", KategoriTarif.Tindakan, 50_000, 0, "Semua Klinik", null, "93.57", "NOMINAL", 10_000, Perawat100),
        new("TND-EKG-01", "Rekam jantung (EKG)", KategoriTarif.Tindakan, 75_000, 0, "Semua Klinik", null, "89.52", "NOMINAL", 10_000, Perawat100),
        new("TND-INF-01", "Pemasangan infus", KategoriTarif.Tindakan, 75_000, 0, "Semua Klinik", null, "38.93", "NOMINAL", 15_000, Perawat100),
        new("TND-INF-02", "Ganti cairan infus", KategoriTarif.Tindakan, 30_000, 0, "Semua Klinik", null, null, "NOMINAL", 5_000, Perawat100),
        new("TND-THT-01", "Irigasi telinga (serumen)", KategoriTarif.Tindakan, 60_000, 0, "Semua Klinik", null, "96.52", "PERSEN", 30, Dokter100),
        new("TND-GG-01", "Tambal gigi", KategoriTarif.Tindakan, 150_000, 0, "Semua Klinik", null, "23.2", "PERSEN", 40, Dokter100),
        new("TND-GG-02", "Cabut gigi", KategoriTarif.Tindakan, 125_000, 0, "Semua Klinik", null, "23.09", "PERSEN", 40, Dokter100),
        new("TND-GG-03", "Pembersihan karang gigi (scaling)", KategoriTarif.Tindakan, 200_000, 0, "Semua Klinik", null, "96.54", "PERSEN", 40, Dokter100),
        new("TND-OPS-01", "Operasi kecil (bedah minor)", KategoriTarif.Tindakan, 1_500_000, 0, "Klinik Utama", null, null, "PERSEN", 35, Dokter70),
        new("TND-OPS-02", "Operasi sedang", KategoriTarif.Tindakan, 4_500_000, 0, "Klinik Utama", null, null, "PERSEN", 35, Dokter70),
        new("TND-KPO-01", "Kontrol & perawatan luka pasca operasi", KategoriTarif.Tindakan, 100_000, 0, "Semua Klinik", null, null, "PERSEN", 30, """{"Dokter":60,"Perawat":40}"""),
    ];

    /// <summary>Konteks layanan tindakan contoh (sama dengan seed cloud). Yang tidak tercantum berlaku di semua konteks.</summary>
    public static readonly Dictionary<string, string> KonteksContoh = new()
    {
        ["TND-OPS-01"] = "IGD,RI", ["TND-OPS-02"] = "RI", ["TND-INF-01"] = "IGD,RI", ["TND-INF-02"] = "IGD,RI",
        ["TND-GG-01"] = "RJ", ["TND-GG-02"] = "RJ", ["TND-GG-03"] = "RJ", ["TND-THT-01"] = "RJ", ["TND-HCT-01"] = "RJ,IGD", ["TND-KPO-01"] = "RJ,RI",
    };

    /// <summary>Isi tarif contoh untuk klinik yang belum pernah menerima tarif dari pusat (aman diulang). Data pusat menimpa saat sinkron.</summary>
    public static async Task SeedAsync(AppDbContext db)
    {
        var klinik = (await db.Poli.Select(p => new { p.FacilityId, p.Facility!.Kode }).Distinct().ToListAsync())
            .Where(x => Outlet.OutletAktif.Seed(x.Kode)).Select(x => x.FacilityId).ToList();
        foreach (var id in klinik)
        {
            if (!await db.TarifPusat.AnyAsync(t => t.FacilityId == id))
            {
                foreach (var c in Daftar)
                    db.TarifPusat.Add(new TarifPusat
                    {
                        FacilityId = id, Kode = c.Kode, Nama = c.Nama, Kategori = c.Kategori, Harga = c.Harga, TarifBpjs = c.Bpjs, BerlakuDi = c.BerlakuDi,
                        KelasKamar = c.Kelas, Icd9 = c.Icd9, FeeJenis = c.FeeJenis, FeeNilai = c.FeeNilai, FeePorsi = c.Porsi,
                        Konteks = KonteksContoh.GetValueOrDefault(c.Kode),
                    });
                await db.SaveChangesAsync();
            }
            await TautkanAsync(db, id);
        }
    }

    /// <summary>
    /// Pemetaan awal tindakan ↔ poli berdasarkan nama tindakan dan nama poli (hanya tindakan rawat jalan, dan hanya yang belum diatur Admin):
    /// tindakan gigi → poli Gigi; injeksi/nebulisasi/imunisasi → poli Umum dan poli KIA; tindakan lain → poli Umum.
    /// Tindakan yang tidak berlaku di rawat jalan tidak punya poli. Admin cabang bisa mengubah di Master Layanan.
    /// </summary>
    public static async Task<int> PetakanPoliAsync(AppDbContext db, int facilityId, CancellationToken stop = default)
    {
        var poli = await db.Poli.AsNoTracking().Where(p => p.FacilityId == facilityId && p.Aktif).ToListAsync(stop);
        List<int> PoliBernama(params string[] kata) => poli.Where(p => kata.Any(k => p.Nama.Contains(k, StringComparison.OrdinalIgnoreCase))).Select(p => p.Id).ToList();
        var umum = PoliBernama("umum"); var gigi = PoliBernama("gigi"); var kia = PoliBernama("kia", "anak", "kandungan", "ibu");
        var berubah = 0;
        foreach (var t in await db.TindakanMedis.Include(x => x.Poli).Where(x => x.FacilityId == facilityId && !x.PoliDiaturAdmin).ToListAsync(stop))
        {
            var n = t.Nama.ToLowerInvariant();
            var target = !KonteksTindakan.Berlaku(t.Konteks, "RJ") ? []
                : n.Contains("gigi") || n.Contains("scaling") || n.Contains("karang") ? gigi
                : n.Contains("injeksi") || n.Contains("suntik") || n.Contains("nebul") || n.Contains("imunisasi") ? [.. umum, .. kia]
                : umum;
            var lama = t.Poli.Select(p => p.PoliId).Order().ToList();
            var baru = target.Distinct().Order().ToList();
            if (lama.SequenceEqual(baru)) continue;
            t.Poli.Clear();
            foreach (var id in baru) t.Poli.Add(new TindakanPoli { TindakanMedisId = t.Id, PoliId = id });
            berubah++;
        }
        await db.SaveChangesAsync(stop);
        return berubah;
    }

    /// <summary>
    /// Tautkan Master Tindakan & kamar cabang ke tarif pusat: tindakan dicocokkan lewat kode tarif, lalu kode ICD-9, lalu nama;
    /// tarif tindakan pusat yang belum ada di cabang dibuatkan. Harga/kelas mengikuti pusat; tarif yang dinonaktifkan pusat ikut nonaktif.
    /// Mengembalikan jumlah baris yang berubah.
    /// </summary>
    public static async Task<int> TautkanAsync(AppDbContext db, int facilityId, CancellationToken stop = default)
    {
        var berubah = 0;
        var tarif = await db.TarifPusat.Where(t => t.FacilityId == facilityId).ToListAsync(stop);
        var aktif = tarif.Where(t => t.Aktif).ToDictionary(t => t.Kode);

        var tindakan = await db.TindakanMedis.Where(t => t.FacilityId == facilityId).ToListAsync(stop);
        foreach (var tp in aktif.Values.Where(t => t.Kategori == KategoriTarif.Tindakan))
        {
            var t = tindakan.FirstOrDefault(x => x.KodeTarif == tp.Kode)
                ?? tindakan.FirstOrDefault(x => x.KodeTarif is null && tp.Icd9 is not null && x.Kode == tp.Icd9)
                ?? tindakan.FirstOrDefault(x => x.KodeTarif is null && string.Equals(x.Nama, tp.Nama, StringComparison.OrdinalIgnoreCase));
            if (t is null)
            {
                t = new TindakanMedis { FacilityId = facilityId, Nama = tp.Nama };
                db.TindakanMedis.Add(t); tindakan.Add(t); berubah++;
            }
            // Nama mengikuti pusat bila tidak bentrok dengan tindakan lain di cabang (nama unik per cabang).
            var namaBaru = tindakan.Any(x => x != t && string.Equals(x.Nama, tp.Nama, StringComparison.OrdinalIgnoreCase)) ? t.Nama : tp.Nama;
            var konteks = string.IsNullOrWhiteSpace(tp.Konteks) ? KonteksTindakan.Semua : tp.Konteks;
            if (t.KodeTarif != tp.Kode || t.Harga != tp.Harga || !t.Aktif || t.Nama != namaBaru || t.Konteks != konteks || (tp.Icd9 is not null && t.Kode != tp.Icd9)) berubah++;
            t.KodeTarif = tp.Kode; t.Harga = tp.Harga; t.Aktif = true; t.Nama = namaBaru; t.Konteks = konteks;
            if (tp.Icd9 is not null) t.Kode = tp.Icd9;
        }
        foreach (var t in tindakan.Where(t => t.KodeTarif is not null && !aktif.ContainsKey(t.KodeTarif) && t.Aktif)) { t.Aktif = false; berubah++; }

        await db.SaveChangesAsync(stop);
        berubah += await PetakanPoliAsync(db, facilityId, stop);

        var tarifKamar = aktif.Values.Where(t => t.Kategori == KategoriTarif.Kamar).ToList();
        foreach (var k in await db.Kamar.Where(k => k.FacilityId == facilityId).ToListAsync(stop))
        {
            // Kamar lama tanpa kode tarif: ditautkan ke tarif pusat dengan kelas yang sama.
            k.KodeTarif ??= tarifKamar.FirstOrDefault(t => string.Equals(t.KelasKamar, k.Kelas, StringComparison.OrdinalIgnoreCase))?.Kode;
            if (k.KodeTarif is null) continue;
            if (aktif.TryGetValue(k.KodeTarif, out var tk) && tk.Kategori == KategoriTarif.Kamar)
            {
                var kelas = tk.KelasKamar ?? k.Kelas;
                if (k.TarifPerHari != tk.Harga || k.Kelas != kelas) berubah++;
                k.TarifPerHari = tk.Harga; k.Kelas = kelas;
            }
            else if (k.Aktif) { k.Aktif = false; berubah++; }   // tarif kelas dihapus/nonaktif di pusat: kamar tidak bisa dipakai admisi baru
        }
        await db.SaveChangesAsync(stop);
        return berubah;
    }
}
