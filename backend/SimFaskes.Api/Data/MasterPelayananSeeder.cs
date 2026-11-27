using Microsoft.EntityFrameworkCore;

namespace SimFaskes.Api.Data;

// Master obat farmasi klinik dan pemeriksaan lab CONTOH untuk setiap klinik (Development).
// Isinya sama dengan data yang dulu tertulis di kode browser. Harga dan stok harus diganti data asli klien.
// Aman dijalankan berulang: data yang sudah ada tidak dibuat ulang.
public static class MasterPelayananSeeder
{
    private static readonly (string Nama, string Satuan, decimal Harga, int Stok, string Batch, string Kedaluwarsa)[] Obat =
    [
        ("Paracetamol 500 mg", "tablet", 1000, 420, "PCM2611", "2027-08"),
        ("Amoxicillin 500 mg", "kapsul", 2500, 180, "AMX2609", "2027-03"),
        ("Antasida Doen", "tablet", 800, 260, "ANT2607", "2027-01"),
        ("Ibuprofen 400 mg", "tablet", 1500, 35, "IBU2605", "2026-12"),
        ("Cetirizine 10 mg", "tablet", 1800, 150, "CTZ2610", "2027-06"),
        ("Vitamin B Kompleks", "tablet", 600, 500, "VBC2612", "2028-01"),
    ];

    private static readonly (string Nama, decimal Harga, string Rujukan)[] Lab =
    [
        ("Darah Lengkap", 85000, "Hb 12-16 g/dL"),
        ("Gula Darah Sewaktu", 30000, "< 140 mg/dL"),
        ("Kolesterol Total", 45000, "< 200 mg/dL"),
        ("Urin Lengkap", 50000, "Normal"),
        ("Rontgen Thorax", 150000, "Kesan normal"),
    ];

    public static async Task SeedAsync(AppDbContext db)
    {
        // Setiap fasilitas yang punya poli dianggap klinik.
        var klinik = await db.Poli.Select(p => p.FacilityId).Distinct().OrderBy(id => id).ToListAsync();
        foreach (var id in klinik)
        {
            var adaObat = (await db.ObatKlinik.Where(o => o.FacilityId == id).Select(o => o.Nama).ToListAsync()).ToHashSet();
            foreach (var o in Obat.Where(o => !adaObat.Contains(o.Nama)))
                db.ObatKlinik.Add(new ObatKlinik { FacilityId = id, Nama = o.Nama, Satuan = o.Satuan, Harga = o.Harga, Stok = o.Stok, Batch = o.Batch, Kedaluwarsa = o.Kedaluwarsa });
            var adaLab = (await db.PemeriksaanLab.Where(l => l.FacilityId == id).Select(l => l.Nama).ToListAsync()).ToHashSet();
            foreach (var l in Lab.Where(l => !adaLab.Contains(l.Nama)))
                db.PemeriksaanLab.Add(new PemeriksaanLab { FacilityId = id, Nama = l.Nama, Harga = l.Harga, Rujukan = l.Rujukan });
            await db.SaveChangesAsync();
        }
    }
}
