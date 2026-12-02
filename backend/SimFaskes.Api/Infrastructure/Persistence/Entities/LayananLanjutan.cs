using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Layanan lanjutan server lokal klinik: riwayat stok farmasi (opname & penerimaan), informed consent,
// IGD, dan rawat inap. Versi dasar: cukup untuk alur kerja harian, belum selengkap SIMRS.
// IGD dan rawat inap sengaja TIDAK memakai tabel kunjungan rawat jalan, supaya halaman antrean,
// triage, dokter, dan kasir rawat jalan tidak berubah.

/// <summary>Setiap perubahan stok obat farmasi klinik: penerimaan, keluar karena resep, dan penyesuaian opname.</summary>
public class MutasiStok
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Obat farmasi klinik (null untuk kartu stok apotek).</summary>
    public int? ObatKlinikId { get; set; }
    [JsonIgnore] public ObatKlinik? Obat { get; set; }
    /// <summary>Obat apotek (null untuk kartu stok farmasi klinik).</summary>
    public int? ObatApotekId { get; set; }
    [JsonIgnore] public ObatApotek? ObatApotek { get; set; }
    /// <summary>Batch yang bergerak, mis. "BCH-01×5, BCH-02×3" (FEFO).</summary>
    public string? NoBatch { get; set; }
    /// <summary>MASUK (penerimaan barang), KELUAR_RESEP (diserahkan farmasi), OPNAME (penyesuaian hitung fisik).</summary>
    public string Jenis { get; set; } = "";
    /// <summary>Perubahan jumlah: positif = bertambah, negatif = berkurang.</summary>
    public int Jumlah { get; set; }
    public int StokSesudah { get; set; }
    public string? Keterangan { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public string? OlehNama { get; set; }
}

public static class JenisMutasi
{
    public const string Masuk = "MASUK";
    public const string KeluarResep = "KELUAR_RESEP";
    public const string Opname = "OPNAME";
    public const string TransferPusat = "TRANSFER_PUSAT";
    public const string KeluarJual = "KELUAR_JUAL";
    public const string KembaliBatal = "KEMBALI_BATAL";
    /// <summary>Penyesuaian stok manual dengan alasan (koreksi salah input, rusak, hilang).</summary>
    public const string Koreksi = "KOREKSI";
    public const string ReturJual = "RETUR_JUAL";
    public const string ReturPusat = "RETUR_PUSAT";
    public const string Racik = "RACIK";
    /// <summary>BHP/obat dipakai langsung saat tindakan (IGD, rawat inap, rawat jalan).</summary>
    public const string PakaiTindakan = "PAKAI_TINDAKAN";
}

/// <summary>Persetujuan / penolakan tindakan medis (informed consent) untuk rawat jalan, IGD, atau rawat inap.</summary>
public class InformedConsent
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    /// <summary>RJ (rawat jalan), IGD, atau RI (rawat inap).</summary>
    public string Konteks { get; set; } = "";
    /// <summary>Id kunjungan rawat jalan / IGD / rawat inap sesuai Konteks.</summary>
    public int RefId { get; set; }
    public string Tindakan { get; set; } = "";
    public string PenjelasanRisiko { get; set; } = "";
    /// <summary>SETUJU atau MENOLAK.</summary>
    public string Keputusan { get; set; } = "";
    public string NamaPenandatangan { get; set; } = "";
    /// <summary>Pasien sendiri, suami/istri, orang tua, anak, wali.</summary>
    public string Hubungan { get; set; } = "";
    public string? Saksi { get; set; }
    public string DokterNama { get; set; } = "";
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
}

