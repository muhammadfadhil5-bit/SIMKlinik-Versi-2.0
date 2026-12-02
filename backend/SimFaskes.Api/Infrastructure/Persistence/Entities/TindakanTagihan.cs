using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Tarif dari Master Tarif pusat, segmen kamar rawat inap, catatan tindakan + jasa medis petugas, BHP, dan order lab IGD/rawat inap.
// Semua nilai rupiah di tagihan disalin (snapshot) saat transaksi, jadi perubahan tarif di pusat tidak mengubah tagihan lama.

/// <summary>Salinan Master Tarif pusat di cabang (lewat sinkron), supaya tagihan tetap bisa dihitung saat offline.</summary>
public class TarifPusat
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    /// <summary>Konsultasi, Tindakan, Kamar, IGD, Visite, Racik, Laboratorium.</summary>
    public string Kategori { get; set; } = "";
    public decimal Harga { get; set; }
    public decimal TarifBpjs { get; set; }
    public string BerlakuDi { get; set; } = "";
    /// <summary>Kelas kamar (VIP, Kelas 1, ...) untuk tarif kategori Kamar.</summary>
    public string? KelasKamar { get; set; }
    /// <summary>Kode ICD-9-CM tindakan (klaim BPJS), boleh kosong.</summary>
    public string? Icd9 { get; set; }
    /// <summary>Aturan jasa medis: NOMINAL (rupiah per tindakan) atau PERSEN (dari tarif). Null = tanpa jasa medis.</summary>
    public string? FeeJenis { get; set; }
    public decimal FeeNilai { get; set; }
    /// <summary>Porsi fee per peran pelaksana (JSON), mis. {"Dokter":60,"Perawat":40}.</summary>
    public string? FeePorsi { get; set; }
    /// <summary>Konteks layanan tindakan (RJ, IGD, RI dipisah koma). Null = semua.</summary>
    public string? Konteks { get; set; }
    public bool Aktif { get; set; } = true;
    public DateTime DiperbaruiPada { get; set; } = DateTime.Now;
}

public static class KategoriTarif
{
    public const string Tindakan = "Tindakan";
    public const string Kamar = "Kamar";
    public const string Igd = "IGD";
    public const string Visite = "Visite";
    /// <summary>Biaya non-medis (administrasi, materai) yang bisa ditambahkan kasir ke tagihan.</summary>
    public const string Administrasi = "Administrasi";
}

/// <summary>
/// Satu periode pasien menempati satu kamar. Admisi membuka segmen pertama, pindah kamar menutup segmen lama dan membuka yang baru.
/// Tarif per hari disalin saat segmen dibuka. Hari dihitung dengan sensus tengah malam (lihat RawatInapService.HitungKamar).
/// </summary>
public class SegmenKamar
{
    public int Id { get; set; }
    public int RawatInapId { get; set; }
    [JsonIgnore] public RawatInap? RawatInap { get; set; }
    public int KamarId { get; set; }
    public string NamaKamar { get; set; } = "";
    public string Kelas { get; set; } = "";
    public string? KodeTarif { get; set; }
    public decimal TarifPerHari { get; set; }
    public int NomorBed { get; set; }
    public DateTime Mulai { get; set; } = DateTime.Now;
    public DateTime? Selesai { get; set; }
}

/// <summary>Tindakan yang dikerjakan untuk pasien (RJ = rawat jalan/kontrol, IGD, RI = rawat inap). Masuk tagihan dan menghasilkan jasa medis.</summary>
public class TindakanPasien
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>RJ (RefId = kunjungan), IGD (RefId = kunjungan IGD), RI (RefId = rawat inap).</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public int TindakanMedisId { get; set; }
    public string? KodeTarif { get; set; }
    public string NamaTindakan { get; set; } = "";
    /// <summary>Tarif per tindakan saat dicatat (snapshot).</summary>
    public decimal Tarif { get; set; }
    public int Jumlah { get; set; } = 1;
    /// <summary>Jumlah jasa medis seluruh petugas (snapshot aturan fee saat dicatat).</summary>
    public decimal TotalFee { get; set; }
    /// <summary>Uraian aturan fee yang dipakai, mis. "30% dari tarif · Dokter 70% / Perawat 30%".</summary>
    public string? AturanFee { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? Catatan { get; set; }
    /// <summary>MANUAL (dicatat petugas) atau RESEP_RJ (tindakan dari pemeriksaan dokter rawat jalan, dibuat saat bayar).</summary>
    public string Sumber { get; set; } = "MANUAL";
    public string Status { get; set; } = StatusTindakan.Aktif;
    public string? AlasanBatal { get; set; }
    public string? DibatalkanOleh { get; set; }
    public DateTime? DibatalkanPada { get; set; }
    public string? DicatatOlehUserId { get; set; }
    public string DicatatOleh { get; set; } = "";
    public DateTime DicatatPada { get; set; } = DateTime.Now;
    public List<TindakanPetugas> Petugas { get; set; } = [];
    public List<TindakanBhp> Bhp { get; set; } = [];
}

public static class StatusTindakan
{
    public const string Aktif = "AKTIF";
    public const string Batal = "BATAL";
}

/// <summary>Petugas pelaksana satu tindakan beserta jasa medisnya. Fee batal ikut status tindakan.</summary>
public class TindakanPetugas
{
    public int Id { get; set; }
    public int TindakanPasienId { get; set; }
    [JsonIgnore] public TindakanPasien? Tindakan { get; set; }
    public string UserId { get; set; } = "";
    public string Nama { get; set; } = "";
    public string? Email { get; set; }
    /// <summary>Dokter atau Perawat.</summary>
    public string Peran { get; set; } = "";
    public decimal Fee { get; set; }
}

/// <summary>BHP / alkes / obat yang dipakai saat tindakan (kassa, cairan infus, spuit). Stok farmasi berkurang per batch (FEFO).</summary>
public class TindakanBhp
{
    public int Id { get; set; }
    public int TindakanPasienId { get; set; }
    [JsonIgnore] public TindakanPasien? Tindakan { get; set; }
    public int ObatKlinikId { get; set; }
    public string Nama { get; set; } = "";
    public string Satuan { get; set; } = "";
    public int Jumlah { get; set; }
    public decimal Harga { get; set; }
    public string? NoBatch { get; set; }
}

/// <summary>Order pemeriksaan lab untuk pasien IGD / rawat inap. Harga disalin saat diminta; masuk tagihan bila tidak dibatalkan.</summary>
public class LabLayanan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>IGD atau RI.</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public int PemeriksaanLabId { get; set; }
    public string Nama { get; set; } = "";
    public decimal Harga { get; set; }
    public string? Rujukan { get; set; }
    /// <summary>DIMINTA → SELESAI (hasil diisi lab), atau BATAL.</summary>
    public string Status { get; set; } = "DIMINTA";
    public string? Hasil { get; set; }
    public string? Catatan { get; set; }
    public string DimintaOleh { get; set; } = "";
    public DateTime DimintaPada { get; set; } = DateTime.Now;
    public string? DiprosesOleh { get; set; }
    public DateTime? DiprosesPada { get; set; }
    public string? AlasanBatal { get; set; }
}
