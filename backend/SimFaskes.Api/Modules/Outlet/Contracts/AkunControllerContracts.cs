using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record AkunDto(string Id, string Nama, string UserName, List<string> Peran, bool Aktif, bool DariHr, bool WajibGantiPassword,
    bool Terkunci, string? DiresetOleh, DateTime? DiresetPada, bool BolehReset, bool BolehUbah, bool PunyaPassword = true);
public record HasilReset(string Nama, string UserName, string PasswordSementara);
public record AkunBaruRequest(
    [Required(ErrorMessage = "Isi username."), RegularExpression(@"^[a-zA-Z0-9._@-]{3,50}$", ErrorMessage = "Username 3-50 huruf/angka (boleh . _ - @).")] string UserName,
    [Required(ErrorMessage = "Isi nama lengkap."), StringLength(150, MinimumLength = 3)] string Nama,
    [Required] List<string> Peran);
public record UbahPeranRequest([Required] List<string> Peran);
public record UbahAktifRequest(bool Aktif);

/// <summary>
/// Akun pegawai cabang, dikelola ADMIN CABANG (bukan kepala klinik). Dua sumber akun:
/// - Akun dari HR pusat (ErpUserId terisi): peran & status diatur HR di cloud ERP; admin cabang hanya bisa reset password.
/// - Akun lokal (dibuat admin cabang): admin cabang bisa menambah, mengatur peran, menonaktifkan, dan reset password.
/// Admin cabang tidak bisa memberi/mengubah peran Admin, tidak bisa mereset akun Admin (diatur SuperAdmin pusat), dan
/// hanya melihat akun cabangnya sendiri. Semua aksi tercatat di audit log.
/// </summary>
