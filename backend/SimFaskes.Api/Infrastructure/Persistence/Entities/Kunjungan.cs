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
    public int NomorUrut { get; set; }            // 12; 0 = reservasi online yang belum konfirmasi datang
    public string NomorAntrean { get; set; } = ""; // A-012; sebelum konfirmasi datang berisi kode booking
    /// <summary>
    /// Kode booking dari portal (mis. BK-7F3A2). Booking online hanya reservasi: nomor antrean asli
    /// baru diberikan saat pasien konfirmasi datang ke petugas, sesuai urutan kedatangan.
    /// </summary>
    public string? KodeBooking { get; set; }

    /// <summary>true = booking online yang pasiennya belum konfirmasi datang (belum punya nomor antrean).</summary>
    public bool ReservasiBelumDatang => KodeBooking is not null && NomorUrut == 0;
    public string Penjamin { get; set; } = "";
    public string Status { get; set; } = StatusKunjungan.Registered;
    public string? Keluhan { get; set; }
    public string? JamJanji { get; set; }         // terisi jika dibuat dari portal pasien
    public string? MetodeBayar { get; set; }
    // Opsional: rujukan masuk dari faskes lain, dan nomor SEP BPJS (sementara simulasi, belum bridging VClaim).
    public string? AsalRujukan { get; set; }
    public string? NoRujukan { get; set; }
    public string? NoSep { get; set; }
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
