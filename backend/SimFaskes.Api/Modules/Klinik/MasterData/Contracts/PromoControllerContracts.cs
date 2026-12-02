using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record PromoDto(int Id, string Kode, string Nama, string? Deskripsi, string BerlakuUntuk, string JenisDiskon, decimal NilaiDiskon,
    decimal HargaPaket, decimal MinimalBelanja, decimal MaksimalDiskon, DateOnly? Mulai, DateOnly? Selesai, string KodeObat, string Kategori);

/// <summary>
/// Promo dari pusat yang sedang berlaku di cabang ini (hanya baca; dibuat & diubah tim marketing di cloud ERP).
/// Kasir melihat daftar ini; potongannya dihitung otomatis di server saat transaksi. Versi publik dipakai label promo di landing.
/// </summary>
