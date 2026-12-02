using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Data;

// Data simulasi untuk demo:
// - Cabang kedua "Klinik Pratama" beserta poli dan dokternya (Klinik Utama sudah ada dari migration).
// - Pasien contoh untuk tiap cabang.
// - Kunjungan HARI INI dengan status beragam di tiap cabang, supaya antrean, layar, dan dashboard terisi.
//
// - Hanya jalan di Development (dipanggil dari DbSeeder).
// - Kunjungan hanya dibuat untuk cabang yang hari ini belum punya kunjungan sama sekali, jadi tidak menumpuk.
// - Kunjungan dibuat lewat KunjunganService, jadi nomor antrean dan aturan status sama
//   persis dengan pendaftaran sungguhan.
// - Matikan dengan menambahkan "DemoKunjungan": false di bagian "Seed" pada appsettings.Development.json.
public static class DemoSeeder
{
    public const string KodeKlinikUtama = "KLINIK01";
    public const string KodeKlinikPratama = "KLINIK02";

    private record DataPasien(string Nama, string Nik, string Lahir, string Hp, string? Alergi);

    /// <summary>Satu kunjungan contoh. DokterKe = urutan dokter di poli itu (0 = dokter pertama).</summary>
    private record Kunjungan(string Poli, int DokterKe, string StatusAkhir, string Penjamin, string Keluhan);

    private static readonly DataPasien[] PasienUtama =
    [
        new("Andi Wijaya", "3174010507880007", "1988-07-05", "081234500127", null),
        new("Rina Marlina", "3174015902950008", "1995-02-19", "081234500128", "Amoksisilin"),
        new("Hendra Gunawan", "3174011110700009", "1970-10-11", "081234500129", null),
        new("Putri Ayu Lestari", "3174016306030010", "2003-06-23", "081234500130", null),
        new("Bambang Sutrisno", "3174012404650011", "1965-04-24", "081234500131", null),
        new("Lina Kartika", "3174014701930012", "1993-01-07", "081234500132", null),
        new("Fajar Nugroho", "3174011608990013", "1999-08-16", "081234500133", "Debu"),
        new("Maya Sari", "3174015211870014", "1987-11-12", "081234500134", null),
        new("Yusuf Ramadhan", "3174010312150015", "2015-12-03", "081234500135", null),
        new("Indah Permata", "3174016509910016", "1991-09-25", "081234500136", null),
        new("Dedi Kurniawan", "3174012803820017", "1982-03-28", "081234500137", null),
        new("Aisyah Zahra", "3174014405190018", "2019-05-04", "081234500138", null),
        new("Rudi Hartono", "3174011702780019", "1978-02-17", "081234500139", null),
        new("Wulan Sari", "3174016010960020", "1996-10-20", "081234500140", null),
    ];

    private static readonly DataPasien[] PasienPratama =
    [
        new("Slamet Riyadi", "3276011204720001", "1972-04-12", "081234500201", null),
        new("Sri Wahyuni", "3276015808800002", "1980-08-18", "081234500202", "Sulfa"),
        new("Eko Prasetyo", "3276010101900003", "1990-01-01", "081234500203", null),
        new("Ratna Dewi", "3276016302850004", "1985-02-23", "081234500204", null),
        new("Joko Susilo", "3276011509680005", "1968-09-15", "081234500205", null),
        new("Fitri Handayani", "3276014711970006", "1997-11-07", "081234500206", null),
        new("Agung Saputra", "3276012006010007", "2001-06-20", "081234500207", null),
        new("Nur Aini", "3276015503930008", "1993-03-15", "081234500208", null),
    ];

