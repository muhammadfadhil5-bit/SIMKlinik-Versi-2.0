using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record StrukKlinikDto(string NamaFasilitas, string? AlamatFasilitas, string Konteks, string Nomor, DateTime? Waktu, string NamaPasien, string Rm,
    string Layanan, string Penjamin, decimal TotalLayanan, decimal DitanggungPenjamin, decimal DibayarPasien, List<BarisStruk> Pembayaran, decimal Kembalian,
    decimal UangDiterima, string Kasir, string? UrlPenilaian);

/// <summary>Master metode bayar (kasir klinik & apotek) dan struk pembayaran klinik dengan rincian split payment per metode + kembalian.</summary>
