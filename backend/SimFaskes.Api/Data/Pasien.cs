using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

public class Pasien
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    public string NoRm { get; set; } = "";
    public string Nama { get; set; } = "";
    public string Nik { get; set; } = "";
    public DateOnly TanggalLahir { get; set; }
    public string NoHp { get; set; } = "";
    public string? Alergi { get; set; }
    public DateTime DibuatPada { get; set; } = DateTime.Now;
}
