using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record MutasiDto(long Id, string Obat, string Jenis, int Jumlah, int StokSesudah, string? Keterangan, DateTime Waktu, string? Oleh);
public record OpnameItem(int ObatId, [Range(0, 1_000_000)] int StokFisik);
public record OpnameRequest([Required] List<OpnameItem> Item, [StringLength(150)] string? Catatan);
public record TerimaBarangRequest(int ObatId, [Range(1, 1_000_000, ErrorMessage = "Jumlah minimal 1.")] int Jumlah,
    [StringLength(30)] string? Batch, [RegularExpression(@"^\d{4}-\d{2}$", ErrorMessage = "Kedaluwarsa format YYYY-MM.")] string? Kedaluwarsa,
    [StringLength(150)] string? Pemasok);
public record HasilOpname(int Disesuaikan, int Sama);

/// <summary>
/// Stok farmasi klinik: penerimaan barang, stok opname (hitung fisik), dan riwayat mutasi (kartu stok).
/// Setiap perubahan stok tercatat siapa, kapan, berapa, dan sisa sesudahnya.
/// </summary>
