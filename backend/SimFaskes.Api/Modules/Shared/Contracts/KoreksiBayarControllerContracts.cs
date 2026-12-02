using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record TransaksiKasirDto(string Konteks, int RefId, string Nomor, string NamaPasien, string Penjamin, string Metode,
    decimal Dibayar, DateTime DibayarPada, bool AdaPengajuan);
public record PerubahanDto(string Kolom, string? NilaiLama, string? NilaiBaru);
public record KoreksiDto(int Id, string Konteks, int RefId, string Jenis, string? MetodeBaru, string? PenjaminBaru, string Alasan,
    string Nomor, string NamaPasien, string Penjamin, string MetodeSebelum, decimal NilaiDibayar, string Status,
    string DiajukanOleh, DateTime DiajukanPada, string? DiputuskanOleh, DateTime? DiputuskanPada, string? CatatanKeputusan,
    List<PerubahanDto> Perubahan);
public record AuditLogDto(long Id, DateTime Waktu, string OlehNama, string Modul, string Objek, string Kolom, string? NilaiLama, string? NilaiBaru, string Alasan);
public record AjukanKoreksiRequest(
    [Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId,
    [Required, RegularExpression("^(METODE|BATAL)$")] string Jenis,
    [StringLength(50)] string? MetodeBaru, [StringLength(50)] string? PenjaminBaru,
    [Required(ErrorMessage = "Tulis alasan koreksi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record KeputusanRequest([StringLength(300)] string? Catatan);

/// <summary>
/// Koreksi transaksi kasir yang sudah tersimpan (spesifikasi final pembimbing):
/// - Kasir TIDAK bisa mengedit transaksi tersimpan; kasir hanya bisa mengajukan permintaan koreksi.
/// - Kepala klinik BISA mengedit transaksi tersimpan, langsung atau dengan menyetujui permintaan kasir; edit kepala klinik = approval.
/// - Setiap edit tercatat di audit log per kolom: siapa, kapan, kolom, nilai lama → nilai baru, dan alasan (wajib).
/// Edit yang didukung: ganti metode bayar (nominal tetap) dan batalkan pembayaran (uang dikembalikan, tagihan dibayar ulang;
/// bisa sekaligus mengganti penjamin). Obat yang sudah diserahkan tidak dikembalikan ke stok.
/// </summary>