/// <summary>Kunjungan Instalasi Gawat Darurat.</summary>
public class KunjunganIgd
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public DateOnly Tanggal { get; set; }
    public string Nomor { get; set; } = "";          // G-001
    public DateTime Datang { get; set; } = DateTime.Now;
    public string Penjamin { get; set; } = "";
    public string? CaraDatang { get; set; }           // Sendiri, diantar keluarga, ambulans, rujukan
    public string KeluhanUtama { get; set; } = "";

    // Triase (perawat/dokter): MERAH (gawat darurat), KUNING (darurat tidak gawat), HIJAU (tidak darurat), HITAM (meninggal)
    public string? Triase { get; set; }
    public string? Tensi { get; set; }
    public string? Nadi { get; set; }
    public string? Napas { get; set; }
    public string? Suhu { get; set; }
    public string? SpO2 { get; set; }
    public string? Gcs { get; set; }
    public DateTime? WaktuTriase { get; set; }

    // Penanganan dokter
    public int? DokterId { get; set; }
    [JsonIgnore] public Dokter? Dokter { get; set; }
    public string? Anamnesis { get; set; }
    public string? Tindakan { get; set; }
    public string? Terapi { get; set; }
    public string? DiagnosisKerja { get; set; }
    /// <summary>PULANG, RAWAT_INAP, RUJUK, MENINGGAL.</summary>
    public string? Disposisi { get; set; }
    public string? CatatanDisposisi { get; set; }
    public DateTime? WaktuDisposisi { get; set; }
    public int? RawatInapId { get; set; }

    /// <summary>TRIASE → PENANGANAN → MENUNGGU_BAYAR → SELESAI.</summary>
    public string Status { get; set; } = StatusIgd.Triase;
    public decimal Biaya { get; set; }
    public decimal DibayarPasien { get; set; }
    public string? MetodeBayar { get; set; }
    public DateTime? DibayarPada { get; set; }
    /// <summary>Shift kasir tempat uang ini diterima.</summary>
    public int? ShiftId { get; set; }
    public List<CatatanIgd> Catatan { get; set; } = [];
    /// <summary>Total obat dari farmasi (permintaan yang sudah diserahkan), diisi saat dibayar. Biaya = jasa IGD.</summary>
    public decimal BiayaObat { get; set; }
    /// <summary>Tindakan (Master Tindakan) + BHP yang dipakai, diisi saat dibayar.</summary>
    public decimal BiayaTindakan { get; set; }
    /// <summary>Pemeriksaan lab IGD yang tidak dibatalkan, diisi saat dibayar.</summary>
    public decimal BiayaLab { get; set; }
    /// <summary>Nama penjamin (mis. Prudential) dan nomor kartu/polis; Penjamin = kategorinya.</summary>
    public string? NamaPenjamin { get; set; }
    public string? NoKartuPenjamin { get; set; }
    /// <summary>Bagian tagihan yang ditanggung penjamin, dihitung saat dibayar.</summary>
    public decimal DitanggungPenjamin { get; set; }
}

/// <summary>
/// Permintaan obat dari dokter untuk pasien IGD atau rawat inap. Farmasi menyerahkan (stok berkurang, tercatat di kartu stok),
/// lalu obat yang diserahkan masuk tagihan IGD / rawat inap. Harga disalin saat diminta supaya tagihan tidak berubah bila harga master diubah.
/// </summary>
public class ResepLayanan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>IGD (RefId = kunjungan IGD) atau RI (RefId = rawat inap).</summary>
    public string Konteks { get; set; } = "";
    public int RefId { get; set; }
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public int ObatKlinikId { get; set; }
    public string NamaObat { get; set; } = "";
    public int Jumlah { get; set; }
    public string Aturan { get; set; } = "";
    public decimal Harga { get; set; }
    public string Status { get; set; } = StatusResepLayanan.Diminta;
    /// <summary>Diisi bila dokter tetap meminta obat walau cocok dengan alergi pasien.</summary>
    public string? PeringatanAlergi { get; set; }
    public string DimintaOleh { get; set; } = "";
    public DateTime DimintaPada { get; set; } = DateTime.Now;
    public string? DiprosesOleh { get; set; }
    public DateTime? DiprosesPada { get; set; }
    public string? AlasanBatal { get; set; }
    /// <summary>Nama racikan (mis. "Racikan 1 · Puyer 10 bungkus"); obat dengan nama racikan sama diracik bersama. Null = obat biasa.</summary>
    public string? Racikan { get; set; }
    /// <summary>BHP / alkes (kassa, cairan infus, spuit) yang diminta dari farmasi, bukan obat resep.</summary>
    public bool Bhp { get; set; }
}

public static class StatusResepLayanan
{
    public const string Diminta = "DIMINTA";
    public const string Diserahkan = "DISERAHKAN";
    public const string Batal = "BATAL";
}

/// <summary>
/// Catatan berwaktu selama pasien di IGD: observasi tanda vital berkala dan tindakan keperawatan
/// (pasang infus, oksigen, kateter, dll.), dicatat perawat atau dokter beserta nama dan jamnya.
/// </summary>
public class CatatanIgd
{
    public long Id { get; set; }
    public int KunjunganIgdId { get; set; }
    [JsonIgnore] public KunjunganIgd? KunjunganIgd { get; set; }
    public string Profesi { get; set; } = "";         // Perawat, Dokter
    public string? Tensi { get; set; }
    public string? Nadi { get; set; }
    public string? Napas { get; set; }
    public string? Suhu { get; set; }
    public string? SpO2 { get; set; }
    public string? Gcs { get; set; }
    public string? Tindakan { get; set; }
    public string? Keterangan { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
}

public static class StatusIgd
{
    public const string Triase = "TRIASE";
    public const string Penanganan = "PENANGANAN";
    public const string MenungguBayar = "MENUNGGU_BAYAR";
    public const string Selesai = "SELESAI";
}

/// <summary>Kamar rawat inap.</summary>
public class Kamar
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    public string Kelas { get; set; } = "";           // VIP, Kelas 1, Kelas 2, Kelas 3
    /// <summary>Tarif per hari mengikuti tarif pusat (kategori Kamar) yang ditautkan lewat KodeTarif.</summary>
    public decimal TarifPerHari { get; set; }
    /// <summary>Kode tarif kamar di Master Tarif pusat (menentukan kelas dan tarif per hari).</summary>
    public string? KodeTarif { get; set; }
    public int JumlahBed { get; set; }
    public bool Aktif { get; set; } = true;
}

