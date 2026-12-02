using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record StatusSatuSehatDto(bool Terpasang, string Lingkungan, string? OrganizationId, string? ClientId, string? AuthUrl, string? BaseUrl, DateTime? TokenBerlakuSampai);
public record TesSatuSehatDto(bool Berhasil, string Lingkungan, string OrganizationId, string? NamaOrganisasi, DateTime? TokenBerlakuSampai);
public record IhsDto(string Ihs, string? Nama, string Lingkungan);

/// <summary>
/// Bridging SATUSEHAT (Kemenkes) cabang ini: status pengaturan, tes akses (token + data organisasi), dan cari ID SATUSEHAT
/// (IHS) pasien/dokter dari NIK. Semuanya hanya MEMBACA dari SATUSEHAT; belum ada data yang dikirim.
/// </summary>