    // Urutan = urutan datang. Yang datang lebih awal sudah lebih jauh prosesnya.
    private static readonly Kunjungan[] SkenarioUtama =
    [
        new("UMUM", 0, StatusKunjungan.Completed, "BPJS Kesehatan", "Demam dan batuk sejak 3 hari"),
        new("GIGI", 0, StatusKunjungan.Completed, "Umum", "Sakit gigi geraham kanan bawah"),
        new("UMUM", 1, StatusKunjungan.Completed, "Umum", "Kontrol tekanan darah"),
        new("KIA", 0, StatusKunjungan.Completed, "BPJS Kesehatan", "Kontrol kehamilan trimester 2"),
        new("UMUM", 0, StatusKunjungan.Completed, "Asuransi Swasta", "Surat keterangan sehat"),
        new("GIGI", 0, StatusKunjungan.Completed, "Umum", "Pembersihan karang gigi"),
        new("UMUM", 1, StatusKunjungan.Billing, "BPJS Kesehatan", "Nyeri tenggorokan dan pilek"),
        new("KIA", 1, StatusKunjungan.Billing, "Umum", "Imunisasi anak usia 9 bulan"),
        new("GIGI", 1, StatusKunjungan.Billing, "Asuransi Swasta", "Tambal gigi berlubang"),
        new("UMUM", 0, StatusKunjungan.SupportingService, "Umum", "Lemas dan sering haus, cek gula darah"),
        new("GIGI", 0, StatusKunjungan.InConsultation, "BPJS Kesehatan", "Gusi bengkak dan berdarah"),
        new("UMUM", 1, StatusKunjungan.InConsultation, "Umum", "Sakit perut bagian atas"),
        new("KIA", 1, StatusKunjungan.Triage, "BPJS Kesehatan", "Anak demam sejak semalam"),
        new("UMUM", 0, StatusKunjungan.Triage, "Asuransi Swasta", "Pusing dan mual"),
        new("GIGI", 1, StatusKunjungan.Waiting, "Umum", "Gigi terasa ngilu"),
        new("UMUM", 1, StatusKunjungan.Waiting, "BPJS Kesehatan", "Gatal-gatal di kulit"),
        new("KIA", 0, StatusKunjungan.Waiting, "Umum", "Konsultasi program KB"),
        new("UMUM", 0, StatusKunjungan.Waiting, "Umum", "Nyeri sendi lutut"),
        new("KIA", 1, StatusKunjungan.Cancelled, "Umum", "Kontrol tumbuh kembang"),
        new("UMUM", 1, StatusKunjungan.Registered, "BPJS Kesehatan", "Diare sejak kemarin"),
    ];

    private static readonly Kunjungan[] SkenarioPratama =
    [
        new("UMUM", 0, StatusKunjungan.Completed, "BPJS Kesehatan", "Kontrol gula darah"),
        new("GIGI", 0, StatusKunjungan.Completed, "Umum", "Sakit gigi berlubang"),
        new("UMUM", 1, StatusKunjungan.Completed, "Umum", "Batuk pilek"),
        new("KIA", 0, StatusKunjungan.Completed, "BPJS Kesehatan", "Imunisasi bayi 4 bulan"),
        new("UMUM", 0, StatusKunjungan.Completed, "BPJS Kesehatan", "Kontrol tekanan darah"),
        new("UMUM", 1, StatusKunjungan.Billing, "Umum", "Sakit kepala"),
        new("GIGI", 0, StatusKunjungan.InConsultation, "BPJS Kesehatan", "Gusi bengkak"),
        new("UMUM", 0, StatusKunjungan.InConsultation, "BPJS Kesehatan", "Nyeri ulu hati"),
        new("KIA", 0, StatusKunjungan.Triage, "Umum", "Kontrol kehamilan bulan ke-7"),
        new("UMUM", 1, StatusKunjungan.Waiting, "Umum", "Surat keterangan sehat"),
        new("GIGI", 0, StatusKunjungan.Waiting, "Umum", "Pembersihan karang gigi"),
        new("UMUM", 0, StatusKunjungan.Waiting, "BPJS Kesehatan", "Cek asam urat"),
        new("KIA", 0, StatusKunjungan.Waiting, "BPJS Kesehatan", "Timbang dan cek tumbuh kembang anak"),
        new("UMUM", 1, StatusKunjungan.Registered, "Umum", "Demam sejak kemarin"),
    ];

