using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Modul apotek lanjutan: shift kasir, retur (penjualan & ke gudang pusat), peracikan, pengaturan apotek, dan catatan SIPNAP terkirim.
// Semua perubahan stok tetap lewat StokBatchService (batch + FEFO) dan tercatat di kartu stok (tabel mutasi_stok).

/// <summary>Shift kasir apotek. Satu kasir hanya boleh punya satu shift terbuka; penjualan & retur wajib di dalam shift.</summary>
public class ShiftKasir
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string UserId { get; set; } = "";
    public string UserNama { get; set; } = "";
    public DateTime DibukaPada { get; set; } = DateTime.Now;
    public decimal ModalAwal { get; set; }
    public DateTime? DitutupPada { get; set; }
    /// <summary>Uang fisik di laci saat tutup (dihitung kasir).</summary>
    public decimal? UangFisik { get; set; }
    // Ringkasan dihitung server saat tutup (disimpan supaya laporan lama tidak berubah).
    public decimal TotalTunai { get; set; }
    public decimal TotalQris { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal ReturTunai { get; set; }
    /// <summary>Modal awal + penjualan tunai − retur tunai.</summary>
    public decimal KasSeharusnya { get; set; }
    /// <summary>Uang fisik − kas seharusnya (negatif = kurang).</summary>
    public decimal Selisih { get; set; }
    public int JumlahTransaksi { get; set; }
    public string? Catatan { get; set; }
    /// <summary>Rincian per metode bayar saat tutup (JSON), supaya laporan lama tidak berubah.</summary>
    public string? RincianMetode { get; set; }
    public bool Terbuka => DitutupPada is null;
}

/// <summary>Retur penjualan dari pasien berdasarkan struk asal. Uang dikembalikan dengan metode bayar asal, dari kas shift.</summary>
public class ReturPenjualan
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";            // RTJ-261130-0001
    public int PenjualanId { get; set; }
    [JsonIgnore] public PenjualanApotek? Penjualan { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string Alasan { get; set; } = "";
    public decimal TotalRefund { get; set; }
    public string MetodeBayar { get; set; } = "";
    public int? ShiftId { get; set; }
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
    public List<ReturPenjualanItem> Item { get; set; } = [];
}

public class ReturPenjualanItem
{
    public int Id { get; set; }
    public int ReturPenjualanId { get; set; }
    [JsonIgnore] public ReturPenjualan? Retur { get; set; }
    public int PenjualanItemId { get; set; }
    public int ObatId { get; set; }
    public string NamaObat { get; set; } = "";
    public int Jumlah { get; set; }
    /// <summary>BAIK = kembali ke stok (batch asal); RUSAK = tidak dijual lagi (stok tidak bertambah).</summary>
    public string Kondisi { get; set; } = "BAIK";
    public decimal Refund { get; set; }
    public string? NoBatch { get; set; }
}

/// <summary>Retur obat dari apotek ke Gudang Pusat (rusak, mendekati/lewat kedaluwarsa, salah kirim). Dikirim lewat antrean sinkron.</summary>
public class ReturPusat
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Nomor { get; set; } = "";            // RTP-261130-0001
    public DateTime Waktu { get; set; } = DateTime.Now;
    public string Alasan { get; set; } = "";
    public string? OlehUserId { get; set; }
    public string OlehNama { get; set; } = "";
    public List<ReturPusatItem> Item { get; set; } = [];
}

public class ReturPusatItem
{
    public int Id { get; set; }
    public int ReturPusatId { get; set; }
    [JsonIgnore] public ReturPusat? Retur { get; set; }
    public int ObatId { get; set; }
    public string KodeObat { get; set; } = "";
    public string NamaObat { get; set; } = "";
    public string NoBatch { get; set; } = "";
    public string? Kedaluwarsa { get; set; }
    public int Jumlah { get; set; }
}

/// <summary>Racikan dalam satu penjualan (puyer/kapsul). Bahan-bahannya tercatat sebagai item penjualan dengan kolom Racikan terisi.</summary>
public class PenjualanRacikan
{
    public int Id { get; set; }
    public int PenjualanId { get; set; }
    [JsonIgnore] public PenjualanApotek? Penjualan { get; set; }
    public string Nama { get; set; } = "";             // mis. "Racikan 1"
    public string Bentuk { get; set; } = "Puyer";      // Puyer / Kapsul
    public int JumlahBungkus { get; set; }
    public decimal TarifPerBungkus { get; set; }
    public decimal BiayaRacik { get; set; }
    public string? AturanPakai { get; set; }
}

/// <summary>Pengaturan apotek per cabang. Tarif racik disalin dari Master Tarif pusat (sinkron), tidak bisa diubah apotek.</summary>
public class PengaturanApotek
{
    public int FacilityId { get; set; }
    /// <summary>Batas hari peringatan obat mendekati kedaluwarsa (diatur Admin cabang).</summary>
    public int PeringatanEdHari { get; set; } = 90;
    /// <summary>Tarif jasa racik per bungkus/kapsul dari pusat. 0 = belum ada tarif dari pusat (peracikan ditolak).</summary>
    public decimal TarifRacik { get; set; }
    public string? KodeTarifRacik { get; set; }
}

/// <summary>Catatan SIPNAP bulanan yang sudah dimasukkan ke antrean kiriman ke pusat (otomatis atau manual).</summary>
public class SipnapTerkirim
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public string Bulan { get; set; } = "";            // yyyy-MM
    public DateTime DikirimPada { get; set; } = DateTime.Now;
    public bool Otomatis { get; set; }
    public string? OlehNama { get; set; }
    public int JumlahObat { get; set; }
}
