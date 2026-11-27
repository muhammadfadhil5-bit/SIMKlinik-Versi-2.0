using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

public class Kunjungan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public int PoliId { get; set; }
    [JsonIgnore] public Poli? Poli { get; set; }
    public int DokterId { get; set; }
    [JsonIgnore] public Dokter? Dokter { get; set; }

    public DateOnly Tanggal { get; set; }         // tanggal pelayanan
    public int NomorUrut { get; set; }            // 12
    public string NomorAntrean { get; set; } = ""; // A-012
    public string Penjamin { get; set; } = "";
    public string Status { get; set; } = StatusKunjungan.Registered;
    public string? Keluhan { get; set; }
    public string? JamJanji { get; set; }         // terisi jika dibuat dari portal pasien
    public string? MetodeBayar { get; set; }
    public DateTime DibuatPada { get; set; } = DateTime.Now;

    public List<KunjunganRiwayat> Riwayat { get; set; } = [];
}

// Catatan setiap perubahan status. Nantinya menjadi sumber data peta antrean.
public class KunjunganRiwayat
{
    public int Id { get; set; }
    public int KunjunganId { get; set; }
    [JsonIgnore] public Kunjungan? Kunjungan { get; set; }
    public string Status { get; set; } = "";
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }       // kosong jika dibuat pasien dari portal
}

// Penghitung nomor antrean per poli per hari.
public class AntreanCounter
{
    public int FacilityId { get; set; }
    public int PoliId { get; set; }
    public DateOnly Tanggal { get; set; }
    public int NomorTerakhir { get; set; }
}
