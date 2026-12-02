using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

// BELUM DIPAKAI (sementara pembeli memesan ojol sendiri, lihat DECISIONS D-015).
// Pengaturan ongkir antar obat. Diisi dari appsettings bagian "Apotek:Ongkir".
// Rumusnya meniru tarif ojol: harga dasar untuk beberapa km pertama, lalu tambahan per km.
// Jarak diambil dari daftar kecamatan (perkiraan jarak dari apotek), karena belum tersambung
// ke aplikasi ojol. Kalau nanti tersambung, cukup ganti HitungOngkir dengan tarif dari ojol.
public class OngkirOptions
{
    public decimal TarifDasar { get; set; } = 10000;
    public decimal JarakDasarKm { get; set; } = 4;
    public decimal PerKm { get; set; } = 2500;
    public List<ZonaAntar> Zona { get; set; } = [];
}

public class ZonaAntar
{
    public string Kecamatan { get; set; } = "";
    public decimal JarakKm { get; set; }
}

public class ApotekService(AppDbContext db, Microsoft.Extensions.Options.IOptions<OngkirOptions> ongkir, IWebHostEnvironment env, IConfiguration config)
{
    public const long BatasUkuranResep = 5 * 1024 * 1024;
    private static readonly string[] EkstensiResep = [".jpg", ".jpeg", ".png", ".pdf"];

    public OngkirOptions Ongkir => ongkir.Value;

    /// <summary>Ongkir untuk jarak tertentu, dibulatkan ke atas per km dan per Rp500 seperti aplikasi ojol.</summary>
    public decimal HitungOngkir(decimal jarakKm)
    {
        var o = ongkir.Value;
        var kmTambahan = Math.Max(0, Math.Ceiling(jarakKm - o.JarakDasarKm));
        var total = o.TarifDasar + kmTambahan * o.PerKm;
        return Math.Ceiling(total / 500) * 500;
    }

    public ZonaAntar? CariZona(string? kecamatan) =>
        ongkir.Value.Zona.FirstOrDefault(z => string.Equals(z.Kecamatan, kecamatan?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Folder penyimpanan resep. Sengaja di luar wwwroot supaya tidak bisa dibuka publik.</summary>
    public string FolderResep => Path.Combine(env.ContentRootPath, config["Apotek:FolderResep"] ?? "App_Data/resep");

    /// <summary>Cek file resep: ukuran, ekstensi, dan isi awal file (bukan hanya nama file).</summary>
    public static string? CekResep(IFormFile file)
    {
        if (file.Length == 0) return "File resep kosong.";
        if (file.Length > BatasUkuranResep) return "Ukuran file resep maksimal 5 MB.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!EkstensiResep.Contains(ext)) return "Resep harus berupa foto JPG/PNG atau file PDF.";

        Span<byte> awal = stackalloc byte[4];
        using var s = file.OpenReadStream();
        if (s.Read(awal) < 4) return "File resep tidak bisa dibaca.";
        var cocok = ext switch
        {
            ".jpg" or ".jpeg" => awal[0] == 0xFF && awal[1] == 0xD8,
            ".png" => awal[0] == 0x89 && awal[1] == 0x50 && awal[2] == 0x4E && awal[3] == 0x47,
            ".pdf" => awal[0] == 0x25 && awal[1] == 0x50 && awal[2] == 0x44 && awal[3] == 0x46, // %PDF
            _ => false,
        };
        return cocok ? null : "Isi file tidak sesuai dengan jenisnya. Unggah foto atau PDF resep yang asli.";
    }

    /// <summary>Simpan resep dengan nama acak. Mengembalikan nama file yang dicatat di pesanan.</summary>
    public async Task<string> SimpanResepAsync(IFormFile file)
    {
        Directory.CreateDirectory(FolderResep);
        var nama = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        await using var tujuan = File.Create(Path.Combine(FolderResep, nama));
        await file.CopyToAsync(tujuan);
        return nama;
    }

    /// <summary>Kode lacak pendek tanpa huruf yang mirip (0/O, 1/I), misalnya APT-7K3Q9M.</summary>
    public async Task<string> BuatKodeAsync()
    {
        const string huruf = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
        while (true)
        {
            var kode = "APT-" + string.Concat(Enumerable.Range(0, 6).Select(_ => huruf[RandomNumberGenerator.GetInt32(huruf.Length)]));
            if (!await db.PesananApotek.AnyAsync(p => p.Kode == kode)) return kode;
        }
    }

    /// <summary>Pindah status pesanan sesuai aturan, sekalian kembalikan stok kalau ditolak atau dibatalkan.</summary>
    public async Task<string?> PindahStatusAsync(PesananApotek pesanan, string ke, string userId, string? catatan)
    {
        if (!StatusPesanan.Boleh(pesanan.Status, ke))
            return $"Pesanan berstatus {pesanan.Status} tidak bisa diubah ke {ke}.";
        if (ke == StatusPesanan.Dikirim && pesanan.Metode != MetodePesanan.Antar)
            return "Pesanan ini diambil sendiri, pilih status Siap diambil.";
        if (ke == StatusPesanan.Ditolak && string.IsNullOrWhiteSpace(catatan))
            return "Tulis alasan penolakan supaya pembeli tahu apa yang harus dilakukan.";

        await using var tx = await db.Database.BeginTransactionAsync();
        if (StatusPesanan.KembalikanStok.Contains(ke))
        {
            foreach (var item in pesanan.Item)
            {
                await db.ObatApotek.Where(o => o.Id == item.ObatId)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + item.Jumlah));
                // Kembalikan ke batch asal (dicatat saat dipesan), supaya kedaluwarsanya tetap benar.
                foreach (var bagian in (item.NoBatch ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = bagian.Split('×');
                    if (p.Length == 2 && int.TryParse(p[1], out var n) && p[0] != "tanpa batch")
                        await StokBatchService.TambahAsync(db, pesanan.FacilityId, null, item.ObatId, p[0], null, n, "KEMBALI");
                }
                db.MutasiStok.Add(new MutasiStok
                {
                    FacilityId = pesanan.FacilityId, ObatApotekId = item.ObatId, Jenis = JenisMutasi.KembaliBatal, Jumlah = item.Jumlah, NoBatch = item.NoBatch,
                    StokSesudah = await db.ObatApotek.Where(o => o.Id == item.ObatId).Select(o => o.Stok).FirstAsync(),
                    Keterangan = $"Pesanan {pesanan.Kode} {ke.ToLowerInvariant()}", OlehUserId = userId,
                });
            }
        }
        pesanan.Status = ke;
        if (!string.IsNullOrWhiteSpace(catatan)) pesanan.CatatanApoteker = catatan.Trim();
        pesanan.Riwayat.Add(new PesananApotekRiwayat { Status = ke, OlehUserId = userId });
        if (ke == StatusPesanan.Selesai)
            Outlet.Kiriman.Catat(db, Outlet.Kiriman.Penjualan,
                $"Penjualan {pesanan.Kode} ({(pesanan.Metode == MetodePesanan.Antar ? "dijemput ojol" : "ambil sendiri")}, {pesanan.MetodeBayar})", pesanan.Total);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    /// <summary>Samakan format nomor HP: buang spasi/tanda, ubah awalan 62 jadi 0.</summary>
    public static string RapikanHp(string? hp)
    {
        var angka = new string((hp ?? "").Where(char.IsDigit).ToArray());
        return angka.StartsWith("62") ? "0" + angka[2..] : angka;
    }
}
