using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

/// <summary>Pemetaan tindakan ↔ poli cabang (satu tindakan bisa untuk beberapa poli). Diatur Admin cabang di Master Layanan.</summary>
public class TindakanPoli
{
    public int TindakanMedisId { get; set; }
    [JsonIgnore] public TindakanMedis? Tindakan { get; set; }
    public int PoliId { get; set; }
    [JsonIgnore] public Poli? Poli { get; set; }
}

/// <summary>Konteks layanan tindakan: RJ (rawat jalan/poli), IGD, RI (rawat inap). Disimpan sebagai daftar dipisah koma.</summary>
public static class KonteksTindakan
{
    public const string Semua = "RJ,IGD,RI";
    public static bool Berlaku(string? daftar, string konteks) =>
        (string.IsNullOrWhiteSpace(daftar) ? Semua : daftar).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Contains(konteks, StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Surat rujukan keluar. Dokter mengajukan dari Pemeriksaan (bagian medis); pendaftaran memanggil pasien, mengonfirmasi,
/// melengkapi bagian administratif, lalu memfinalkan sebelum dicetak. Bagian medis hanya bisa diubah dokter (ditegakkan di server).
/// Semua perubahan tercatat di audit_log (Konteks "RUJ", RefId = Id rujukan).
/// </summary>
public class Rujukan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";             // RUJ-2612-0001
    public int KunjunganId { get; set; }
    [JsonIgnore] public Kunjungan? Kunjungan { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public string Status { get; set; } = StatusRujukan.Diajukan;

    // ---- Bagian medis (hanya dokter) ----
    public string Diagnosis { get; set; } = "";
    public string Alasan { get; set; } = "";
    public string? RingkasanKlinis { get; set; }
    public string? TerapiDiberikan { get; set; }
    public string? Kondisi { get; set; }
    public string DokterNama { get; set; } = "";
    public string? DokterUserId { get; set; }

    // ---- Bagian administratif (dokter mengusulkan, pendaftaran mengonfirmasi/mengubah) ----
    public string FaskesTujuan { get; set; } = "";
    public string? PoliTujuan { get; set; }
    public DateOnly? TanggalRencana { get; set; }
    /// <summary>Umum, BPJS Kesehatan, atau nama asuransi.</summary>
    public string Penjamin { get; set; } = "";
    /// <summary>Nomor kartu BPJS / polis asuransi.</summary>
    public string? NoKartu { get; set; }
    /// <summary>Nomor rujukan BPJS. Sementara SIMULASI (belum bridging PCare/VClaim), dibuat saat final.</summary>
    public string? NoRujukanBpjs { get; set; }

    // ---- Jejak alur ----
    public DateTime DiajukanPada { get; set; } = DateTime.Now;
    public string? CatatanKembali { get; set; }
    public string? DikembalikanOleh { get; set; }
    public DateTime? DikembalikanPada { get; set; }
    public DateTime? DipanggilPada { get; set; }
    public string? DipanggilOleh { get; set; }
    public string? DifinalkanOleh { get; set; }
    public DateTime? DifinalkanPada { get; set; }
    public string? DicetakOleh { get; set; }
    public DateTime? DicetakPada { get; set; }
    public int JumlahCetak { get; set; }
    public string? AlasanBatal { get; set; }
    public string? DibatalkanOleh { get; set; }
    public DateTime? DibatalkanPada { get; set; }
}

public static class StatusRujukan
{
    public const string Diajukan = "DIAJUKAN";
    public const string Dikembalikan = "DIKEMBALIKAN";
    public const string Final = "FINAL";
    public const string Dicetak = "DICETAK";
    public const string Dibatalkan = "DIBATALKAN";
}

/// <summary>
/// Surat keterangan sakit / sehat. Dokter mengisi dan mengajukan dari Pemeriksaan; pendaftaran memanggil pasien lalu mencetak
/// (atau mengembalikan ke dokter dengan catatan). Isi surat hanya bisa diubah dokter. Perubahan status tercatat di audit_log (Konteks "SKT").
/// </summary>
public class SuratKeterangan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";             // SKS-2612-0001 / SKSH-2612-0001
    /// <summary>SAKIT atau SEHAT.</summary>
    public string Jenis { get; set; } = "";
    public int KunjunganId { get; set; }
    [JsonIgnore] public Kunjungan? Kunjungan { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public string Status { get; set; } = StatusRujukan.Diajukan;   // DIAJUKAN, DIKEMBALIKAN, DICETAK, DIBATALKAN
    public string? Diagnosis { get; set; }
    // Surat sakit
    public DateOnly? MulaiIstirahat { get; set; }
    public int LamaHari { get; set; }
    // Surat sehat
    public string? Keperluan { get; set; }
    /// <summary>SEHAT atau TIDAK_SEHAT.</summary>
    public string? Hasil { get; set; }
    public string? Catatan { get; set; }
    public string DokterNama { get; set; } = "";
    public string? DokterUserId { get; set; }
    public DateTime DiajukanPada { get; set; } = DateTime.Now;
    public string? CatatanKembali { get; set; }
    public string? DikembalikanOleh { get; set; }
    public DateTime? DipanggilPada { get; set; }
    public string? DicetakOleh { get; set; }
    public DateTime? DicetakPada { get; set; }
    public int JumlahCetak { get; set; }
    public string? AlasanBatal { get; set; }
}

/// <summary>
/// Substitusi obat oleh kasir sebelum resep diteruskan ke farmasi: obat diganti dengan obat SETARA (zat aktif, kekuatan, dan bentuk
/// sediaan sama), biasanya karena stok kosong/kurang. Obat asli, pengganti, alasan, petugas, dan waktu disimpan; dokter bisa melihatnya.
/// </summary>
public class SubstitusiObat
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int KunjunganId { get; set; }
    /// <summary>Posisi item di resep (0 = baris pertama); Komponen terisi bila obat itu bahan racikan.</summary>
    public int Posisi { get; set; }
    public int? Komponen { get; set; }
    public int ObatAsalId { get; set; }
    public string NamaAsal { get; set; } = "";
    public decimal HargaAsal { get; set; }
    public int ObatBaruId { get; set; }
    public string NamaBaru { get; set; } = "";
    public decimal HargaBaru { get; set; }
    public int Jumlah { get; set; }
    public string Alasan { get; set; } = "";
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
    public DateTime Waktu { get; set; } = DateTime.Now;
}
