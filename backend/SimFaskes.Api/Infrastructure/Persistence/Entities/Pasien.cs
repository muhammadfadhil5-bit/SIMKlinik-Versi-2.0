using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

public class Pasien
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    public string NoRm { get; set; } = "";
    public string Nama { get; set; } = "";
    /// <summary>Kosong (null) untuk pasien darurat IGD tanpa identitas; dilengkapi lewat Ubah data pasien.</summary>
    public string? Nik { get; set; }
    public DateOnly TanggalLahir { get; set; }
    public string NoHp { get; set; } = "";
    /// <summary>Alergi pasien, diisi perawat saat triase (rawat jalan atau IGD). null = belum pernah ditanyakan, "Tidak ada" = sudah ditanya, tidak ada.</summary>
    public string? Alergi { get; set; }

    // Data tambahan (sementara opsional, menunggu keputusan klinik kolom mana yang wajib).
    public string? JenisKelamin { get; set; }       // L / P
    public string? Alamat { get; set; }
    public string? NoBpjs { get; set; }             // nomor kartu BPJS (13 digit)
    public string? KontakKeluargaNama { get; set; }
    public string? KontakKeluargaHp { get; set; }
    public string? IhsNumber { get; set; }          // nomor pasien SATUSEHAT (sementara hasil simulasi)
    /// <summary>true = didaftarkan darurat dari IGD (NIK/HP kosong, tanggal lahir perkiraan). Hilang setelah data dilengkapi.</summary>
    public bool DataBelumLengkap { get; set; }
    /// <summary>Bila terisi, pasien ini sudah digabung ke pasien lain (riwayatnya dipindah). Barisnya disimpan agar nomor RM lama tetap bisa ditelusuri.</summary>
    public int? DigabungKePasienId { get; set; }
    public DateTime? DigabungPada { get; set; }
    public DateTime DibuatPada { get; set; } = DateTime.Now;

    public const string TanpaAlergi = "Tidak ada";

    /// <summary>
    /// Rapikan isian alergi dari triase. Hasil null berarti "tidak diisi" (data pasien tidak diubah).
    /// "tidak ada", "tidak", "nihil", "negatif" -> "Tidak ada"; selain itu disimpan apa adanya (maks. 200 huruf).
    /// </summary>
    public static string? RapikanAlergi(string? isian)
    {
        var s = isian?.Trim();
        if (string.IsNullOrEmpty(s) || s == "-") return null;
        if (s.ToLowerInvariant() is "tidak ada" or "tidak ada alergi" or "tidak" or "nihil" or "negatif" or "tdk ada") return TanpaAlergi;
        return s.Length > 200 ? s[..200] : s;
    }
}
