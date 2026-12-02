using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;

namespace SimFaskes.Api.Data;

// Data contoh apotek untuk Development:
// - Cabang "Apotek SimFaskes" (kode APOTEK01).
// - Daftar obat dengan harga dan stok CONTOH (ganti dengan data asli dari klien).
// - Akun petugas apotek "apotek" yang bertugas di cabang itu.
// Aman dijalankan berulang: data yang sudah ada tidak dibuat ulang.
public static class ApotekSeeder
{
    public const string KodeApotek = "APOTEK01";

    private record Obat(string Nama, string Kategori, string Satuan, decimal Harga, int Stok, string Deskripsi);

    private static readonly Obat[] DaftarObat =
    [
        new("Paracetamol 500 mg", KategoriObat.Bebas, "strip 10 tablet", 6000, 120, "Meredakan demam dan nyeri ringan seperti sakit kepala dan sakit gigi."),
        new("Antasida Doen tablet kunyah", KategoriObat.Bebas, "strip 10 tablet", 5000, 80, "Meredakan sakit maag, perut kembung, dan rasa panas di ulu hati."),
        new("Oralit 200 ml", KategoriObat.Bebas, "sachet", 2000, 150, "Mengganti cairan tubuh saat diare atau muntah."),
        new("Minyak kayu putih 60 ml", KategoriObat.Bebas, "botol", 24000, 40, "Menghangatkan badan dan meredakan perut kembung."),
        new("Ibuprofen 200 mg", KategoriObat.BebasTerbatas, "strip 10 tablet", 9000, 60, "Meredakan nyeri, demam, dan peradangan ringan. Diminum sesudah makan."),
        new("Klorfeniramin maleat (CTM) 4 mg", KategoriObat.BebasTerbatas, "strip 10 tablet", 3500, 90, "Meredakan gejala alergi seperti bersin dan gatal. Dapat menyebabkan kantuk."),
        new("Sirup obat batuk Dekstrometorfan 60 ml", KategoriObat.BebasTerbatas, "botol", 15000, 35, "Meredakan batuk kering yang tidak berdahak."),
        new("Amoksisilin 500 mg", KategoriObat.Keras, "strip 10 kapsul", 12000, 50, "Antibiotik untuk infeksi bakteri. Wajib dengan resep dokter dan diminum sampai habis."),
        new("Asam mefenamat 500 mg", KategoriObat.Keras, "strip 10 tablet", 8000, 45, "Pereda nyeri sedang seperti nyeri haid dan sakit gigi. Wajib dengan resep dokter."),
        new("Amlodipin 5 mg", KategoriObat.Keras, "strip 10 tablet", 10000, 70, "Obat tekanan darah tinggi. Wajib dengan resep dokter."),
        new("Metformin 500 mg", KategoriObat.Keras, "strip 10 tablet", 9000, 70, "Obat diabetes tipe 2. Wajib dengan resep dokter."),
        new("Omeprazol 20 mg", KategoriObat.Keras, "strip 10 kapsul", 15000, 40, "Menurunkan asam lambung. Wajib dengan resep dokter."),
        new("Vitamin C 500 mg", KategoriObat.Vitamin, "strip 10 tablet", 10000, 100, "Membantu menjaga daya tahan tubuh."),
        new("Vitamin B kompleks", KategoriObat.Vitamin, "botol 50 tablet", 18000, 30, "Membantu memenuhi kebutuhan vitamin B harian."),
        new("Minyak ikan omega-3", KategoriObat.Vitamin, "botol 30 kapsul", 65000, 20, "Suplemen asam lemak omega-3."),
        new("Masker medis 3 lapis", KategoriObat.AlatKesehatan, "kotak 50 lembar", 30000, 60, "Masker sekali pakai untuk perlindungan sehari-hari."),
        new("Termometer digital", KategoriObat.AlatKesehatan, "buah", 35000, 15, "Mengukur suhu tubuh lewat ketiak atau mulut dalam sekitar 1 menit."),
        new("Kasa steril 16 x 16 cm", KategoriObat.AlatKesehatan, "kotak 10 lembar", 12000, 40, "Untuk menutup dan membersihkan luka."),
        new("Plester luka", KategoriObat.AlatKesehatan, "kotak 10 lembar", 8000, 50, "Plester untuk luka kecil dan lecet."),
        // Narkotika & psikotropika CONTOH: hanya dijual di kasir dengan resep, tidak tampil di toko online, tercatat di buku register.
        new("Kodein 10 mg", KategoriObat.Narkotika, "tablet", 2500, 60, "Narkotika golongan III untuk batuk berat. Wajib resep asli dokter, dicatat di register."),
        new("Diazepam 5 mg", KategoriObat.Psikotropika, "tablet", 800, 100, "Psikotropika golongan IV (penenang). Wajib resep dokter, dicatat di register."),
        new("Alprazolam 0,5 mg", KategoriObat.Psikotropika, "tablet", 1500, 50, "Psikotropika golongan IV (anti cemas). Wajib resep dokter, dicatat di register."),
    ];

