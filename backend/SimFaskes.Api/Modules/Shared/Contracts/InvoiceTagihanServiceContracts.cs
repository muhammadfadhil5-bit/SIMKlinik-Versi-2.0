using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Controllers;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Services;

public record InvoiceKlinik(string Nama, string? Alamat, string? Telepon);
public record InvoicePasien(string Nama, string NoRm, DateOnly TanggalLahir, string? Alamat, string? Telepon);
public record InvoicePenjamin(string Nama, string Kategori, string? NomorKartu);
/// <summary>Satu baris invoice. Ditanggung + Pasien = Total. Kunci dipakai untuk pindah ke bayar pasien / kembali ke penjamin.</summary>
public record InvoiceBaris(string Kunci, string Jenis, string Nama, string? Keterangan, decimal Qty, decimal Harga, decimal Ditanggung, decimal Pasien,
    decimal Total, bool Pribadi, bool BisaKePasien, bool BisaKembali, bool NonMedis, bool Menunggu, string? KodeTarif = null);
public record InvoiceGrup(string Nama, List<InvoiceBaris> Baris);
public record InvoiceDto(InvoiceKlinik Klinik, string NoTagihan, string Konteks, int RefId, DateTime Tanggal, string NoKunjungan, string Unit, string? Dokter,
    InvoicePasien Pasien, InvoicePenjamin Penjamin, List<InvoiceGrup> Grup, decimal Subtotal, decimal Diskon, string? Promo, decimal Ditanggung, decimal TotalPasien,
    bool Lunas, DateTime? DibayarPada, string? MetodeBayar, List<BarisStruk> Pembayaran, decimal Kembalian, bool AdaObatMenunggu, string? Catatan);
public record AntreanTagihanDto(string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, string Unit, string Penjamin, DateTime Waktu);
public record TarifNonMedisDto(string Kode, string Nama, decimal Harga);
public record ItemTambahanInput(string KodeTarif, int Jumlah);

/// <summary>
/// Invoice tagihan pasien (rawat jalan, IGD, rawat inap) untuk editor kasir bergaya dokumen dan cetak A4.
/// Angka selalu dihitung server dari rincian tagihan per penjamin (TagihanLayanan) yang sama dengan saat pembayaran.
/// </summary>
