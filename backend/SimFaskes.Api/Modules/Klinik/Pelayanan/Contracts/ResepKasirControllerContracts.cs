using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatResepKasirDto(int Posisi, int? Komponen, string? Racikan, int ObatId, string Nama, int Jumlah, decimal Harga, int Stok, int KebutuhanTotal,
    bool Cukup, string? ZatAktif, string? Kekuatan, string? BentukSediaan, bool BisaDisubstitusi, SubstitusiDto? Substitusi);
public record SubstitusiDto(int Id, int Posisi, int? Komponen, int ObatAsalId, string NamaAsal, decimal HargaAsal, int ObatBaruId, string NamaBaru, decimal HargaBaru,
    int Jumlah, string Alasan, string OlehNama, DateTime Waktu);
public record PenggantiDto(int ObatId, string Nama, string Satuan, decimal Harga, int Stok, string ZatAktif, string Kekuatan, string BentukSediaan);
public record SubstitusiRequest(int Posisi, int? Komponen, int ObatIdBaru,
    [Required(ErrorMessage = "Tulis alasan penggantian obat."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan penggantian obat.")] string Alasan);
public record KembalikanResepRequest([Required(ErrorMessage = "Tulis catatan untuk dokter."), StringLength(300)] string Catatan);

/// <summary>
/// Substitusi obat oleh kasir SEBELUM pembayaran (resep baru diteruskan ke farmasi setelah dibayar). Kasir melihat stok tiap obat resep;
/// bila kosong/kurang, obat bisa diganti HANYA dengan obat setara: zat aktif, kekuatan, dan bentuk sediaan sama (dicek di server).
/// Selain itu resep dikembalikan ke dokter. Alasan wajib; obat asli + pengganti + alasan + petugas + waktu disimpan dan tercatat di audit log.
/// Harga tagihan otomatis mengikuti obat pengganti (kasir menghitung dari master obat).
/// </summary>
