using Microsoft.EntityFrameworkCore;

namespace SimFaskes.Api.Data;

// Master obat farmasi klinik dan pemeriksaan lab CONTOH untuk setiap klinik (Development).
// Isinya sama dengan data yang dulu tertulis di kode browser. Harga dan stok harus diganti data asli klien.
// Aman dijalankan berulang: data yang sudah ada tidak dibuat ulang.
public static class MasterPelayananSeeder
{
    // Setiap obat contoh punya alternatif setara untuk demonstrasi substitusi di kasir.
    // Kesetaraan ditulis eksplisit (zat aktif, kekuatan, bentuk), bukan ditebak dari nama merek.
    private record ObatContoh(string Nama, string Satuan, decimal Harga, int Stok, string Batch, string Kedaluwarsa,
        string ZatAktif, string Kekuatan, string BentukSediaan);

    private static readonly ObatContoh[] Obat =
    [
        new("Paracetamol 500 mg", "tablet", 1000, 420, "PCM2611", "2027-08", "Paracetamol", "500 mg", "Tablet"),
        new("Paracetamol Merek B 500 mg", "tablet", 900, 180, "PCM-B2610", "2027-10", "Paracetamol", "500 mg", "Tablet"),
        new("Amoxicillin 500 mg", "kapsul", 2500, 180, "AMX2609", "2027-03", "Amoxicillin", "500 mg", "Kapsul"),
        new("Amoxicillin Merek B 500 mg", "kapsul", 2200, 120, "AMX-B2611", "2027-09", "Amoxicillin", "500 mg", "Kapsul"),
        // Data master lama memakai bentuk kaplet; pasangan ini sengaja terpisah dari kapsul karena bentuk sediaan wajib sama.
        new("Amoxicillin Merek B 500 mg Kaplet", "kaplet", 2200, 120, "AMX-BK2611", "2027-09", "Amoxicillin", "500 mg", "Kaplet"),
        new("Antasida Doen", "tablet", 800, 260, "ANT2607", "2027-01", "Antasida DOEN", "Formula DOEN", "Tablet"),
        new("Antasida Doen Merek B", "tablet", 750, 140, "ANT-B2608", "2027-05", "Antasida DOEN", "Formula DOEN", "Tablet"),
        new("Ibuprofen 400 mg", "tablet", 1500, 35, "IBU2605", "2026-12", "Ibuprofen", "400 mg", "Tablet"),
        new("Ibuprofen Merek B 400 mg", "tablet", 1300, 120, "IBU-B2609", "2027-06", "Ibuprofen", "400 mg", "Tablet"),
        new("Cetirizine 10 mg", "tablet", 1800, 150, "CTZ2610", "2027-06", "Cetirizine", "10 mg", "Tablet"),
        new("Cetirizine Merek B 10 mg", "tablet", 1600, 110, "CTZ-B2610", "2027-08", "Cetirizine", "10 mg", "Tablet"),
        new("Vitamin B Kompleks", "tablet", 600, 500, "VBC2612", "2028-01", "Vitamin B Kompleks", "Formula B Kompleks", "Tablet"),
        new("Vitamin B Kompleks Merek B", "tablet", 550, 220, "VBC-B2612", "2028-03", "Vitamin B Kompleks", "Formula B Kompleks", "Tablet"),
    ];

    private static readonly (string Nama, decimal Harga, string Rujukan)[] Lab =
    [
        ("Darah Lengkap", 85000, "Hb 12-16 g/dL"),
        ("Gula Darah Sewaktu", 30000, "< 140 mg/dL"),
        ("Kolesterol Total", 45000, "< 200 mg/dL"),
        ("Urin Lengkap", 50000, "Normal"),
        ("Rontgen Thorax", 150000, "Kesan normal"),
    ];

    // Tindakan medis rawat jalan CONTOH (kode ICD-9-CM untuk klaim). Harga contoh, ganti dengan tarif asli klinik.
    private static readonly (string Kode, string Nama, decimal Harga)[] Tindakan =
    [
        ("93.94", "Nebulizer", 60000),
        ("99.29", "Injeksi obat", 25000),
        ("86.59", "Jahit luka (hecting) sampai 5 jahitan", 100000),
        ("93.57", "Perawatan luka / ganti balut", 50000),
        ("89.52", "Rekam jantung (EKG)", 75000),
        ("38.93", "Pemasangan infus", 75000),
        ("96.52", "Irigasi telinga (serumen)", 60000),
        ("23.2", "Tambal gigi", 150000),
        ("23.09", "Cabut gigi", 125000),
        ("96.54", "Pembersihan karang gigi (scaling)", 200000),
    ];

