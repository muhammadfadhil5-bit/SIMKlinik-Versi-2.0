namespace SimFaskes.Api.Data;

// Fasilitas / klinik. Sekarang baru satu, tapi semua data utama
// nyimpen FacilityId biar nanti siap multi-cabang.
public class Facility
{
    public int Id { get; set; }
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    public string? Alamat { get; set; }
    public bool Aktif { get; set; } = true;
}