/// <summary>Satu episode rawat inap (admisi sampai pulang).</summary>
public class RawatInap
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";           // RI-2611-0001
    public int PasienId { get; set; }
    [JsonIgnore] public Pasien? Pasien { get; set; }
    public int KamarId { get; set; }
    [JsonIgnore] public Kamar? Kamar { get; set; }
    public int NomorBed { get; set; }
    /// <summary>Dokter penanggung jawab pasien (DPJP).</summary>
    public int? DokterId { get; set; }
    [JsonIgnore] public Dokter? Dokter { get; set; }
    public string Penjamin { get; set; } = "";
    public string AsalMasuk { get; set; } = "";       // IGD, Poli, Rujukan
    public int? KunjunganIgdId { get; set; }
    /// <summary>Kunjungan poli asal bila dokter poli langsung merawat-inapkan pasien.</summary>
    public int? KunjunganRawatJalanId { get; set; }
    public string DiagnosisMasuk { get; set; } = "";
    public DateTime Masuk { get; set; } = DateTime.Now;
    public DateTime? Keluar { get; set; }
    /// <summary>DIRAWAT → MENUNGGU_BAYAR → PULANG.</summary>
    public string Status { get; set; } = StatusInap.Dirawat;
    public string? CaraPulang { get; set; }           // Sembuh, Membaik, Rujuk, Atas permintaan sendiri, Meninggal
    public string? DiagnosisAkhir { get; set; }
    public string? RingkasanPulang { get; set; }
    public string? InstruksiPulang { get; set; }
    public decimal BiayaKamar { get; set; }
    public decimal BiayaVisite { get; set; }
    /// <summary>Waktu pelunasan di kasir (dipakai laporan dan aturan koreksi pembayaran di hari yang sama).</summary>
    public DateTime? DibayarPada { get; set; }
    /// <summary>Shift kasir tempat uang ini diterima.</summary>
    public int? ShiftId { get; set; }
    /// <summary>Obat dari farmasi selama dirawat (permintaan yang sudah diserahkan), dihitung saat pasien pulang.</summary>
    public decimal BiayaObat { get; set; }
    /// <summary>Tindakan selama dirawat (tarif snapshot), BHP yang dipakai saat tindakan/diminta dari farmasi, dan lab.</summary>
    public decimal BiayaTindakan { get; set; }
    public decimal BiayaBhp { get; set; }
    public decimal BiayaLab { get; set; }
    public decimal Total { get; set; }
    public List<SegmenKamar> Segmen { get; set; } = [];
    /// <summary>Penjamin per rentang waktu (multi-penjamin). Kosong = data lama: seluruh episode memakai Penjamin.</summary>
    public List<PeriodePenjaminInap> PeriodePenjamin { get; set; } = [];
    /// <summary>Nama penjamin saat ini (mis. Prudential) dan nomor kartu/polis; Penjamin = kategorinya.</summary>
    public string? NamaPenjamin { get; set; }
    public string? NoKartuPenjamin { get; set; }
    /// <summary>Bagian tagihan yang ditanggung penjamin (BPJS/asuransi), dihitung saat pelunasan.</summary>
    public decimal DitanggungPenjamin { get; set; }
    public decimal DibayarPasien { get; set; }
    public string? MetodeBayar { get; set; }
    public List<CatatanInap> Catatan { get; set; } = [];
}

public static class StatusInap
{
    public const string Dirawat = "DIRAWAT";
    public const string MenungguBayar = "MENUNGGU_BAYAR";
    public const string Pulang = "PULANG";
}

/// <summary>Catatan perkembangan pasien terintegrasi (CPPT) atau visite dokter, format SOAP.</summary>
public class CatatanInap
{
    public long Id { get; set; }
    public int RawatInapId { get; set; }
    [JsonIgnore] public RawatInap? RawatInap { get; set; }
    /// <summary>CPPT atau VISITE (visite dokter, masuk tagihan dan honor dokter).</summary>
    public string Jenis { get; set; } = "CPPT";
    public string Profesi { get; set; } = "";         // Dokter, Perawat
    public string? Subjektif { get; set; }
    public string? Objektif { get; set; }
    public string? Asesmen { get; set; }
    public string? Rencana { get; set; }
    public string? Instruksi { get; set; }
    public string? Keterangan { get; set; }           // misalnya pindah kamar
    /// <summary>Tarif visite saat dicatat (snapshot dari Master Tarif pusat kategori Visite).</summary>
    public decimal Tarif { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
}
