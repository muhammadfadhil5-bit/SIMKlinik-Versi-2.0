using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Data;

// Riwayat CONTOH 13 hari ke belakang untuk laporan owner (hanya Development, dipanggil dari DemoSeeder):
// - Kunjungan yang sudah selesai (atau batal) di setiap klinik.
// - Pesanan apotek online yang sudah selesai (atau dibatalkan). Stok obat tidak diubah.
// Hari yang sudah punya data dilewati, jadi aman dijalankan berulang dan tidak menimpa data asli.
// Angka dibuat dengan Random ber-seed per tanggal, jadi hasilnya sama setiap kali dibuat ulang.
public static class RiwayatDemoSeeder
{
    public const int JumlahHari = 13;

    private static readonly string[] NamaPembeli =
        ["Rahmat Hidayat", "Siti Nurhaliza", "Dimas Prakoso", "Ayu Lestari", "Bayu Saputra", "Nina Kurnia", "Hadi Santoso", "Putri Amelia"];

    public static async Task SeedAsync(AppDbContext db, ILogger logger)
    {
        var hariIni = KunjunganService.HariIni;
        foreach (var (kode, min, maks) in new[] { (DemoSeeder.KodeKlinikUtama, 14, 24), (DemoSeeder.KodeKlinikPratama, 8, 16) })
        {
            if (!Outlet.OutletAktif.Seed(kode)) continue;
            var id = await db.Facility.Where(f => f.Kode == kode).Select(f => (int?)f.Id).FirstOrDefaultAsync();
            if (id is int facilityId) await KunjunganLaluAsync(db, facilityId, hariIni, min, maks, logger);
        }
        var apotek = await db.Facility.Where(f => f.Kode == ApotekSeeder.KodeApotek).Select(f => (int?)f.Id).FirstOrDefaultAsync();
        if (apotek is int apotekId && Outlet.OutletAktif.Seed(ApotekSeeder.KodeApotek)) await PesananLaluAsync(db, apotekId, hariIni, logger);
        await PembayaranContohAsync(db, hariIni, logger);
    }

    /// <summary>
    /// Pembayaran untuk kunjungan contoh yang sudah SELESAI tetapi belum punya catatan pembayaran
    /// (kunjungan riwayat dan kunjungan contoh hari ini tidak melewati kasir sungguhan).
    /// Isinya konsultasi, kadang pemeriksaan lab, dan kadang obat, dengan harga dari master klinik.
    /// </summary>
    private static async Task PembayaranContohAsync(AppDbContext db, DateOnly hariIni, ILogger logger)
    {
        var awal = hariIni.AddDays(-JumlahHari);
        var tanpaBayar = await db.Kunjungan.Include(k => k.Poli)
            .Where(k => k.Tanggal >= awal && k.Status == StatusKunjungan.Completed && !db.Pembayaran.Any(p => p.KunjunganId == k.Id))
            .ToListAsync();
        if (tanpaBayar.Count == 0) return;
        var obat = await db.ObatKlinik.Where(o => o.Aktif).ToListAsync();
        var lab = await db.PemeriksaanLab.Where(l => l.Aktif).ToListAsync();

        foreach (var k in tanpaBayar)
        {
            var acak = new Random(k.Id);
            var item = new List<PembayaranItem> { new() { Jenis = JenisTagihan.Konsultasi, Nama = $"Konsultasi {k.Poli!.Nama}", Harga = k.Poli.Tarif, Jumlah = 1 } };
            var labKlinik = lab.Where(l => l.FacilityId == k.FacilityId).ToList();
            if (labKlinik.Count > 0 && acak.NextDouble() < 0.25)
            {
                var l = labKlinik[acak.Next(labKlinik.Count)];
                item.Add(new PembayaranItem { Jenis = JenisTagihan.Lab, Nama = l.Nama, Harga = l.Harga, Jumlah = 1 });
            }
            var obatKlinik = obat.Where(o => o.FacilityId == k.FacilityId).ToList();
            if (obatKlinik.Count > 0 && acak.NextDouble() < 0.7)
            {
                foreach (var o in obatKlinik.OrderBy(_ => acak.Next()).Take(acak.Next(1, 3)))
                    item.Add(new PembayaranItem { Jenis = JenisTagihan.Obat, Nama = o.Nama, Harga = o.Harga, Jumlah = acak.Next(6, 16) });
            }
            decimal Jumlah(string jenis) => item.Where(i => i.Jenis == jenis).Sum(i => i.Harga * i.Jumlah);
            var bpjs = k.Penjamin == "BPJS Kesehatan";
            var total = item.Sum(i => i.Harga * i.Jumlah);
            db.Pembayaran.Add(new Pembayaran
            {
                KunjunganId = k.Id, FacilityId = k.FacilityId, Tanggal = k.Tanggal, Penjamin = k.Penjamin,
                MetodeBayar = bpjs ? k.Penjamin : new[] { "Tunai", "QRIS (simulasi)", "Transfer" }[acak.Next(3)],
                Konsultasi = Jumlah(JenisTagihan.Konsultasi), Lab = Jumlah(JenisTagihan.Lab), Obat = Jumlah(JenisTagihan.Obat),
                TotalLayanan = total, DibayarPasien = bpjs ? 0 : total, DibayarPada = k.DibuatPada.AddMinutes(50), Item = item,
            });
        }
        await db.SaveChangesAsync();
        logger.LogInformation("Data demo: {Jumlah} pembayaran contoh dibuat.", tanpaBayar.Count);
    }

