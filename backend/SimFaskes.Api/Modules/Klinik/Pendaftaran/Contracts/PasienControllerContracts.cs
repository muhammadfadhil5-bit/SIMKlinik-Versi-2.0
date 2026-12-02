using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record PasienRequest(
    [Required(ErrorMessage = "Nama wajib diisi.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Nama minimal 3 huruf.")]
    string Nama,

    [Required(ErrorMessage = "NIK wajib diisi.")]
    [RegularExpression(@"^\d{16}$", ErrorMessage = "NIK harus 16 digit angka.")]
    string Nik,

    DateOnly TanggalLahir,

    [Required(ErrorMessage = "Nomor HP wajib diisi.")]
    [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP harus 10 sampai 13 digit.")]
    string NoHp,

    [StringLength(200)] string? Alergi = null,

    // Data tambahan, semuanya opsional (sementara, menunggu keputusan klinik kolom mana yang wajib).
    [RegularExpression("^[LP]$", ErrorMessage = "Jenis kelamin L atau P.")] string? JenisKelamin = null,
    [StringLength(300)] string? Alamat = null,
    [RegularExpression(@"^\d{13}$", ErrorMessage = "Nomor kartu BPJS harus 13 digit.")] string? NoBpjs = null,
    [StringLength(150)] string? KontakKeluargaNama = null,
    [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP keluarga harus 10 sampai 13 digit.")] string? KontakKeluargaHp = null,
    [StringLength(20)] string? IhsNumber = null);

public record PasienDto(int Id, string Rm, string Nama, string Nik, DateOnly TglLahir, string Hp, string Alergi,
    string? JenisKelamin = null, string? Alamat = null, string? NoBpjs = null,
    string? KontakKeluargaNama = null, string? KontakKeluargaHp = null, string? IhsNumber = null, bool BelumLengkap = false)
{
    public static PasienDto Dari(Pasien p) => new(p.Id, p.NoRm, p.Nama, p.Nik ?? "", p.TanggalLahir, p.NoHp, p.Alergi ?? "-",
        p.JenisKelamin, p.Alamat, p.NoBpjs, p.KontakKeluargaNama, p.KontakKeluargaHp, p.IhsNumber, p.DataBelumLengkap);
}

public record GabungRequest(int KeId);
/// <summary>Pasien hasil gabungan, jumlah catatan riwayat yang dipindah, dan nomor RM darurat yang sudah tidak dipakai.</summary>
public record GabungHasil(PasienDto Pasien, int RiwayatDipindah, string RmLama);