    // Status yang harus dilewati dari REGISTERED sampai status akhir.
    private static string[] JalurMenuju(string statusAkhir) => statusAkhir switch
    {
        StatusKunjungan.Cancelled => [StatusKunjungan.Cancelled],
        StatusKunjungan.Waiting => [StatusKunjungan.Waiting],
        StatusKunjungan.Triage => [StatusKunjungan.Waiting, StatusKunjungan.Triage],
        StatusKunjungan.InConsultation =>
            [StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation],
        StatusKunjungan.SupportingService =>
            [StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation, StatusKunjungan.SupportingService],
        StatusKunjungan.Billing =>
            [StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation, StatusKunjungan.Billing],
        StatusKunjungan.Completed =>
            [StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation, StatusKunjungan.Billing, StatusKunjungan.Completed],
        _ => [],
    };

    public static async Task SeedAsync(AppDbContext db, UserManager<AppUser> users, ILogger logger)
    {
        // Satu akun test per role, dicatat sebagai petugas yang memindahkan status.
        var userPerRole = new Dictionary<string, string>();
        foreach (var role in Roles.All)
        {
            var user = (await users.GetUsersInRoleAsync(role)).FirstOrDefault();
            if (user is not null) userPerRole[role] = user.Id;
        }
        if (!userPerRole.ContainsKey(Roles.Pendaftaran))
        {
            logger.LogWarning("Akun Pendaftaran belum ada, data demo kunjungan tidak dibuat.");
            return;
        }

        // Di server lokal hanya cabang outlet itu sendiri yang diisi data contoh.
        if (Outlet.OutletAktif.Seed(KodeKlinikUtama))
        {
            var idUtama = await db.Facility.Where(f => f.Kode == KodeKlinikUtama).Select(f => f.Id).FirstAsync();
            await TambahPasienAsync(db, idUtama, PasienUtama);
            await IsiAntreanAsync(db, idUtama, SkenarioUtama, userPerRole, logger);
        }
        if (Outlet.OutletAktif.Seed(KodeKlinikPratama))
        {
            var idPratama = await SiapkanKlinikPratamaAsync(db);
            await TambahPasienAsync(db, idPratama, PasienPratama);
            await IsiAntreanAsync(db, idPratama, SkenarioPratama, userPerRole, logger);
        }

        // Master obat dan lab untuk setiap klinik, lalu riwayat 13 hari ke belakang beserta pembayarannya
        // untuk grafik laporan owner (lihat MasterPelayananSeeder.cs dan RiwayatDemoSeeder.cs).
        await MasterPelayananSeeder.SeedAsync(db);
        await RiwayatDemoSeeder.SeedAsync(db, logger);
    }

    // Cabang kedua beserta poli dan dokternya. Klinik Pratama melayani rawat jalan (tanpa rawat inap)
    // dan pelayanan dasar: dokter umum, dokter gigi, dan KIA, tanpa dokter spesialis.
    // Aman dijalankan berulang: yang sudah ada tidak dibuat lagi.
    private static readonly (string Kode, string Nama, string Prefix, decimal Tarif, string Deskripsi)[] PoliPratama =
    [
        ("UMUM", "Poli Umum", "A", 60000m, "Pemeriksaan keluhan sehari-hari, kontrol penyakit kronis, dan surat keterangan sehat."),
        ("GIGI", "Poli Gigi", "B", 100000m, "Pemeriksaan gigi, penambalan, pembersihan karang, dan cabut gigi."),
        ("KIA", "Poli KIA", "C", 75000m, "Pemeriksaan ibu hamil, imunisasi, dan pemantauan tumbuh kembang anak."),
    ];

