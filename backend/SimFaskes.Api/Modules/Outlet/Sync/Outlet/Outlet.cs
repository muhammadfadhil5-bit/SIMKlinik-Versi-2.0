namespace SimFaskes.Api.Outlet;

// Mode server lokal (lihat ERP Klinik Multi-Cabang): satu kode SimFaskes dijalankan sebagai server lokal
// untuk satu outlet (Klinik Utama, Klinik Pratama, atau Apotek), masing-masing dengan database sendiri,
// dan mengirim transaksi ke server cloud ERP (owner) lewat /api/sync/status dan /api/sync/push.
//
// Bila bagian "Outlet" tidak diisi, aplikasi berjalan seperti sebelumnya: semua cabang di satu server
// ("mode gabungan", port 5052), tanpa sinkronisasi.

public class OutletOptions
{
    /// <summary>Kode fasilitas outlet ini di database SimFaskes: KLINIK01, KLINIK02, atau APOTEK01.</summary>
    public string? Kode { get; set; }
    /// <summary>Id outlet di cloud ERP: klinikutama, klinikpratama, atau apotek.</summary>
    public string? ErpId { get; set; }
    /// <summary>Nama outlet di cloud ERP, misalnya "Klinik Utama".</summary>
    public string? ErpNama { get; set; }
    /// <summary>Alamat API cloud ERP, misalnya http://localhost:5180/api.</summary>
    public string? CloudUrl { get; set; }
    /// <summary>
    /// Token sinkron cabang dari Super Admin pusat (menu Outlet → Token sinkron). Dikirim sebagai header X-Outlet-Token
    /// untuk WebSocket dan endpoint /sync. Isi lewat variabel lingkungan Outlet__SyncToken, jangan di-commit.
    /// </summary>
    public string? SyncToken { get; set; }
    /// <summary>Jeda pengiriman ke cloud (detik).</summary>
    public int JedaSinkronDetik { get; set; } = 8;
    /// <summary>Jeda polling data master ke cloud (GET /sync/pull), dalam detik. Cadangan bila WebSocket putus.</summary>
    public int JedaTarikDetik { get; set; } = 15;
    /// <summary>
    /// Password bawaan LAMA untuk akun dari HR. Akun baru dari HR sekarang dibuat tanpa password (Admin cabang yang membuatkan);
    /// nilai ini hanya dipakai untuk mencabut password bawaan pada akun lama yang belum pernah dipakai.
    /// </summary>
    public string PasswordAwalAkunCloud { get; set; } = "123456";
    /// <summary>Folder hasil build frontend yang disajikan server ini (index.html). Kosong = tidak menyajikan web.</summary>
    public string? WebRoot { get; set; }

    /// <summary>
    /// Mode portal pusat (port 4200): menyajikan landing utama dan halaman cabang, lalu meneruskan setiap permintaan
    /// /api ke server outlet pemilik datanya (dipilih dari ?fasilitas=). Tidak memakai database.
    /// </summary>
    public bool Portal { get; set; }
    /// <summary>Alamat server outlet per kode fasilitas, misalnya KLINIK01 = http://localhost:5181.</summary>
    public Dictionary<string, string> Tujuan { get; set; } = [];
    /// <summary>Alamat portal pasien (publik), dipakai untuk kode QR di tiket antrean agar pasien bisa memantau dari HP.</summary>
    public string? PortalUrl { get; set; }
    /// <summary>Alamat panel cloud ERP untuk owner (ditampilkan di halaman masuk portal).</summary>
    public string? CloudWeb { get; set; }
}

/// <summary>Akses statis ke pengaturan outlet (dipakai seeder yang berjalan sebelum DI siap).</summary>
public static class OutletAktif
{
    public static OutletOptions Opsi { get; set; } = new();

    /// <summary>true = mode lama: semua cabang di satu server.</summary>
    public static bool Gabungan => string.IsNullOrWhiteSpace(Opsi.Kode) && !Opsi.Portal;

    public static bool Portal => Opsi.Portal;

    public static bool Apotek => Opsi.Kode == Data.ApotekSeeder.KodeApotek;

    /// <summary>Apakah data contoh untuk cabang ini perlu dibuat di server ini.</summary>
    public static bool Seed(string kodeFasilitas) => Gabungan || Opsi.Kode == kodeFasilitas;
}
