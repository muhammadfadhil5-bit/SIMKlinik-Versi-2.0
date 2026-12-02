using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

/// <summary>
/// Dokter di cabang ini. Identitasnya (nama, NIK, STR, SIP, spesialisasi, status aktif) berasal dari MASTER DOKTER PUSAT
/// (cloud ERP, lewat sinkron) dan tidak bisa diubah di cabang. Cabang hanya mengatur jadwal praktiknya (JadwalPraktik).
/// Dokter lama tanpa KodePusat adalah data contoh; dinonaktifkan begitu master pusat terkirim.
/// </summary>
public class Dokter
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }

    /// <summary>Id dokter di master pusat (cloud ERP). Kosong = data lama/contoh.</summary>
    public string? KodePusat { get; set; }
    public string Nama { get; set; } = "";
    public string? Nik { get; set; }
    public string NomorStr { get; set; } = "";
    public string? NomorSip { get; set; }
    public string? Spesialisasi { get; set; }
    public string? NoHp { get; set; }
    public string? UserId { get; set; }       // akun login dokter, boleh kosong
    [JsonIgnore] public AppUser? User { get; set; }
    /// <summary>Status dari pusat. Dokter nonaktif tidak bisa dipilih untuk kunjungan baru, jadwalnya ikut tidak tampil.</summary>
    public bool Aktif { get; set; } = true;

    [JsonIgnore] public List<JadwalPraktik> Jadwal { get; set; } = [];
}

/// <summary>
/// Jadwal praktik dokter di satu poli cabang ini, diatur ADMIN CABANG. Satu dokter boleh punya beberapa jadwal
/// (mis. pagi di Poli Umum, sore di Poli KIA). Slot jam dibuat dari jam mulai, jam selesai, dan lama tiap slot.
/// </summary>
public class JadwalPraktik
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int DokterId { get; set; }
    [JsonIgnore] public Dokter? Dokter { get; set; }
    public int PoliId { get; set; }
    [JsonIgnore] public Poli? Poli { get; set; }
    /// <summary>Hari praktik: 0 = Minggu sampai 6 = Sabtu, contoh "1,3,5".</summary>
    public string Hari { get; set; } = "";
    /// <summary>Jam mulai tiap slot, contoh "08.00,08.30". Dibuat dari JamMulai, JamSelesai, LamaSlotMenit.</summary>
    public string Slot { get; set; } = "";
    public string JamMulai { get; set; } = "";
    public string JamSelesai { get; set; } = "";
    public int LamaSlotMenit { get; set; } = 30;
    public bool Aktif { get; set; } = true;
}

/// <summary>Pembuat slot jam praktik, mis. 08.00–11.00 tiap 30 menit → "08.00,08.30,...,10.30".</summary>
public static class SlotJam
{
    public static bool CobaBaca(string jam, out TimeOnly t) =>
        TimeOnly.TryParseExact(jam.Trim().Replace(':', '.'), "HH.mm", out t);

    /// <summary>Slot dari jam mulai sampai sebelum jam selesai. Kosong bila isian tidak masuk akal.</summary>
    public static List<string> Buat(string mulai, string selesai, int lamaMenit)
    {
        if (!CobaBaca(mulai, out var a) || !CobaBaca(selesai, out var b) || lamaMenit < 5 || lamaMenit > 240 || b <= a) return [];
        // Hitung dalam menit (bukan TimeOnly.AddMinutes yang berputar ke 00.00 lewat tengah malam → loop tanpa akhir).
        int awal = a.Hour * 60 + a.Minute, akhir = b.Hour * 60 + b.Minute;
        var hasil = new List<string>();
        for (var m = awal; m + lamaMenit <= akhir; m += lamaMenit) hasil.Add($"{m / 60:00}.{m % 60:00}");
        return hasil;
    }

    /// <summary>Jadwal lama (slot tidak beraturan) → jam mulai, jam selesai (slot terakhir + lama slot), lama slot.</summary>
    public static (string Mulai, string Selesai, int Lama) Ringkas(string slot)
    {
        var jam = slot.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => CobaBaca(s, out var t) ? t : (TimeOnly?)null)
            .OfType<TimeOnly>().OrderBy(t => t).ToList();
        if (jam.Count == 0) return ("08.00", "12.00", 30);
        var lama = jam.Count > 1 ? (int)(jam[1] - jam[0]).TotalMinutes : 30;
        return (jam[0].ToString("HH.mm"), jam[^1].AddMinutes(lama).ToString("HH.mm"), lama);
    }
}
