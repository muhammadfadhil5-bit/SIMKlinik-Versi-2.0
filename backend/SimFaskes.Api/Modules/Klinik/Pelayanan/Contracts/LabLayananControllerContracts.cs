using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record LabLayananDto(int Id, string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, int PemeriksaanId, string Nama, decimal Harga,
    string? Rujukan, string Status, string? Hasil, string? Catatan, string DimintaOleh, DateTime DimintaPada, string? DiprosesOleh, DateTime? DiprosesPada, string? AlasanBatal);
public record OrderLabRequest([Required, RegularExpression("^(IGD|RI)$")] string Konteks, int RefId, int PemeriksaanId, [StringLength(300)] string? Catatan);
public record HasilLabRequest([Required(ErrorMessage = "Isi hasil pemeriksaan."), StringLength(1000)] string Hasil);
public record BatalLabRequest([Required(ErrorMessage = "Tulis alasan pembatalan."), StringLength(300)] string Alasan);

/// <summary>
/// Order lab untuk pasien IGD / rawat inap: dokter meminta, petugas lab mengisi hasil. Harga disalin saat diminta dan
/// masuk tagihan IGD / rawat inap (kecuali dibatalkan sebelum diperiksa). Rawat jalan tetap memakai order lab di detail kunjungan.
/// </summary>
