using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record MasterTindakanDto(int Id, string? Kode, string? KodeTarif, string Nama, decimal Tarif, string AturanFee, string Konteks = "", List<string>? Poli = null);
public record PetugasTindakanDto(string UserId, string Nama, string Peran, decimal Fee);
public record BhpTindakanDto(int ObatId, string Nama, string Satuan, int Jumlah, decimal Harga, string? NoBatch);
public record TindakanPasienDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string NamaTindakan, string? KodeTarif, decimal Tarif, int Jumlah,
    decimal TotalFee, string? AturanFee, DateTime Waktu, string? Catatan, string Sumber, string Status, string? AlasanBatal, string? DibatalkanOleh,
    string DicatatOleh, List<PetugasTindakanDto> Petugas, List<BhpTindakanDto> Bhp, decimal Subtotal);
public record PetugasTindakanRequest([Required] string UserId, [RegularExpression("^(Dokter|Perawat)$")] string Peran);
public record BhpTindakanRequest(int ObatId, [Range(1, 1000, ErrorMessage = "Jumlah BHP 1 sampai 1000.")] int Jumlah);
public record CatatTindakanRequest([Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId, int TindakanId,
    [Range(1, 50, ErrorMessage = "Jumlah tindakan 1 sampai 50.")] int Jumlah, DateTime? Waktu,
    [Required, MinLength(1, ErrorMessage = "Pilih minimal satu petugas pelaksana.")] List<PetugasTindakanRequest> Petugas,
    List<BhpTindakanRequest>? Bhp, [StringLength(500)] string? Catatan);
public record BatalTindakanRequest([Required(ErrorMessage = "Tulis alasan pembatalan."), StringLength(300)] string Alasan);

/// <summary>
/// Catatan tindakan pasien (rawat jalan & kontrol pasca operasi, IGD, rawat inap): jenis tindakan dari Master Tindakan (tarif pusat),
/// waktu, petugas pelaksana (bisa beberapa dokter/perawat), BHP yang dipakai, catatan. Tindakan masuk tagihan pasien dan
/// menghasilkan jasa medis tiap petugas. Batal/koreksi: tagihan & fee batal, stok BHP kembali, audit log.
/// </summary>
