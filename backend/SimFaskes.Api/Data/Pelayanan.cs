using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Data pelayanan klinik yang sebelumnya hanya tersimpan di browser petugas.

/// <summary>Obat di farmasi klinik (berbeda dengan obat apotek). Harga dipakai kasir, stok dikurangi farmasi.</summary>
public class ObatKlinik
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    public string Nama { get; set; } = "";
    public string Satuan { get; set; } = "";
    public decimal Harga { get; set; }
    public int Stok { get; set; }
    public string? Batch { get; set; }
    /// <summary>Bulan kedaluwarsa, format YYYY-MM.</summary>
    public string? Kedaluwarsa { get; set; }
    public bool Aktif { get; set; } = true;
}

/// <summary>Jenis pemeriksaan laboratorium yang bisa dipesan dokter.</summary>
public class PemeriksaanLab
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    public string Nama { get; set; } = "";
    public decimal Harga { get; set; }
    public string? Rujukan { get; set; }
    public bool Aktif { get; set; } = true;
}

/// <summary>
/// Detail pelayanan satu kunjungan: tanda vital, SOAP, diagnosis, resep, order dan hasil lab.
/// Sementara disimpan sebagai satu dokumen JSON supaya semua halaman petugas bisa langsung pindah dari browser.
/// Nanti dipecah menjadi tabel rekam medis yang terstruktur.
/// </summary>
public class KunjunganDetail
{
    public int KunjunganId { get; set; }
    [JsonIgnore] public Kunjungan? Kunjungan { get; set; }
    public string Data { get; set; } = "{}";
    public DateTime DiubahPada { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
}

/// <summary>Pembayaran satu kunjungan di kasir. Nilainya dihitung server dari tarif poli dan master obat/lab.</summary>
public class Pembayaran
{
    public int Id { get; set; }
    public int KunjunganId { get; set; }
    [JsonIgnore] public Kunjungan? Kunjungan { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Tanggal pelayanan (sama dengan tanggal kunjungan), dipakai laporan.</summary>
    public DateOnly Tanggal { get; set; }
    public string Penjamin { get; set; } = "";
    public string MetodeBayar { get; set; } = "";
    public decimal Konsultasi { get; set; }
    public decimal Lab { get; set; }
    public decimal Obat { get; set; }
    /// <summary>Nilai seluruh layanan (konsultasi + lab + obat).</summary>
    public decimal TotalLayanan { get; set; }
    /// <summary>Uang yang dibayar pasien di kasir. Nol untuk peserta BPJS.</summary>
    public decimal DibayarPasien { get; set; }
    public DateTime DibayarPada { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public List<PembayaranItem> Item { get; set; } = [];
}

public class PembayaranItem
{
    public int Id { get; set; }
    public int PembayaranId { get; set; }
    [JsonIgnore] public Pembayaran? Pembayaran { get; set; }
    /// <summary>KONSULTASI, LAB, atau OBAT.</summary>
    public string Jenis { get; set; } = "";
    public string Nama { get; set; } = "";
    public decimal Harga { get; set; }
    public int Jumlah { get; set; }
}

public static class JenisTagihan
{
    public const string Konsultasi = "KONSULTASI";
    public const string Lab = "LAB";
    public const string Obat = "OBAT";
}
