using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record KunjunganRequest(
    int PasienId, int PoliId, int DokterId,
    [Required(ErrorMessage = "Penjamin wajib dipilih.")] [StringLength(50)] string Penjamin,
    [StringLength(500)] string? Keluhan,
    // Opsional: rujukan masuk & nomor SEP (simulasi).
    [StringLength(150)] string? AsalRujukan = null,
    [StringLength(40)] string? NoRujukan = null,
    [StringLength(30)] string? NoSep = null);

public record BookingRequest(
    [Required] [StringLength(150, MinimumLength = 3, ErrorMessage = "Nama minimal 3 huruf.")] string Nama,
    [Required] [RegularExpression(@"^\d{16}$", ErrorMessage = "NIK harus 16 digit angka.")] string Nik,
    DateOnly TanggalLahir,
    [Required] [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP harus 10 sampai 13 digit.")] string NoHp,
    int PoliId, int DokterId,
    [Required] [StringLength(50)] string Penjamin,
    [StringLength(500)] string? Keluhan,
    DateOnly TanggalJanji,
    [Required] [StringLength(5)] string JamJanji,
    [StringLength(50)] string? Metode);

public record UbahStatusRequest([Required] string Status);

public record RiwayatDto(string Status, string Jam);

public record KunjunganDto(
    int Id, string Tiket, DateOnly Tanggal, int PasienId, string Nama, string Rm, string Alergi,
    int PoliId, int DokterId, string Penjamin, string Status, string Jam, string Keluhan,
    string? JamJanji, string? Metode, List<RiwayatDto> Riwayat,
    string? AsalRujukan = null, string? NoRujukan = null, string? NoSep = null, DateOnly? TglLahir = null,
    string? KodeBooking = null, bool BelumKonfirmasi = false);

/// <summary>Hasil booking online. Tiket berisi kode booking (BK-xxxxx); nomor antrean diberikan saat pasien konfirmasi datang.</summary>
public record TiketDto(string Tiket, DateOnly Tanggal, string? JamJanji, string? Metode, bool Reservasi = true);
/// <summary>Isi tiket antrean yang dicetak di loket (kertas printer thermal).</summary>
public record TiketCetakDto(string Tiket, string KodeFasilitas, string NamaFasilitas, string? AlamatFasilitas, DateOnly Tanggal, DateTime Waktu,
    string NamaPasien, string Rm, string Poli, string? Dokter, string Penjamin, int Didepan, string? KodeBooking, string? JamJanji, string? PortalUrl);
