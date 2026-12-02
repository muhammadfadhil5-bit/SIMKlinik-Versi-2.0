namespace SimFaskes.Api.Data;

// Fasilitas / klinik. Sekarang baru satu, tapi semua data utama
// nyimpen FacilityId biar nanti siap multi-cabang.
public class Facility
{
    public int Id { get; set; }
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    public string? Alamat { get; set; }
    /// <summary>Telepon cabang (diatur admin cabang di Profil Outlet).</summary>
    public string? Telepon { get; set; }
    public bool Aktif { get; set; } = true;
}
/// <summary>Pengaturan cetak per cabang (diatur admin cabang). Browser tetap memilih printer lewat dialog cetak.</summary>
public class PengaturanCetak
{
    public int FacilityId { get; set; }
    /// <summary>Lebar kertas struk/tiket printer thermal: 58 atau 80 mm.</summary>
    public int LebarStrukMm { get; set; } = 80;
    /// <summary>Ukuran label obat, mis. "50x30" (mm).</summary>
    public string UkuranLabel { get; set; } = "50x30";
    /// <summary>Teks tambahan di kop struk/tiket (mis. nomor izin, jam buka).</summary>
    public string? KopStruk { get; set; }
    /// <summary>Catatan kaki struk/tiket.</summary>
    public string? CatatanKaki { get; set; }
    /// <summary>true = dialog cetak langsung terbuka saat halaman cetak dibuka.</summary>
    public bool CetakOtomatis { get; set; } = true;
}
