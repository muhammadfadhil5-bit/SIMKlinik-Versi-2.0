using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Obat yang dijual di satu apotek. Terpisah dari farmasi klinik karena apotek adalah unit usaha sendiri.
public class ObatApotek
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    public string Nama { get; set; } = "";
    public string Kategori { get; set; } = KategoriObat.Bebas;
    public string Satuan { get; set; } = "";
    public decimal Harga { get; set; }
    public int Stok { get; set; }
    public string? Deskripsi { get; set; }
    public bool Aktif { get; set; } = true;

    /// <summary>Obat keras wajib disertai resep dokter.</summary>
    public bool PerluResep => Kategori == KategoriObat.Keras;
}

public static class KategoriObat
{
    public const string Bebas = "BEBAS";                  // logo lingkaran hijau
    public const string BebasTerbatas = "BEBAS_TERBATAS"; // logo lingkaran biru
    public const string Keras = "KERAS";                  // logo huruf K merah, wajib resep
    public const string Vitamin = "VITAMIN";
    public const string AlatKesehatan = "ALKES";

    public static readonly string[] Semua = [Bebas, BebasTerbatas, Keras, Vitamin, AlatKesehatan];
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
