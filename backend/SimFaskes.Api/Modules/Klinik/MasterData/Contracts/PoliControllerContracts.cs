using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record PoliRequest(
    [Required(ErrorMessage = "Kode wajib diisi.")]
    [StringLength(10, ErrorMessage = "Kode maksimal 10 karakter.")]
    string Kode,

    [Required(ErrorMessage = "Nama wajib diisi.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Nama harus 3 sampai 100 karakter.")]
    string Nama,

    [Required(ErrorMessage = "Huruf antrean wajib diisi.")]
    [RegularExpression("^[A-Za-z]$", ErrorMessage = "Huruf antrean harus satu huruf.")]
    string Prefix,

    [Range(typeof(decimal), "1", "9999999999", ErrorMessage = "Tarif harus lebih dari 0.")]
    decimal Tarif,

    [StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    string? Deskripsi,

    bool Aktif = true,

    // Kode tarif di Master Tarif cloud ERP. Diisi = tarif poli mengikuti pusat (nilai Tarif dari client diabaikan).
    [StringLength(40)] string? KodeTarifErp = null);

// Data poli yang aman ditampilkan di portal pasien tanpa login.
public record PoliPublik(int Id, string Kode, string Nama, string Prefix, decimal Tarif, string? Deskripsi, bool Aktif);
