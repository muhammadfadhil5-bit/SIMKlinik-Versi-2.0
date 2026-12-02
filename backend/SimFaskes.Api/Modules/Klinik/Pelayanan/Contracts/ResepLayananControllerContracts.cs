using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ResepLayananDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, string? Alergi,
    int ObatId, string NamaObat, int Jumlah, string Aturan, decimal Harga, string Status, string? PeringatanAlergi,
    string DimintaOleh, DateTime DimintaPada, string? DiprosesOleh, DateTime? DiprosesPada, string? AlasanBatal, string? Racikan = null, bool Bhp = false);
public record MintaObatRequest([Required, RegularExpression("^(IGD|RI)$")] string Konteks, int RefId, int ObatId,
    [Range(1, 1000, ErrorMessage = "Jumlah obat 1 sampai 1000.")] int Jumlah,
    [Required(ErrorMessage = "Isi aturan pakai."), StringLength(150)] string Aturan, [StringLength(300)] string? PeringatanAlergi,
    [StringLength(100)] string? Racikan = null, bool Bhp = false);
public record BatalObatRequest([StringLength(300)] string? Alasan);

/// <summary>
/// Resep obat untuk pasien IGD dan rawat inap: dokter meminta obat, farmasi menyerahkan (stok berkurang, tercatat di kartu stok),
/// lalu obat yang diserahkan masuk tagihan IGD / rawat inap. Rawat jalan tetap memakai resep di detail kunjungan.
/// </summary>
