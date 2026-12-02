using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatKlinikDto(int Id, string Nama, string Satuan, decimal Harga, int Stok, string? Batch, string? Kedaluwarsa);
public record LabDto(int Id, string Nama, decimal Harga, string? Rujukan);
public record TindakanDto(int Id, string? Kode, string Nama, decimal Harga);
public record BayarRequest(string? Metode, List<BarisBayarInput>? Pembayaran = null);
public record PembayaranDto(int KunjunganId, string Penjamin, string MetodeBayar, decimal Konsultasi, decimal Lab, decimal Obat,
    decimal TotalLayanan, decimal DibayarPasien, List<ItemTagihan> Item, decimal Tindakan = 0, decimal Diskon = 0, string? Promo = null, decimal DitanggungPenjamin = 0, decimal Kembalian = 0);
public record PromoTagihanDto(decimal Diskon, string? Promo);
public record ItemTagihan(string Jenis, string Nama, decimal Harga, int Jumlah);
public record LabBayarDto(int Id, string Nama, decimal Harga);
public record TagihanLabDto(int KunjunganId, string Penjamin, bool Ditanggung, List<LabBayarDto> Lab, decimal Total, List<PembayaranLabDto> Riwayat);
public record PembayaranLabDto(int Id, string Nomor, decimal Total, string MetodeBayar, DateTime DibayarPada);
/// <summary>Alasan periksa ulang (wajib, min. 3 huruf; divalidasi di PelayananService.PeriksaUlangAsync).</summary>
public record PeriksaUlangRequest(string? Alasan);
public record RiwayatHasilLabDto(int PemeriksaanLabId, string Nama, string HasilLama, string Alasan, string Oleh, DateTime Waktu);

// Data pelayanan klinik di server (sebelumnya di browser): master obat dan lab, detail pelayanan,
// pembayaran kasir, dan penyerahan obat. Data dibatasi ke klinik tempat petugas bertugas.
// Owner tidak diberi akses ke detail pelayanan karena berisi data medis pasien.
