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

public record StokApotekDto(int Id, string? KodePusat, string Nama, string Kategori, string Satuan, int Stok, int BolehDijual, int Kedaluwarsa,
    string? EdTerdekat, bool MendekatiEd, bool Aktif);
public record BatchApotekDto(long Id, int ObatId, string Obat, string NoBatch, string? Kedaluwarsa, int Sisa, string Sumber, int? SisaHari, string Status);
public record PenyesuaianRequest(int ObatId, [Range(0, 1_000_000)] int StokBaru,
    [Required(ErrorMessage = "Alasan penyesuaian wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record OpnameApotekItem(int ObatId, [Range(0, 1_000_000)] int StokFisik);
public record OpnameApotekRequest([Required] List<OpnameApotekItem> Item, [StringLength(300)] string? Catatan);
public record HasilOpnameApotek(int Disesuaikan, int Sama, List<string> Selisih);
public record PengaturanApotekDto(int PeringatanEdHari, decimal TarifRacik, string? KodeTarifRacik);
public record UbahPengaturanApotek([Range(7, 730, ErrorMessage = "Batas peringatan 7 sampai 730 hari.")] int PeringatanEdHari);
public record ReturPusatItemRequest(long BatchId, [Range(1, 1_000_000)] int Jumlah);
public record ReturPusatRequest([Required] List<ReturPusatItemRequest> Item,
    [Required(ErrorMessage = "Alasan retur wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record ReturPusatDto(int Id, string Nomor, DateTime Waktu, string Alasan, string OlehNama, List<ReturPusatItemDto> Item);
public record ReturPusatItemDto(string NamaObat, string NoBatch, string? Kedaluwarsa, int Jumlah);
public record KartuStokApotekDto(long Id, DateTime Waktu, string Obat, string Jenis, int Masuk, int Keluar, int Saldo, string? NoBatch, string? Referensi, string? Oleh);

/// <summary>
/// Stok apotek: setiap perubahan stok tercatat di kartu stok (mutasi_stok) dengan jenis, jumlah, saldo akhir, user, dan referensi.
/// Stok tidak bisa diubah langsung tanpa jejak: lewat "penyesuaian" (alasan wajib) atau "opname" (stok fisik vs sistem).
/// Batch kedaluwarsa tidak bisa dijual; diretur ke Gudang Pusat. Narkotika/psikotropika juga tercatat di buku register.
/// </summary>
