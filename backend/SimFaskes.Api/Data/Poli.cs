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
    public string? Deskripsi { get; set; }
    public bool Aktif { get; set; } = true;
}
