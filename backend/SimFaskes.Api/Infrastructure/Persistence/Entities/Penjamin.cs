using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

/// <summary>Kategori penjamin (dipakai di seluruh tagihan): Umum (pasien bayar), BPJS Kesehatan, Asuransi Swasta (keduanya ditagih ke penjamin).</summary>
public static class KategoriPenjamin
{
    public const string Umum = "Umum";
    public const string Bpjs = "BPJS Kesehatan";
    public const string Asuransi = "Asuransi Swasta";
    /// <summary>Kelompok tagihan untuk item yang tidak ditanggung penjamin (dibayar pasien sendiri).</summary>
    public const string Pribadi = "Pribadi";
    public static readonly string[] Semua = [Umum, Bpjs, Asuransi];
    /// <summary>Penjamin ini menanggung tagihannya (pasien tidak membayar di kasir).</summary>
    public static bool Menanggung(string? kategori) => kategori is Bpjs or Asuransi;
}

/// <summary>Penjamin milik pasien (kartu BPJS, polis asuransi swasta). Umum selalu tersedia tanpa baris. Dikelola pendaftaran.</summary>
public class PenjaminPasien
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    /// <summary>BPJS Kesehatan atau Asuransi Swasta.</summary>
    public string Kategori { get; set; } = "";
    /// <summary>Nama penjamin, mis. "BPJS Kesehatan", "Prudential", "AXA Mandiri".</summary>
    public string Nama { get; set; } = "";
    public string? NomorKartu { get; set; }
    /// <summary>Hak kelas rawat (BPJS: Kelas 1/2/3) atau plan polis, opsional.</summary>
    public string? Keterangan { get; set; }
    public bool Aktif { get; set; } = true;
    public DateTime DibuatPada { get; set; } = DateTime.Now;
}

/// <summary>
/// Penjamin rawat inap per rentang waktu. Admisi membuka periode pertama; penggantian penjamin di tengah perawatan menutup periode
/// lama dan membuka yang baru (alasan wajib). Item tagihan masuk penjamin sesuai waktunya; kamar dipotong per hari (sensus tengah malam).
/// </summary>
public class PeriodePenjaminInap
{
    public int Id { get; set; }
    public int RawatInapId { get; set; }
    [JsonIgnore] public RawatInap? RawatInap { get; set; }
    public string Kategori { get; set; } = "";
    public string Nama { get; set; } = "";
    public string? NomorKartu { get; set; }
    public int? PenjaminPasienId { get; set; }
    public DateTime Mulai { get; set; } = DateTime.Now;
    public DateTime? Selesai { get; set; }
    public string? Alasan { get; set; }
    public string OlehNama { get; set; } = "";
}

/// <summary>
/// Item tagihan yang dipindah kasir ke tagihan pribadi pasien karena tidak ditanggung penjamin (alasan wajib, audit log).
/// Kunci = identitas baris tagihan (mis. "TINDAKAN:12", "RES:5", "KAMAR:3:1"). Aktif=false bila dikembalikan ke penjamin.
/// </summary>
public class ItemPribadi
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>RJ, IGD, RI.</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public string Kunci { get; set; } = "";
    public string NamaItem { get; set; } = "";
    public string Alasan { get; set; } = "";
    public string OlehNama { get; set; } = "";
    public DateTime Waktu { get; set; } = DateTime.Now;
    public bool Aktif { get; set; } = true;
}