    private static async Task KunjunganLaluAsync(AppDbContext db, int facilityId, DateOnly hariIni, int min, int maks, ILogger logger)
    {
        var awal = hariIni.AddDays(-JumlahHari);
        var sudahAda = (await db.Kunjungan.Where(k => k.FacilityId == facilityId && k.Tanggal >= awal && k.Tanggal < hariIni)
            .Select(k => k.Tanggal).Distinct().ToListAsync()).ToHashSet();
        var poli = await db.Poli.Where(p => p.FacilityId == facilityId && p.Aktif).OrderBy(p => p.Id).ToListAsync();
        var dokter = await db.JadwalPraktik.Where(j => j.FacilityId == facilityId && j.Aktif && j.Dokter!.Aktif)
            .Select(j => new { Id = j.DokterId, j.PoliId }).Distinct().ToListAsync();
        var pasien = await db.Pasien.Where(p => p.FacilityId == facilityId).Select(p => p.Id).ToListAsync();
        if (poli.Count == 0 || dokter.Count == 0 || pasien.Count == 0) return;

        var dibuat = 0;
        for (var tgl = awal; tgl < hariIni; tgl = tgl.AddDays(1))
        {
            if (sudahAda.Contains(tgl)) continue;
            var acak = new Random(facilityId * 100_000 + tgl.DayNumber);
            var jumlah = acak.Next(min, maks + 1);
            if (tgl.DayOfWeek == DayOfWeek.Sunday) jumlah /= 3;
            var nomor = poli.ToDictionary(p => p.Id, _ => 0);

            for (var i = 0; i < jumlah; i++)
            {
                // Poli umum paling ramai
                var p = poli[acak.NextDouble() < 0.55 ? 0 : acak.Next(poli.Count)];
                var dokterPoli = dokter.Where(d => d.PoliId == p.Id).ToList();
                if (dokterPoli.Count == 0) continue;
                nomor[p.Id]++;
                var u = acak.NextDouble();
                var penjamin = u < 0.5 ? "BPJS Kesehatan" : u < 0.88 ? "Umum" : "Asuransi Swasta";
                var nasib = acak.NextDouble();
                var jalur = nasib < 0.05 ? new[] { StatusKunjungan.Registered, StatusKunjungan.Cancelled }
                    : nasib < 0.09 ? new[] { StatusKunjungan.Registered, StatusKunjungan.Waiting, StatusKunjungan.NoShow }
                    : acak.NextDouble() < 0.25
                        ? new[] { StatusKunjungan.Registered, StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation,
                                  StatusKunjungan.SupportingService, StatusKunjungan.InConsultation, StatusKunjungan.Billing, StatusKunjungan.Completed }
                        : new[] { StatusKunjungan.Registered, StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation,
                                  StatusKunjungan.Billing, StatusKunjungan.Completed };
                var jam = tgl.ToDateTime(new TimeOnly(7, 30)).AddMinutes(i * 22 + acak.Next(0, 12));

                db.Kunjungan.Add(new Kunjungan
                {
                    FacilityId = facilityId,
                    PasienId = pasien[acak.Next(pasien.Count)],
                    PoliId = p.Id,
                    DokterId = dokterPoli[acak.Next(dokterPoli.Count)].Id,
                    Tanggal = tgl,
                    NomorUrut = nomor[p.Id],
                    NomorAntrean = $"{p.Prefix}-{nomor[p.Id]:D3}",
                    Penjamin = penjamin,
                    Status = jalur[^1],
                    Keluhan = "Data contoh",
                    DibuatPada = jam,
                    Riwayat = jalur.Select((s, j) => new KunjunganRiwayat { Status = s, Waktu = jam.AddMinutes(j * 9) }).ToList(),
                });
                dibuat++;
            }
            await db.SaveChangesAsync();
        }
        if (dibuat > 0)
            logger.LogInformation("Data demo: {Jumlah} kunjungan riwayat dibuat untuk fasilitas {Fasilitas}.", dibuat, facilityId);
    }

