namespace SimFaskes.Api.Data;

/// <summary>
/// Pengajuan koreksi pembayaran oleh kasir yang wajib disetujui kepala klinik (arahan pembimbing):
/// ganti metode bayar (nominal tetap) atau batalkan pembayaran (uang dikembalikan, tagihan dibayar ulang).
/// Berlaku untuk rawat jalan (RJ), IGD, dan rawat inap (RI), hanya untuk pembayaran hari yang sama.
/// Semua pengajuan disimpan (tidak dihapus) sebagai jejak audit.
/// </summary>
public class KoreksiPembayaran
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>RJ (RefId = kunjungan), IGD (RefId = kunjungan IGD), RI (RefId = rawat inap).</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    /// <summary>METODE (ganti metode bayar) atau BATAL (batalkan pembayaran, uang dikembalikan).</summary>
    public string Jenis { get; set; } = "";
    public string? MetodeBaru { get; set; }
    /// <summary>Opsional saat BATAL: penjamin yang benar (mis. salah catat Umum padahal BPJS), dipakai saat bayar ulang.</summary>
    public string? PenjaminBaru { get; set; }
    public string Alasan { get; set; } = "";
    // Keadaan pembayaran saat diajukan (untuk ditampilkan ke kepala klinik dan jejak audit).
    public string Nomor { get; set; } = "";
    public string NamaPasien { get; set; } = "";
    public string Penjamin { get; set; } = "";
    public string MetodeSebelum { get; set; } = "";
    public decimal NilaiDibayar { get; set; }
    public string Status { get; set; } = StatusKoreksi.Menunggu;
    public string DiajukanOleh { get; set; } = "";
    public string? DiajukanOlehId { get; set; }
    public DateTime DiajukanPada { get; set; } = DateTime.Now;
    public string? DiputuskanOleh { get; set; }
    public DateTime? DiputuskanPada { get; set; }
    public string? CatatanKeputusan { get; set; }
}

public static class StatusKoreksi
{
    public const string Menunggu = "MENUNGGU";
    public const string Disetujui = "DISETUJUI";
    public const string Ditolak = "DITOLAK";
}

/// <summary>
/// Audit log perubahan data transaksi (satu baris per kolom yang berubah): siapa, kapan, kolom apa,
/// nilai lama → nilai baru, dan alasannya. Dipakai untuk koreksi transaksi kasir oleh kepala klinik. Tidak pernah diubah/dihapus.
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
    /// <summary>Mis. "Kasir".</summary>
    public string Modul { get; set; } = "";
    /// <summary>Mis. "Pembayaran rawat jalan A-003".</summary>
    public string Objek { get; set; } = "";
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public string Kolom { get; set; } = "";
    public string? NilaiLama { get; set; }
    public string? NilaiBaru { get; set; }
    public string Alasan { get; set; } = "";
    /// <summary>Koreksi yang menghasilkan perubahan ini.</summary>
    public int? KoreksiId { get; set; }
}
