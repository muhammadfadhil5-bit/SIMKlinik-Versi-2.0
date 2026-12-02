using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record TransferItemDto(int Id, string KodeObat, string NamaObat, string? Satuan, string NoBatch, string Kedaluwarsa, int JumlahKirim,
    int? JumlahDiterima, string? Catatan, bool AdaDiMaster);
public record TransferDto(int Id, string Nomor, string Status, string? DibuatPusatPada, string? DibuatOleh, string? CatatanPusat,
    DateTime DiterimaCabangPada, DateTime? DikonfirmasiPada, string? DikonfirmasiOleh, string? CatatanPenerimaan, List<TransferItemDto> Item);
public record KonfirmasiItem(int ItemId, [Range(0, 1_000_000)] int JumlahDiterima, [StringLength(200)] string? Catatan);
public record KonfirmasiTransferRequest([Required] List<KonfirmasiItem> Item, [StringLength(300)] string? Catatan);
public record BatchDto(long Id, string Obat, string NoBatch, string? Kedaluwarsa, int Sisa, string Sumber, DateTime DiterimaPada);
public record StokMinimumDto(int Id, string? KodePusat, string Nama, string Satuan, int Stok, int StokMinimum, bool Menipis, string? PermintaanAktif);
public record UbahMinimumRequest([Range(0, 1_000_000, ErrorMessage = "Stok minimum 0 sampai 1.000.000.")] int StokMinimum);
public record ItemMinta(int ObatId, [Range(1, 100_000, ErrorMessage = "Jumlah 1 sampai 100.000.")] int Jumlah);
public record MintaStokRequest([Required] List<ItemMinta> Item, [StringLength(300)] string? Catatan);
public record PermintaanDto(int Id, string Kode, string NamaObat, int Jumlah, string? Catatan, string Status, string? CatatanPusat, DateTime DibuatPada, DateTime? DiperbaruiPada, string? OlehNama);
public record KartuStokDto(long Id, string Obat, string Jenis, int Jumlah, int StokSesudah, string? NoBatch, string? Keterangan, DateTime Waktu, string? OlehNama);

/// <summary>
/// Transfer stok dari gudang pusat ke cabang ini. Dokumen ditarik otomatis dari pusat (notifikasi realtime / polling).
/// Petugas farmasi/apotek mengonfirmasi jumlah yang benar-benar diterima (boleh beda dengan yang dikirim + catatan);
/// setelah itu stok bertambah per batch, tercatat di kartu stok, dan status dikirim balik ke pusat lewat antrean kiriman
/// (tetap jalan saat offline, terkirim saat online). Satu dokumen hanya bisa dikonfirmasi sekali.
/// </summary>
