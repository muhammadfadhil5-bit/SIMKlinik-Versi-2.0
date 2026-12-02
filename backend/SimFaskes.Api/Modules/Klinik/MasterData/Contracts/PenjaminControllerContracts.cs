using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record PenjaminPasienRequest([Required, RegularExpression("^(BPJS Kesehatan|Asuransi Swasta)$", ErrorMessage = "Kategori penjamin: BPJS Kesehatan atau Asuransi Swasta.")] string Kategori,
    [Required(ErrorMessage = "Isi nama penjamin."), StringLength(100)] string Nama, [StringLength(40)] string? NomorKartu, [StringLength(100)] string? Keterangan, bool Aktif = true);
public record ItemPribadiRequest([Required, StringLength(60)] string Kunci,
    [Required(ErrorMessage = "Tulis alasan."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan.")] string Alasan);

/// <summary>
/// Multi-penjamin: daftar penjamin milik pasien (dikelola pendaftaran), rincian tagihan per episode dikelompokkan per penjamin,
/// dan pemindahan item yang tidak ditanggung penjamin ke tagihan pribadi pasien oleh kasir (alasan wajib, audit log).
/// </summary>