    // Kamar rawat inap CONTOH, hanya Klinik Utama (satu-satunya cabang dengan rawat inap).
    // Tarif VIP disamakan dengan Master Tarif ERP (KMR-VIP-01); kelas lain contoh, ganti dengan tarif asli klinik.
    private static readonly (string Kode, string Nama, string Kelas, decimal Tarif, int Bed)[] KamarContoh =
    [
        ("VIP-01", "Ruang Melati (VIP)", "VIP", 850_000, 1),
        ("VIP-02", "Ruang Mawar (VIP)", "VIP", 850_000, 1),
        ("K1-01", "Ruang Anggrek (Kelas 1)", "Kelas 1", 500_000, 2),
        ("K2-01", "Ruang Dahlia (Kelas 2)", "Kelas 2", 350_000, 4),
        ("K3-01", "Ruang Kenanga (Kelas 3)", "Kelas 3", 200_000, 6),
    ];

    /// <summary>Kamar rawat inap contoh untuk Klinik Utama. Aman dijalankan berulang.</summary>
    public static async Task SeedKamarAsync(AppDbContext db)
    {
        if (!Outlet.OutletAktif.Seed(DemoSeeder.KodeKlinikUtama)) return;
        var id = await db.Facility.Where(f => f.Kode == DemoSeeder.KodeKlinikUtama).Select(f => (int?)f.Id).FirstOrDefaultAsync();
        if (id is null || await db.Kamar.AnyAsync(k => k.FacilityId == id)) return;
        foreach (var k in KamarContoh)
            db.Kamar.Add(new Kamar { FacilityId = id.Value, Kode = k.Kode, Nama = k.Nama, Kelas = k.Kelas, TarifPerHari = k.Tarif, JumlahBed = k.Bed });
        await db.SaveChangesAsync();
    }

    public static async Task SeedAsync(AppDbContext db)
    {
        // Setiap fasilitas yang punya poli dianggap klinik.
        var klinik = (await db.Poli.Select(p => new { p.FacilityId, p.Facility!.Kode }).Distinct().ToListAsync())
            .Where(x => Outlet.OutletAktif.Seed(x.Kode)).Select(x => x.FacilityId).OrderBy(id => id).ToList();
        foreach (var id in klinik)
        {
            // Data contoh hanya diisi bila tabel cabang masih kosong. Setelah itu datanya milik admin cabang (lab, tindakan)
            // atau pusat (obat, lewat sinkron), jadi nama yang diubah/dinonaktifkan tidak dibuat ulang saat server menyala.
            var obatLokal = await db.ObatKlinik.Where(o => o.FacilityId == id).ToListAsync();
            foreach (var o in Obat)
            {
                var ada = obatLokal.FirstOrDefault(x => x.Nama == o.Nama);
                if (ada is null)
                {
                    db.ObatKlinik.Add(new ObatKlinik { FacilityId = id, Nama = o.Nama, Satuan = o.Satuan, Harga = o.Harga, Stok = o.Stok, Batch = o.Batch,
                        Kedaluwarsa = o.Kedaluwarsa, ZatAktif = o.ZatAktif, Kekuatan = o.Kekuatan, BentukSediaan = o.BentukSediaan });
                }
                else
                {
                    // Data contoh lama mungkin sudah ada sebelum metadata substitusi dibuat; isi yang kosong saja.
                    ada.ZatAktif ??= o.ZatAktif;
                    ada.Kekuatan ??= o.Kekuatan;
                    ada.BentukSediaan ??= o.BentukSediaan;
                }
            }
            var adaTindakan = await db.TindakanMedis.AnyAsync(t => t.FacilityId == id) ? Tindakan.Select(t => t.Nama).ToHashSet() : [];
            foreach (var t in Tindakan.Where(t => !adaTindakan.Contains(t.Nama)))
                db.TindakanMedis.Add(new TindakanMedis { FacilityId = id, Kode = t.Kode, Nama = t.Nama, Harga = t.Harga });
            var adaLab = await db.PemeriksaanLab.AnyAsync(l => l.FacilityId == id) ? Lab.Select(l => l.Nama).ToHashSet() : [];
            foreach (var l in Lab.Where(l => !adaLab.Contains(l.Nama)))
                db.PemeriksaanLab.Add(new PemeriksaanLab { FacilityId = id, Nama = l.Nama, Harga = l.Harga, Rujukan = l.Rujukan });
            await db.SaveChangesAsync();
        }
    }
}
