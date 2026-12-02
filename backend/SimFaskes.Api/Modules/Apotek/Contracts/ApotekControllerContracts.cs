using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatPublik(int Id, string Nama, string Kategori, bool PerluResep, string Satuan, decimal Harga, int Stok, string? Deskripsi);
public record ZonaPublik(string Kecamatan, decimal JarakKm, decimal Ongkir);
public record InfoOngkir(decimal TarifDasar, decimal JarakDasarKm, decimal PerKm, List<ZonaPublik> Zona);

public record ItemPesanan(int ObatId, int Jumlah);
public record PesananRequest(
    string? Nama, string? NoHp, string? Metode, string? Alamat, string? Kecamatan,
    string? MetodeBayar, string? Catatan, List<ItemPesanan>? Item);
public record PesananDibuat(string Kode, string Status, decimal Subtotal, decimal Ongkir, decimal Total);

public record ItemDto(int ObatId, string NamaObat, decimal Harga, int Jumlah);
public record RiwayatPesananDto(string Status, DateTime Waktu);
public record PesananDto(
    int Id, string Kode, string Status, string NamaPembeli, string NoHp, string Metode,
    string? Alamat, string? Kecamatan, decimal? JarakKm, decimal Subtotal, decimal Ongkir, decimal Total,
    string MetodeBayar, bool AdaResep, string? Catatan, string? CatatanApoteker, DateTime DibuatPada,
    List<ItemDto> Item, List<RiwayatPesananDto> Riwayat);

public record UbahStatusPesanan(string Status, string? Catatan);
public record UbahObat(int? Stok, bool? Aktif, decimal? Harga, string? Alasan = null);

// Bagian publik apotek: katalog obat, buat pesanan, dan lacak pesanan.
// Sementara ini, pesanan "diantar" berarti pembeli memesan ojol sendiri (GoSend/GrabExpress) untuk
// menjemput obat di apotek. Apotek tidak menagih ongkir; ongkir dibayar pembeli di aplikasi ojolnya.
// Tidak perlu login. Cabang apotek dipilih lewat ?fasilitas=KODE (misalnya APOTEK01).
