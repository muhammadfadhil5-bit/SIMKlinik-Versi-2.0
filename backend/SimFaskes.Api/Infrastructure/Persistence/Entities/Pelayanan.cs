using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Data pelayanan klinik yang sebelumnya hanya tersimpan di browser petugas.

/// <summary>Obat di farmasi klinik (berbeda dengan obat apotek). Harga dipakai kasir, stok dikurangi farmasi.</summary>
public class ObatKlinik
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    /// <summary>Kode obat di master pusat (KFA). Nama, satuan, harga mengikuti pusat; cabang hanya mengelola stok.</summary>
    public string? KodePusat { get; set; }
    public string Nama { get; set; } = "";
    /// <summary>Kategori obat di master pusat (dipakai aturan promo).</summary>
    public string? KategoriPusat { get; set; }
    /// <summary>Zat aktif, kekuatan, bentuk sediaan (dari master pusat; kosong → diurai dari nama). Dasar substitusi obat setara di kasir.</summary>
    public string? ZatAktif { get; set; }
    public string? Kekuatan { get; set; }
    public string? BentukSediaan { get; set; }
    /// <summary>Batas stok minimum di cabang ini (0 = tidak diawasi). Di bawahnya muncul peringatan "minta stok ke pusat".</summary>
    public int StokMinimum { get; set; }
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

/// <summary>Tindakan medis rawat jalan yang bisa dipilih dokter dan masuk tagihan (mis. jahit luka, nebulizer, tambal gigi).</summary>
public class TindakanMedis
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    [JsonIgnore] public Facility? Facility { get; set; }
    /// <summary>Kode ICD-9-CM bila ada (untuk klaim BPJS), boleh kosong.</summary>
    public string? Kode { get; set; }
    public string Nama { get; set; } = "";
    public decimal Harga { get; set; }
    /// <summary>Kode tarif di Master Tarif pusat. Bila terisi, nama/harga/aturan jasa medis mengikuti pusat (admin cabang tidak bisa mengubah harga).</summary>
    public string? KodeTarif { get; set; }
    /// <summary>Konteks layanan tempat tindakan ini boleh dipilih: RJ, IGD, RI (dipisah koma). Mengikuti Master Tarif pusat.</summary>
    public string Konteks { get; set; } = KonteksTindakan.Semua;
    /// <summary>True setelah Admin cabang mengatur poli tindakan ini (pemetaan otomatis tidak menimpa lagi).</summary>
    public bool PoliDiaturAdmin { get; set; }
    public List<TindakanPoli> Poli { get; set; } = [];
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
    public decimal Tindakan { get; set; }
    /// <summary>Item non-medis yang ditambahkan kasir (biaya administrasi, materai).</summary>
    public decimal Administrasi { get; set; }
    /// <summary>Potongan promo pusat untuk obat (pasien umum saja).</summary>
    public decimal Diskon { get; set; }
    public string? Promo { get; set; }
    /// <summary>Nilai seluruh layanan (konsultasi + tindakan + lab + obat - diskon).</summary>
    public decimal TotalLayanan { get; set; }
    /// <summary>Uang yang dibayar pasien di kasir. Nol untuk peserta BPJS/asuransi, kecuali item yang dipindah ke tagihan pribadi.</summary>
    public decimal DibayarPasien { get; set; }
    /// <summary>Bagian yang ditagihkan ke penjamin (BPJS / asuransi swasta).</summary>
    public decimal DitanggungPenjamin { get; set; }
    /// <summary>Kembalian (hanya dari bagian tunai) — tidak disimpan, untuk jawaban kasir/struk.</summary>
    [System.ComponentModel.DataAnnotations.Schema.NotMapped] public decimal Kembalian { get; set; }
    public DateTime DibayarPada { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    /// <summary>Shift kasir tempat uang ini diterima.</summary>
    public int? ShiftId { get; set; }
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
    public const string Tindakan = "TINDAKAN";
    /// <summary>Item non-medis dari kasir (biaya administrasi, materai), selalu dibayar pasien.</summary>
    public const string Administrasi = "ADMIN";
}

/// <summary>
/// Pembayaran lab rawat jalan yang dibayar DULU sebelum diperiksa (pasien Umum). Lab baru bisa mengisi hasil setelah lunas;
/// biaya lab ini tidak ditagih lagi di tagihan akhir kunjungan. Rincian per metode ada di baris_pembayaran (Konteks "LAB").
/// </summary>
public class PembayaranLab
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int KunjunganId { get; set; }
    /// <summary>Nomor struk, mis. LAB-A-012-1.</summary>
    public string Nomor { get; set; } = "";
    /// <summary>Id pemeriksaan lab (master) yang dibayar, dipisah koma.</summary>
    public string LabIds { get; set; } = "";
    /// <summary>Rincian (nama · harga) saat dibayar, dipisah baris.</summary>
    public string Rincian { get; set; } = "";
    public string Penjamin { get; set; } = "";
    public decimal Total { get; set; }
    public string MetodeBayar { get; set; } = "";
    public int? ShiftId { get; set; }
    public DateTime DibayarPada { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
}

/// <summary>Riwayat hasil lab rawat jalan yang diperiksa ulang (retest, tanpa biaya): hasil lama tetap tersimpan.</summary>
public class RiwayatHasilLab
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int KunjunganId { get; set; }
    public int PemeriksaanLabId { get; set; }
    public string NamaPemeriksaan { get; set; } = "";
    public string HasilLama { get; set; } = "";
    public string Alasan { get; set; } = "";
    public string OlehNama { get; set; } = "";
    public string? OlehUserId { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
}

/// <summary>
/// Item non-medis yang ditambahkan kasir ke tagihan (mis. biaya administrasi, materai) dari Master Tarif pusat kategori "Administrasi".
/// Selalu dibayar pasien (tidak ditanggung penjamin). Konteks: RJ, IGD, RI. Hanya bisa diubah selama tagihan belum lunas.
/// </summary>
public class ItemTambahanTagihan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public string KodeTarif { get; set; } = "";
    public string Nama { get; set; } = "";
    public decimal Harga { get; set; }
    public int Jumlah { get; set; } = 1;
    public string? OlehUserId { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
}