    private static readonly (string Poli, string Nama, string Str, string Spesialisasi, string Hari, string Jam)[] DokterPratama =
    [
        ("UMUM", "dr. Fikri Ramadhan", "STR-DEMO-0101", "Dokter Umum", "1,2,3,4,5,6", "08.00,08.30,09.00,09.30,10.00,10.30,11.00,11.30"),
        ("UMUM", "dr. Anisa Putri", "STR-DEMO-0102", "Dokter Umum", "0,1,2,3,4,5,6", "13.00,13.30,14.00,14.30,15.00,15.30,16.00,16.30"),
        ("GIGI", "drg. Hana Pertiwi", "STR-DEMO-0103", "Dokter Gigi", "1,2,3,4,5,6", "09.00,09.45,10.30,11.15,13.00,13.45,14.30"),
        ("KIA", "dr. Laras Wulandari", "STR-DEMO-0104", "Dokter Umum (KIA)", "1,2,3,4,5", "08.00,08.30,09.00,09.30,10.00,10.30,11.00"),
    ];

    public static async Task<int> SiapkanKlinikPratamaAsync(AppDbContext db)
    {
        var cabang = await db.Facility.FirstOrDefaultAsync(f => f.Kode == KodeKlinikPratama);
        if (cabang is null)
        {
            cabang = new Facility { Kode = KodeKlinikPratama, Nama = "Klinik Pratama", Alamat = "Jl. Raya Bogor KM 31 No. 7, Cimanggis, Depok" };
            db.Facility.Add(cabang);
            await db.SaveChangesAsync();
        }

        foreach (var p in PoliPratama)
        {
            if (await db.Poli.AnyAsync(x => x.FacilityId == cabang.Id && x.Kode == p.Kode)) continue;
            db.Poli.Add(new Poli { FacilityId = cabang.Id, Kode = p.Kode, Nama = p.Nama, Prefix = p.Prefix, Tarif = p.Tarif, Deskripsi = p.Deskripsi });
        }
        await db.SaveChangesAsync();

        var poliId = await db.Poli.Where(x => x.FacilityId == cabang.Id).ToDictionaryAsync(x => x.Kode, x => x.Id);
        foreach (var d in DokterPratama)
        {
            if (await db.Dokter.AnyAsync(x => x.FacilityId == cabang.Id && x.NomorStr == d.Str)) continue;
            var (mulai, selesai, lama) = SlotJam.Ringkas(d.Jam);
            db.Dokter.Add(new Dokter
            {
                FacilityId = cabang.Id, Nama = d.Nama, NomorStr = d.Str, Spesialisasi = d.Spesialisasi,
                Jadwal = [new JadwalPraktik { FacilityId = cabang.Id, PoliId = poliId[d.Poli], Hari = d.Hari, Slot = d.Jam, JamMulai = mulai, JamSelesai = selesai, LamaSlotMenit = lama }],
            });
        }
        await db.SaveChangesAsync();
        return cabang.Id;
    }