    /// <summary>Buat cabang apotek bila belum ada, kembalikan Id-nya.</summary>
    public static async Task<int> SiapkanCabangAsync(AppDbContext db)
    {
        var apotek = await db.Facility.FirstOrDefaultAsync(f => f.Kode == KodeApotek);
        if (apotek is null)
        {
            apotek = new Facility { Kode = KodeApotek, Nama = "Apotek SimFaskes", Alamat = "Jl. Raya Bogor KM 27 No. 3, Ciracas, Jakarta Timur" };
            db.Facility.Add(apotek);
            await db.SaveChangesAsync();
        }
        return apotek.Id;
    }

    public static async Task SeedAsync(AppDbContext db, UserManager<AppUser> users, string password, ILogger logger)
    {
        var idApotek = await SiapkanCabangAsync(db);
        var apotek = await db.Facility.FirstAsync(f => f.Id == idApotek);

        // Obat contoh hanya bila apotek belum punya obat sama sekali; setelah itu master obat datang dari pusat (sinkron).
        var sudahAda = await db.ObatApotek.AnyAsync(o => o.FacilityId == apotek.Id) ? DaftarObat.Select(o => o.Nama).ToList() : [];
        foreach (var o in DaftarObat.Where(o => !sudahAda.Contains(o.Nama)))
        {
            db.ObatApotek.Add(new ObatApotek
            {
                FacilityId = apotek.Id, Nama = o.Nama, Kategori = o.Kategori, Satuan = o.Satuan,
                Harga = o.Harga, Stok = o.Stok, Deskripsi = o.Deskripsi,
            });
        }
        await db.SaveChangesAsync();

        // Buku register: setiap narkotika/psikotropika yang belum punya catatan dibuka dengan saldo awal = stok sekarang.
        var terkendali = await db.ObatApotek.Where(o => o.FacilityId == apotek.Id
            && (o.Kategori == KategoriObat.Narkotika || o.Kategori == KategoriObat.Psikotropika)
            && !db.RegisterNarkotika.Any(r => r.ObatApotekId == o.Id)).ToListAsync();
        foreach (var o in terkendali)
            db.RegisterNarkotika.Add(new RegisterNarkotika
            {
                FacilityId = apotek.Id, ObatApotekId = o.Id, Jenis = JenisRegister.SaldoAwal, Jumlah = o.Stok, Saldo = o.Stok,
                Keterangan = "Saldo awal register", OlehNama = "Sistem",
            });
        await db.SaveChangesAsync();

        if (await users.FindByNameAsync("apotek") is null)
        {
            var user = new AppUser { UserName = "apotek", NamaLengkap = "Petugas Apotek", FacilityId = apotek.Id };
            var hasil = await users.CreateAsync(user, password);
            if (hasil.Succeeded) await users.AddToRoleAsync(user, Roles.Apotek);
            else logger.LogError("Gagal bikin user apotek: {Errors}", string.Join("; ", hasil.Errors.Select(e => e.Description)));
        }
    }
}
