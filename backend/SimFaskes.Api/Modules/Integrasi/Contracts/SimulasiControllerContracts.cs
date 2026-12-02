using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;

namespace SimFaskes.Api.Controllers;

public record CekBpjsRequest(string? NoKartu, string? Nik);
public record HasilCekBpjs(bool Aktif, string Status, string? NoKartu, string? Kelas, string? JenisPeserta, string? FaskesTingkat1, string Catatan);
public record HasilPeriksaNik(bool FormatBenar, string? JenisKelamin, List<string> Peringatan);
public record HasilIhs(string IhsNumber, string Catatan);
public record BuatSepRequest(string? NoKartu, int PoliId);
public record HasilSep(string NoSep, string Catatan);

/// <summary>
/// Fitur pendaftaran versi SIMULASI (sementara, sampai bridging asli BPJS VClaim/P-Care dan SATUSEHAT tersedia).
/// Semua jawaban dibuat dari aturan tetap, tidak menghubungi server BPJS/Kemenkes, dan TIDAK PERNAH memblokir pendaftaran:
/// hasilnya hanya membantu petugas memutuskan.
/// </summary>
