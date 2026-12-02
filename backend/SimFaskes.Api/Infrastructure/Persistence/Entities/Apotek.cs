using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Obat yang dijual di satu apotek. Terpisah dari farmasi klinik karena apotek adalah unit usaha sendiri.
public class ObatApotek
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    /// <summary>Kode obat di master pusat (KFA). Nama, golongan, satuan, harga mengikuti pusat; apotek hanya mengelola stok dan tampil di katalog.</summary>
    public string? KodePusat { get; set; }

    public string Nama { get; set; } = "";
    public string Kategori { get; set; } = KategoriObat.Bebas;
    /// <summary>Kategori obat di master pusat (dipakai aturan promo).</summary>
    public string? KategoriPusat { get; set; }
    /// <summary>Batas stok minimum di cabang ini (0 = tidak diawasi).</summary>
    public int StokMinimum { get; set; }
    public string Satuan { get; set; } = "";
    public decimal Harga { get; set; }
    public int Stok { get; set; }
    public string? Deskripsi { get; set; }
    public bool Aktif { get; set; } = true;

    /// <summary>Obat keras, narkotika, dan psikotropika wajib disertai resep dokter.</summary>
    public bool PerluResep => Kategori is KategoriObat.Keras or KategoriObat.Narkotika or KategoriObat.Psikotropika;

    /// <summary>Narkotika/psikotropika: tidak dijual online, setiap mutasinya wajib dicatat di buku register.</summary>
    public bool Terkendali => KategoriObat.IsTerkendali(Kategori);
}

public static class KategoriObat
{
    public const string Bebas = "BEBAS";                  // logo lingkaran hijau
    public const string BebasTerbatas = "BEBAS_TERBATAS"; // logo lingkaran biru
    public const string Keras = "KERAS";                  // logo huruf K merah, wajib resep
    public const string Vitamin = "VITAMIN";
    public const string AlatKesehatan = "ALKES";
    public const string Narkotika = "NARKOTIKA";          // wajib resep asli, register, laporan SIPNAP
    public const string Psikotropika = "PSIKOTROPIKA";    // wajib resep, register, laporan SIPNAP

    public static readonly string[] Semua = [Bebas, BebasTerbatas, Keras, Vitamin, AlatKesehatan, Narkotika, Psikotropika];

    public static bool IsTerkendali(string kategori) => kategori is Narkotika or Psikotropika;
}

/// <summary>Penjualan langsung di kasir apotek (pembeli datang ke toko), termasuk penjualan dengan resep.</summary>
public class PenjualanApotek
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";               // TRX-261127-0001
    public DateTime Waktu { get; set; } = DateTime.Now;
    /// <summary>Jumlah harga obat sebelum diskon.</summary>
    public decimal Subtotal { get; set; }
    /// <summary>Potongan promo pusat (0 bila tidak ada).</summary>
    public decimal Diskon { get; set; }
    public string? Promo { get; set; }
    /// <summary>Yang dibayar pembeli = Subtotal - Diskon.</summary>
    public decimal Total { get; set; }
    public string MetodeBayar { get; set; } = "";         // TUNAI, QRIS, DEBIT
    public decimal Dibayar { get; set; }                  // uang yang diterima (tunai)
    public decimal Kembalian { get; set; }
    public string? NamaPembeli { get; set; }
    // Data resep (wajib bila ada obat keras/narkotika/psikotropika)
    public string? NoResep { get; set; }
    public string? DokterPenulis { get; set; }
    public string? NamaPasien { get; set; }
    public string? AlamatPasien { get; set; }
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
    /// <summary>Shift kasir tempat transaksi ini dicatat.</summary>
    public int? ShiftId { get; set; }
    /// <summary>Total jasa racik (tarif pusat × jumlah bungkus).</summary>
    public decimal BiayaRacik { get; set; }
    public List<PenjualanApotekItem> Item { get; set; } = [];
    public List<PenjualanRacikan> Racikan { get; set; } = [];
}

public class PenjualanApotekItem
{
    public int Id { get; set; }
    public int PenjualanId { get; set; }
    [JsonIgnore] public PenjualanApotek? Penjualan { get; set; }
    public int ObatId { get; set; }
    [JsonIgnore] public ObatApotek? Obat { get; set; }
    // Disalin saat transaksi supaya struk lama tidak berubah kalau harga/nama berubah.
    public string NamaObat { get; set; } = "";
    public string Kategori { get; set; } = "";
    public decimal Harga { get; set; }
    public int Jumlah { get; set; }
    /// <summary>Batch yang keluar (FEFO), mis. "BCH-01×5". Dipakai retur untuk mengembalikan ke batch asal.</summary>
    public string? NoBatch { get; set; }
    /// <summary>Nama racikan bila item ini bahan racikan (bahan racikan tidak bisa diretur).</summary>
    public string? Racikan { get; set; }
    /// <summary>Jumlah yang sudah diretur pasien.</summary>
    public int Diretur { get; set; }
}

