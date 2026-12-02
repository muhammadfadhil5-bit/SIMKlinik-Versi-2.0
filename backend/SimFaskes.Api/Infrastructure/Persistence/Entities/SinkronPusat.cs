using System.Text.Json.Serialization;

namespace SimFaskes.Api.Data;

// Data hasil sinkron dua arah dengan cloud ERP pusat (VPS): status sinkron yang bertahan saat server restart,
// log error sinkron, promo dari pusat, dokumen transfer stok dari pusat, dan stok obat per batch.

/// <summary>Satu baris per cabang: versi data pusat terakhir yang sudah diterapkan dan waktu sinkron terakhir.</summary>
public class StatusSinkronLokal
{
    public int FacilityId { get; set; }
    public int MasterVersion { get; set; }
    public DateTime? TerakhirTarik { get; set; }
    public DateTime? TerakhirKirim { get; set; }
}

/// <summary>Log sinkron yang bisa ditelusuri admin (error, putus/sambung WebSocket, ringkasan tarikan). Disimpan di database lokal.</summary>
public class LogSinkron
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    public DateTime Waktu { get; set; } = DateTime.Now;
    /// <summary>KIRIM (lokal → pusat), TARIK (pusat → lokal), REALTIME (WebSocket).</summary>
    public string Arah { get; set; } = "";
    /// <summary>INFO, PERINGATAN, ERROR.</summary>
    public string Tingkat { get; set; } = "INFO";
    public string Pesan { get; set; } = "";
    public string? Detail { get; set; }
}

/// <summary>Promo/diskon dari tim marketing pusat (hanya dibaca cabang; diterapkan otomatis di kasir selama periode berlaku).</summary>
public class PromoPusat
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Id promo di cloud (unik); dipakai supaya tarikan berulang tidak membuat promo dobel.</summary>
    public string KodePusat { get; set; } = "";
    public string Kode { get; set; } = "";
    public string Nama { get; set; } = "";
    public string? Deskripsi { get; set; }
    /// <summary>Obat (diskon di kasir) atau Layanan (paket layanan: hanya ditampilkan di landing).</summary>
    public string BerlakuUntuk { get; set; } = "Obat";
    /// <summary>Persen atau Nominal.</summary>
    public string JenisDiskon { get; set; } = "Persen";
    public decimal NilaiDiskon { get; set; }
    public decimal HargaPaket { get; set; }
    public decimal MinimalBelanja { get; set; }
    /// <summary>Batas potongan untuk diskon persen (0 = tanpa batas).</summary>
    public decimal MaksimalDiskon { get; set; }
    public DateOnly? Mulai { get; set; }
    public DateOnly? Selesai { get; set; }
    /// <summary>Kode obat pusat yang berlaku, dipisah koma. Kosong + kategori kosong = semua obat.</summary>
    public string KodeObat { get; set; } = "";
    /// <summary>Kategori obat pusat yang berlaku, dipisah koma.</summary>
    public string Kategori { get; set; } = "";
    public bool Aktif { get; set; } = true;
    public DateTime DiperbaruiPada { get; set; } = DateTime.Now;
}

/// <summary>Dokumen transfer stok dari gudang pusat ke cabang ini. Stok baru bertambah setelah petugas mengonfirmasi penerimaan.</summary>
public class TransferMasuk
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Id dokumen di cloud (unik per cabang), dasar idempotensi.</summary>
    public string KodePusat { get; set; } = "";
    public string Nomor { get; set; } = "";
    public string? DibuatPusatPada { get; set; }
    public string? DibuatOleh { get; set; }
    public string? CatatanPusat { get; set; }
    /// <summary>Dikirim (menunggu konfirmasi), Diterima, Diterima Sebagian, Dibatalkan (oleh pusat).</summary>
    public string Status { get; set; } = StatusTransfer.Dikirim;
    public DateTime DiterimaCabangPada { get; set; } = DateTime.Now;
    public DateTime? DikonfirmasiPada { get; set; }
    public string? DikonfirmasiOleh { get; set; }
    public string? CatatanPenerimaan { get; set; }
    public List<TransferMasukItem> Item { get; set; } = [];
}

public class TransferMasukItem
{
    public int Id { get; set; }
    public int TransferMasukId { get; set; }
    [JsonIgnore] public TransferMasuk? Transfer { get; set; }
    public string KodeObat { get; set; } = "";
    public string NamaObat { get; set; } = "";
    public string? Satuan { get; set; }
    public string NoBatch { get; set; } = "";
    public string Kedaluwarsa { get; set; } = "";
    public int JumlahKirim { get; set; }
    public int? JumlahDiterima { get; set; }
    public string? Catatan { get; set; }
}

public static class StatusTransfer
{
    public const string Dikirim = "Dikirim";
    public const string Diterima = "Diterima";
    public const string DiterimaSebagian = "Diterima Sebagian";
    public const string Dibatalkan = "Dibatalkan";
}

/// <summary>
/// Stok obat per batch (farmasi klinik atau apotek). Angka Stok di master obat tetap total; tabel ini mencatat sisa per batch
/// dan kedaluwarsanya. Obat keluar diambil dari batch yang kedaluwarsa paling dulu (FEFO).
/// </summary>
public class StokBatch
{
    public long Id { get; set; }
    public int FacilityId { get; set; }
    public int? ObatKlinikId { get; set; }
    public int? ObatApotekId { get; set; }
    public string NoBatch { get; set; } = "";
    /// <summary>YYYY-MM-DD (kosong bila tidak diketahui; diambil paling akhir).</summary>
    public string? Kedaluwarsa { get; set; }
    public int Sisa { get; set; }
    public DateTime DiterimaPada { get; set; } = DateTime.Now;
    /// <summary>Asal batch: TRANSFER PUSAT, PENERIMAAN, OPNAME, STOK AWAL.</summary>
    public string Sumber { get; set; } = "";
}

/// <summary>
/// Permintaan stok dari cabang ke Gudang Pusat (satu baris per obat). Dibuat Farmasi/Apoteker, dikirim lewat antrean sinkron,
/// statusnya diperbarui dari pusat: Menunggu dikirim → Menunggu Approval Pusat → Dikirim ke Cabang / Ditolak / Menunggu Pembelian → Diterima Cabang.
/// </summary>
public class PermintaanStok
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    /// <summary>Id unik yang dikirim ke pusat (reqId), dasar idempotensi.</summary>
    public string Kode { get; set; } = "";
    public int? ObatKlinikId { get; set; }
    public int? ObatApotekId { get; set; }
    public string KodeObat { get; set; } = "";
    public string NamaObat { get; set; } = "";
    public int Jumlah { get; set; }
    public string? Catatan { get; set; }
    public string Status { get; set; } = StatusPermintaanStok.MenungguKirim;
    public string? CatatanPusat { get; set; }
    public DateTime DibuatPada { get; set; } = DateTime.Now;
    public DateTime? DiperbaruiPada { get; set; }
    public string? OlehUserId { get; set; }
    public string? OlehNama { get; set; }
}

public static class StatusPermintaanStok
{
    public const string MenungguKirim = "Menunggu dikirim";
}
