using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

public class Dokter
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    public string Nama { get; set; } = "";
    public string NomorStr { get; set; } = "";
    public string? Spesialisasi { get; set; }
    public int PoliId { get; set; }
    [JsonIgnore] public Poli? Poli { get; set; }
    public string? NoHp { get; set; }
    public string? UserId { get; set; }       // akun login dokter, boleh kosong
    [JsonIgnore] public AppUser? User { get; set; }

    // Jadwal sederhana. Hari: 0 = Minggu sampai 6 = Sabtu, contoh "1,3,5".
    public string HariPraktik { get; set; } = "";
    // Jam mulai tiap slot, contoh "08.00,08.30".
    public string JamPraktik { get; set; } = "";
    public bool Aktif { get; set; } = true;
}
