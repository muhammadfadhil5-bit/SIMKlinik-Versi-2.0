using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

/// <summary>
/// Penilaian kepuasan pasien untuk satu kunjungan selesai (rawat jalan, IGD, rawat inap). Undangan (token unik) dibuat saat kunjungan
/// dibayar/pelunasan; 1 kunjungan = 1 penilaian; token hangus setelah diisi atau lewat 7 hari. Disinkron ke modul survei Marketing di ERP.
/// </summary>
public class PenilaianKunjungan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Token acak untuk link/QR (tidak bisa ditebak, bukan id).</summary>
    public string Token { get; set; } = "";
    /// <summary>RJ, IGD, RI.</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    /// <summary>Layanan untuk ditampilkan ke pasien & Marketing, mis. "Poli Umum · dr. Rania" / "Rawat inap · Ruang Melati".</summary>
    public string Layanan { get; set; } = "";
    public DateTime DibuatPada { get; set; } = DateTime.Now;
    public DateTime KedaluwarsaPada { get; set; }
    public DateTime? DiisiPada { get; set; }
    /// <summary>Rating 1–5 (bintang). Puas = 4–5.</summary>
    public int? Rating { get; set; }
    public int? NilaiPelayanan { get; set; }
    public int? NilaiKebersihan { get; set; }
    public int? NilaiWaktuTunggu { get; set; }
    public int? NilaiDokter { get; set; }
    public string? Komentar { get; set; }
    /// <summary>LINK (dari ponsel pasien) atau TABLET (diisi di tablet kasir).</summary>
    public string? Kanal { get; set; }
}

/// <summary>
/// Satu baris pembayaran (split payment): satu tagihan bisa dibayar beberapa metode. Nominal = bagian tagihan yang dilunasi baris ini;
/// untuk tunai, Diterima = uang yang diserahkan pasien dan Kembalian = Diterima − Nominal (kembalian hanya dari tunai).
/// Konteks: RJ (kunjungan), IGD, RI (rawat inap), APT (penjualan apotek). Batal = dibatalkan lewat koreksi/void.
/// </summary>
public class BarisPembayaran
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public string Nomor { get; set; } = "";
    /// <summary>Kode metode dari master metode bayar: TUNAI, QRIS, DEBIT, KREDIT, TRANSFER.</summary>
    public string Metode { get; set; } = "";
    public decimal Nominal { get; set; }
    public decimal Diterima { get; set; }
    public decimal Kembalian { get; set; }
    /// <summary>Nomor referensi (approval EDC, ID transaksi QRIS, nomor transfer). Wajib untuk non-tunai.</summary>
    public string? NoReferensi { get; set; }
    public int? ShiftId { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public bool Batal { get; set; }
    public DateTime? DibatalkanPada { get; set; }
}
