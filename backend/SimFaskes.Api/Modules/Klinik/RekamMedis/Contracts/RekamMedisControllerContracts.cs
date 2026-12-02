using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Controllers;

public record RiwayatRawatJalan(int Id, DateOnly Tanggal, string Tiket, string Poli, string? Dokter, string Penjamin, string Status,
    string? Keluhan, string? Diagnosis, string? Asesmen, List<string> Resep, List<string> HasilLab, string? Resume);
public record RiwayatIgd(int Id, DateOnly Tanggal, string Nomor, string? Triase, string KeluhanUtama, string? DiagnosisKerja, string? Disposisi, string? Dokter);
public record RiwayatInap(int Id, string Nomor, DateTime Masuk, DateTime? Keluar, string Kamar, string DiagnosisMasuk, string? DiagnosisAkhir, string? CaraPulang, string? Dokter);
public record ConsentDto(int Id, string Konteks, int RefId, string Tindakan, string PenjelasanRisiko, string Keputusan,
    string NamaPenandatangan, string Hubungan, string? Saksi, string DokterNama, DateTime Waktu);
public record RekamMedisPasien(PasienDto Pasien, List<RiwayatRawatJalan> RawatJalan, List<RiwayatIgd> Igd, List<RiwayatInap> RawatInap, List<ConsentDto> Consent);
public record ResumeRawatJalan(PasienDto Pasien, string NamaFasilitas, DateOnly Tanggal, string Tiket, string Poli, string? Dokter, string Penjamin,
    JsonNode? Vital, JsonNode? Soap, string? Diagnosis, List<string> Resep, List<string> HasilLab, JsonNode? Resume, List<ConsentDto> Consent,
    List<string>? DiagnosisTambahan = null, List<string>? Tindakan = null, JsonNode? Surat = null, string? AlamatFasilitas = null);
public record ConsentRequest(
    [Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId,
    [Required, StringLength(300, MinimumLength = 3, ErrorMessage = "Isi nama tindakan.")] string Tindakan,
    [Required, StringLength(1000, MinimumLength = 10, ErrorMessage = "Tuliskan risiko/penjelasan yang disampaikan (minimal 10 huruf).")] string PenjelasanRisiko,
    [Required, RegularExpression("^(SETUJU|MENOLAK)$")] string Keputusan,
    [Required, StringLength(150, MinimumLength = 3, ErrorMessage = "Isi nama penandatangan.")] string NamaPenandatangan,
    [Required, StringLength(50)] string Hubungan,
    [StringLength(150)] string? Saksi);

/// <summary>
/// Rekam medis pasien di server lokal: riwayat berobat (rawat jalan, IGD, rawat inap), data resume medis untuk dicetak,
/// dan informed consent. Hanya tenaga medis klinik ini yang boleh membuka (bukan owner / kasir).
/// </summary>