    private static async Task PesananLaluAsync(AppDbContext db, int facilityId, DateOnly hariIni, ILogger logger)
    {
        var awal = hariIni.AddDays(-JumlahHari).ToDateTime(TimeOnly.MinValue);
        var batas = hariIni.ToDateTime(TimeOnly.MinValue);
        var sudahAda = (await db.PesananApotek.Where(p => p.FacilityId == facilityId && p.DibuatPada >= awal && p.DibuatPada < batas)
            .Select(p => p.DibuatPada.Date).Distinct().ToListAsync()).Select(DateOnly.FromDateTime).ToHashSet();
        // Obat keras tidak dipakai di data contoh karena butuh file resep.
        var obat = await db.ObatApotek.Where(o => o.FacilityId == facilityId && o.Aktif && o.Kategori != KategoriObat.Keras).ToListAsync();
        if (obat.Count == 0) return;
        var kodeTerpakai = (await db.PesananApotek.Select(p => p.Kode).ToListAsync()).ToHashSet();

        var dibuat = 0;
        for (var tgl = hariIni.AddDays(-JumlahHari); tgl < hariIni; tgl = tgl.AddDays(1))
        {
            if (sudahAda.Contains(tgl)) continue;
            var acak = new Random(facilityId * 100_000 + tgl.DayNumber);
            var jumlah = acak.Next(3, 10);
            for (var i = 0; i < jumlah; i++)
            {
                var isi = obat.OrderBy(_ => acak.Next()).Take(acak.Next(1, 4))
                    .Select(o => new PesananApotekItem { ObatId = o.Id, NamaObat = o.Nama, Harga = o.Harga, Jumlah = acak.Next(1, 4) })
                    .ToList();
                var subtotal = isi.Sum(x => x.Harga * x.Jumlah);
                var antar = acak.NextDouble() < 0.3;
                var batal = acak.NextDouble() < 0.08;
                string kode;
                do kode = "APT-" + string.Concat(Enumerable.Range(0, 6).Select(_ => "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"[acak.Next(32)]));
                while (!kodeTerpakai.Add(kode));
                var jam = tgl.ToDateTime(new TimeOnly(8, 0)).AddMinutes(acak.Next(0, 12 * 60));
                var jalur = batal
                    ? new[] { StatusPesanan.Baru, StatusPesanan.Dibatalkan }
                    : new[] { StatusPesanan.Baru, StatusPesanan.Diproses, StatusPesanan.SiapDiambil, StatusPesanan.Selesai };

                db.PesananApotek.Add(new PesananApotek
                {
                    FacilityId = facilityId,
                    Kode = kode,
                    NamaPembeli = NamaPembeli[acak.Next(NamaPembeli.Length)],
                    NoHp = $"0812000{acak.Next(10000, 99999)}",
                    Metode = antar ? MetodePesanan.Antar : MetodePesanan.Ambil,
                    Subtotal = subtotal,
                    Ongkir = 0,
                    Total = subtotal,
                    MetodeBayar = antar || acak.NextDouble() < 0.5 ? "QRIS" : "TUNAI",
                    Status = jalur[^1],
                    Catatan = "Data contoh",
                    DibuatPada = jam,
                    Item = isi,
                    Riwayat = jalur.Select((s, j) => new PesananApotekRiwayat { Status = s, Waktu = jam.AddMinutes(j * 15) }).ToList(),
                });
                dibuat++;
            }
            await db.SaveChangesAsync();
        }
        if (dibuat > 0)
            logger.LogInformation("Data demo: {Jumlah} pesanan apotek riwayat dibuat.", dibuat);
    }
}
