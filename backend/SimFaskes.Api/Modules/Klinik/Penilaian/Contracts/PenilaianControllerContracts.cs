using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record UndanganPenilaianDto(string Token, string Url, DateTime KedaluwarsaPada, bool SudahDiisi, string Layanan);
public record FormPenilaianDto(string NamaFasilitas, string Layanan, DateOnly Tanggal, string Status, DateTime KedaluwarsaPada);
public record IsiPenilaianRequest([Range(1, 5, ErrorMessage = "Pilih 1 sampai 5 bintang.")] int Rating,
    [Range(1, 5)] int? NilaiPelayanan, [Range(1, 5)] int? NilaiKebersihan, [Range(1, 5)] int? NilaiWaktuTunggu, [Range(1, 5)] int? NilaiDokter,
    [StringLength(1000)] string? Komentar, [RegularExpression("^(LINK|TABLET)$")] string? Kanal);
public record StatistikKepuasanDto(int Total, int Puas, decimal? Persen);

/// <summary>
/// Penilaian kepuasan pasien. Undangan dibuat otomatis saat kunjungan selesai dibayar (rawat jalan, IGD, pelunasan rawat inap).
/// Pasien mengisi lewat link/QR (tanpa login) atau tablet kasir. Satu kunjungan satu penilaian; token hangus setelah diisi / 7 hari.
/// Statistik publik hanya angka agregat (persentase puas = rating 4–5 ÷ total × 100), tanpa data pasien maupun komentar.
/// </summary>