/// <summary>
/// Buku register narkotika/psikotropika: setiap mutasi (saldo awal, penerimaan, pengeluaran, penyesuaian)
/// dengan saldo sesudahnya. Pengeluaran mencatat nomor resep, dokter, dan identitas pasien. Sumber laporan SIPNAP.
/// </summary>
public class RegisterNarkotika
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    public int ObatApotekId { get; set; }
    [JsonIgnore] public ObatApotek? Obat { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    /// <summary>SALDO_AWAL, MASUK, KELUAR, PENYESUAIAN.</summary>
    public string Jenis { get; set; } = "";
    /// <summary>Perubahan jumlah (positif masuk, negatif keluar).</summary>
    public int Jumlah { get; set; }
    public int Saldo { get; set; }
    /// <summary>Nomor resep (keluar) atau nomor faktur/SP (masuk).</summary>
    public string? NoDokumen { get; set; }
    public string? Dokter { get; set; }
    public string? NamaPasien { get; set; }
    public string? AlamatPasien { get; set; }
    public string? Keterangan { get; set; }               // pemasok, nomor transaksi, alasan penyesuaian
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
}

public static class JenisRegister
{
    public const string SaldoAwal = "SALDO_AWAL";
    public const string Masuk = "MASUK";
    public const string Keluar = "KELUAR";
    public const string Penyesuaian = "PENYESUAIAN";
}

// Satu pesanan obat online.
public class PesananApotek
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    /// <summary>Kode untuk melacak pesanan, misalnya APT-7K3Q9M.</summary>
    public string Kode { get; set; } = "";
    public string NamaPembeli { get; set; } = "";
    public string NoHp { get; set; } = "";

    public string Metode { get; set; } = MetodePesanan.Ambil;
    public string? Alamat { get; set; }
    public string? Kecamatan { get; set; }
    public decimal? JarakKm { get; set; }

    public decimal Subtotal { get; set; }
    /// <summary>Ongkir yang ditagih apotek. Sementara selalu nol karena pembeli membayar ojol sendiri.</summary>
    public decimal Ongkir { get; set; }
    public decimal Total { get; set; }
    public string MetodeBayar { get; set; } = "";

    public string Status { get; set; } = StatusPesanan.Baru;
    /// <summary>Lokasi file foto resep di server (bukan folder publik). Kosong jika tidak perlu resep.</summary>
    public string? FileResep { get; set; }
    public string? Catatan { get; set; }
    public string? CatatanApoteker { get; set; }
    public DateTime DibuatPada { get; set; } = DateTime.Now;

    public List<PesananApotekItem> Item { get; set; } = [];
    public List<PesananApotekRiwayat> Riwayat { get; set; } = [];
}

public class PesananApotekItem
{
    public int Id { get; set; }
    public int PesananId { get; set; }
    [JsonIgnore] public PesananApotek? Pesanan { get; set; }
    public int ObatId { get; set; }
    [JsonIgnore] public ObatApotek? Obat { get; set; }

    // Nama dan harga disalin saat memesan, supaya pesanan lama tidak berubah kalau harga naik.
    public string NamaObat { get; set; } = "";
    public decimal Harga { get; set; }
    public int Jumlah { get; set; }
    /// <summary>Batch yang diambil saat dipesan (FEFO), mis. "BCH-01×2". Dipakai untuk mengembalikan stok bila batal.</summary>
    public string? NoBatch { get; set; }
}

public class PesananApotekRiwayat
{
    public int Id { get; set; }
    public int PesananId { get; set; }
    [JsonIgnore] public PesananApotek? Pesanan { get; set; }
    public string Status { get; set; } = "";
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
}

public static class MetodePesanan
{
    public const string Ambil = "AMBIL"; // ambil sendiri di apotek
    public const string Antar = "ANTAR"; // pembeli memesan ojol sendiri untuk menjemput obat di apotek
}

public static class StatusPesanan
{
    public const string MenungguResep = "MENUNGGU_RESEP"; // ada obat keras, resep belum diperiksa apoteker
    public const string Baru = "BARU";
    public const string Diproses = "DIPROSES";
    public const string SiapDiambil = "SIAP_DIAMBIL";             // siap diambil pembeli atau dijemput ojol pembeli
    public const string Dikirim = "DIKIRIM";                      // tidak dipakai lagi untuk pesanan baru (lihat D-015)
    public const string Selesai = "SELESAI";
    public const string Ditolak = "DITOLAK";              // resep tidak valid
    public const string Dibatalkan = "DIBATALKAN";

    /// <summary>Status yang mengembalikan stok karena obat tidak jadi diserahkan.</summary>
    public static readonly string[] KembalikanStok = [Ditolak, Dibatalkan];

    // Perpindahan status yang boleh dilakukan petugas apotek.
    private static readonly Dictionary<string, string[]> Aturan = new()
    {
        [MenungguResep] = [Diproses, Ditolak],
        [Baru] = [Diproses, Dibatalkan],
        [Diproses] = [SiapDiambil, Dibatalkan],
        [SiapDiambil] = [Selesai, Dibatalkan],
        [Dikirim] = [Selesai],
    };

    public static bool Boleh(string dari, string ke) => Aturan.TryGetValue(dari, out var tujuan) && tujuan.Contains(ke);
}
