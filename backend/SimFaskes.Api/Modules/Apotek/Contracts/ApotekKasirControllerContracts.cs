using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ItemJual(int ObatId, int Jumlah);
public record DataResepJual([StringLength(50)] string? NoResep, [StringLength(150)] string? Dokter,
    [StringLength(150)] string? NamaPasien, [StringLength(300)] string? AlamatPasien);
/// <summary>Racikan dari resep: bahan (jumlah total tiap obat) dibagi menjadi JumlahBungkus puyer/kapsul. Biaya racik = tarif pusat × bungkus.</summary>
public record RacikanJual([Required(ErrorMessage = "Isi nama racikan."), StringLength(60)] string Nama,
    [RegularExpression("^(Puyer|Kapsul)$", ErrorMessage = "Bentuk racikan Puyer atau Kapsul.")] string Bentuk,
    [Range(1, 200, ErrorMessage = "Jumlah bungkus/kapsul 1 sampai 200.")] int JumlahBungkus, [StringLength(150)] string? AturanPakai,
    [Required] List<ItemJual> Bahan);
public record JualRequest(List<ItemJual>? Item, [RegularExpression("^(TUNAI|QRIS|DEBIT)$")] string? MetodeBayar,
    decimal? Dibayar, [StringLength(150)] string? NamaPembeli, DataResepJual? Resep, List<RacikanJual>? Racikan = null, List<BarisBayarInput>? Pembayaran = null);
/// <summary>Satu baris pembayaran di struk (split payment).</summary>
public record BarisStruk(string Metode, string Label, decimal Nominal, decimal Diterima, decimal Kembalian, string? NoReferensi);
public record ItemStruk(string NamaObat, string Kategori, decimal Harga, int Jumlah, decimal Subtotal, int Id = 0, string? Racikan = null, int Diretur = 0);
public record RacikanStruk(string Nama, string Bentuk, int JumlahBungkus, string? AturanPakai, decimal BiayaRacik);
public record ShiftDto(int Id, string UserNama, DateTime DibukaPada, decimal ModalAwal, DateTime? DitutupPada, decimal? UangFisik, decimal TotalTunai,
    decimal TotalQris, decimal TotalDebit, decimal ReturTunai, decimal KasSeharusnya, decimal Selisih, int JumlahTransaksi, string? Catatan, bool Terbuka,
    List<RincianMetode>? Rincian = null);
public record BukaShiftRequest([Range(0, 100_000_000, ErrorMessage = "Modal awal 0 sampai 100 juta.")] decimal ModalAwal);
public record TutupShiftRequest([Range(0, 1_000_000_000)] decimal UangFisik, [StringLength(300)] string? Catatan);
public record ItemRetur(int ItemId, [Range(1, 100_000)] int Jumlah, [RegularExpression("^(BAIK|RUSAK)$", ErrorMessage = "Kondisi BAIK atau RUSAK.")] string Kondisi);
public record ReturJualRequest(int PenjualanId, [Required] List<ItemRetur> Item,
    [Required(ErrorMessage = "Alasan retur wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record ReturJualDto(int Id, string Nomor, string NomorPenjualan, DateTime Waktu, string Alasan, decimal TotalRefund, string MetodeBayar, string OlehNama,
    List<ReturJualItemDto> Item);
public record ReturJualItemDto(string NamaObat, int Jumlah, string Kondisi, decimal Refund, string? NoBatch);
public record StrukDto(int Id, string Nomor, DateTime Waktu, string NamaApotek, string? AlamatApotek, decimal Total, string MetodeBayar,
    decimal Dibayar, decimal Kembalian, string? NamaPembeli, string? NoResep, string? DokterPenulis, string? NamaPasien, string Kasir, List<ItemStruk> Item,
    decimal Subtotal = 0, decimal Diskon = 0, string? Promo = null, decimal BiayaRacik = 0, List<RacikanStruk>? Racikan = null, List<BarisStruk>? Pembayaran = null);
public record HitungJualRequest(List<ItemJual>? Item, List<RacikanJual>? Racikan = null);
public record HasilHitung(decimal Subtotal, decimal Diskon, string? Promo, decimal Total, decimal BiayaRacik = 0, decimal TarifRacik = 0);
public record RingkasanHarian(int JumlahTransaksi, decimal Total, Dictionary<string, decimal> PerMetode, List<StrukDto> Transaksi);

public record RegisterDto(long Id, int ObatId, string Obat, string Kategori, DateTime Waktu, string Jenis, int Jumlah, int Saldo,
    string? NoDokumen, string? Dokter, string? NamaPasien, string? AlamatPasien, string? Keterangan, string Oleh);
public record ObatTerkendaliDto(int Id, string Nama, string Kategori, string Satuan, int Stok, int SaldoRegister);
public record TerimaTerkendaliRequest(int ObatId, [Range(1, 100_000, ErrorMessage = "Jumlah minimal 1.")] int Jumlah,
    [Required(ErrorMessage = "Isi nomor faktur / surat pesanan."), StringLength(50)] string NoFaktur,
    [Required(ErrorMessage = "Isi nama pemasok (PBF)."), StringLength(150)] string Pemasok,
    [Required(ErrorMessage = "Isi nomor batch."), StringLength(50)] string NoBatch,
    [Required(ErrorMessage = "Isi tanggal kedaluwarsa."), RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Kedaluwarsa format YYYY-MM-DD.")] string Kedaluwarsa);
public record RekapBulanan(int ObatId, string Obat, string Kategori, string Satuan, int SaldoAwal, int Masuk, int Keluar, int Penyesuaian, int SaldoAkhir);

/// <summary>
/// Kasir apotek: penjualan langsung di toko (OTC dan dengan resep) beserta struk.
/// Obat keras/narkotika/psikotropika wajib data resep; narkotika & psikotropika juga mencatat alamat pasien di buku register.
/// Stok berkurang aman (dicek di database), penjualan dikirim ke cloud ERP sebagai pendapatan apotek.
/// </summary>