    // Kunjungan hari ini untuk satu cabang. Poli yang hari ini sudah punya kunjungan dilewati,
    // jadi poli baru tetap mendapat data contoh tanpa menumpuk di poli lama.
    private static async Task IsiAntreanAsync(
        AppDbContext db, int facilityId, Kunjungan[] skenario, Dictionary<string, string> userPerRole, ILogger logger)
    {
        var hariIni = KunjunganService.HariIni;
        var poliSudahAda = (await db.Kunjungan.Where(k => k.FacilityId == facilityId && k.Tanggal == hariIni)
            .Select(k => k.PoliId).Distinct().ToListAsync()).ToHashSet();

        var poliId = await db.Poli.Where(p => p.FacilityId == facilityId && p.Aktif)
            .ToDictionaryAsync(p => p.Kode, p => p.Id);
        var dokterPerPoli = (await db.JadwalPraktik.Where(j => j.FacilityId == facilityId && j.Aktif && j.Dokter!.Aktif)
                .OrderBy(j => j.DokterId).Select(j => new { Id = j.DokterId, j.PoliId }).ToListAsync())
            .GroupBy(d => d.PoliId)
            .ToDictionary(g => g.Key, g => g.Select(d => d.Id).Distinct().ToList());
        var pasienId = await db.Pasien.Where(p => p.FacilityId == facilityId)
            .OrderBy(p => p.Id).Select(p => p.Id).ToListAsync();
        if (pasienId.Count == 0) return;

        var service = new KunjunganService(db);
        var sekarang = DateTime.Now;
        var mulai = sekarang.AddMinutes(-skenario.Length * 9);
        var dibuat = 0;

        for (var i = 0; i < skenario.Length; i++)
        {
            var s = skenario[i];
            if (!poliId.TryGetValue(s.Poli, out var idPoli) || poliSudahAda.Contains(idPoli)
                || !dokterPerPoli.TryGetValue(idPoli, out var dokter)) continue;
            var dokterId = dokter[s.DokterKe % dokter.Count];

            var kunjungan = await service.BuatAsync(new DataKunjunganBaru(
                facilityId, pasienId[i % pasienId.Count], idPoli, dokterId, s.Penjamin, s.Keluhan,
                hariIni, JamJanji: null, MetodeBayar: null, OlehUserId: userPerRole[Roles.Pendaftaran]));

            var statusSekarang = StatusKunjungan.Registered;
            foreach (var statusBaru in JalurMenuju(s.StatusAkhir))
            {
                var role = StatusKunjungan.RoleYangBoleh(statusSekarang, statusBaru)!
                    .First(userPerRole.ContainsKey);
                await service.PindahStatusAsync(facilityId, kunjungan.Id, statusBaru, [role], userPerRole[role]);
                statusSekarang = statusBaru;
            }

            // Mundurkan jam supaya terlihat datang bergantian: tiap pasien selang 9 menit,
            // tiap perpindahan status selang 6 menit, dan tidak pernah melewati jam sekarang.
            var jamDatang = mulai.AddMinutes(i * 9);
            await db.Kunjungan.Where(k => k.Id == kunjungan.Id)
                .ExecuteUpdateAsync(x => x.SetProperty(k => k.DibuatPada, jamDatang));
            var riwayat = await db.KunjunganRiwayat.Where(r => r.KunjunganId == kunjungan.Id)
                .OrderBy(r => r.Id).ToListAsync();
            for (var j = 0; j < riwayat.Count; j++)
            {
                var waktu = jamDatang.AddMinutes(j * 6);
                riwayat[j].Waktu = waktu < sekarang ? waktu : sekarang;
            }
            await db.SaveChangesAsync();
            dibuat++;
        }

        if (dibuat > 0)
            logger.LogInformation("Data demo: {Jumlah} kunjungan hari ini dibuat untuk fasilitas {Fasilitas}.", dibuat, facilityId);
    }

    // Nomor RM mengikuti cara PasienController: diambil dari Id supaya tidak kembar.
    private static async Task TambahPasienAsync(AppDbContext db, int facilityId, DataPasien[] daftar)
    {
        foreach (var p in daftar)
        {
            if (await db.Pasien.AnyAsync(x => x.FacilityId == facilityId && x.Nik == p.Nik)) continue;

            var pasien = new Pasien
            {
                FacilityId = facilityId,
                NoRm = "TMP-" + Guid.NewGuid().ToString("N")[..12],
                Nama = p.Nama,
                Nik = p.Nik,
                TanggalLahir = DateOnly.Parse(p.Lahir),
                NoHp = p.Hp,
                Alergi = p.Alergi,
            };
            db.Pasien.Add(pasien);
            await db.SaveChangesAsync();
            pasien.NoRm = $"RM-{pasien.Id:D6}";
            await db.SaveChangesAsync();
        }
    }
}
