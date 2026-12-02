using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

public class Poli
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    public string Prefix { get; set; } = "";   // huruf depan nomor antrean, misalnya A untuk A-012
    public decimal Tarif { get; set; }         // tarif konsultasi
    // Kode tarif di cloud ERP (Master Tarif), misalnya LAY-UMUM-01. Diisi = tarif poli ini mengikuti pusat
    // dan diperbarui otomatis lewat sinkronisasi. Kosong = tarif diatur sendiri di server ini.
    public string? KodeTarifErp { get; set; }
    public string? Deskripsi { get; set; }
    public bool Aktif { get; set; } = true;
}
