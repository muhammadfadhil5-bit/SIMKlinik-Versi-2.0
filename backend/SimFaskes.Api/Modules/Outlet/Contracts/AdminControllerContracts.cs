using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record DokterCabangDto(int Id, string? KodePusat, string Nama, string? Nik, string NomorStr, string? NomorSip, string? Spesialisasi, bool Aktif);
public record JadwalDto(int Id, int DokterId, string Dokter, bool DokterAktif, int PoliId, string Poli, int[] Hari, string JamMulai, string JamSelesai,
    int LamaSlotMenit, string[] Slot, bool Aktif);
public record JadwalRequest(int DokterId, int PoliId, [Required] int[] Hari,
    [Required, RegularExpression(@"^\d{2}[.:]\d{2}$", ErrorMessage = "Jam mulai format 08.00.")] string JamMulai,
    [Required, RegularExpression(@"^\d{2}[.:]\d{2}$", ErrorMessage = "Jam selesai format 12.00.")] string JamSelesai,
    [Range(5, 240, ErrorMessage = "Lama tiap pasien 5 sampai 240 menit.")] int LamaSlotMenit, bool Aktif = true);
public record LabRequest([Required, StringLength(150, MinimumLength = 2)] string Nama, [Range(0, 100_000_000)] decimal Harga,
    [StringLength(200)] string? Rujukan, bool Aktif = true);
public record TindakanRequest([StringLength(20)] string? Kode, [Required, StringLength(150, MinimumLength = 2)] string Nama,
    [Range(0, 100_000_000)] decimal Harga, bool Aktif = true);
public record KamarRequest([Required, StringLength(20, MinimumLength = 1)] string Kode, [Required, StringLength(100, MinimumLength = 2)] string Nama,
    [Required(ErrorMessage = "Pilih kelas kamar dari Master Tarif pusat."), StringLength(30)] string KodeTarif, [Range(1, 50)] int JumlahBed, bool Aktif = true);
public record KamarAdminDto(int Id, string Kode, string Nama, string Kelas, decimal TarifPerHari, int JumlahBed, int Terisi, bool Aktif, string? KodeTarif = null);
public record PoliTindakanRequest([Required] List<int> PoliIds);
public record KelasKamarDto(string Kode, string Nama, string Kelas, decimal TarifPerHari, decimal TarifBpjs);
public record ProfilDto(string Kode, string Nama, string? Alamat, string? Telepon, string Jenis, bool NamaDariPusat);
public record ProfilRequest([StringLength(300)] string? Alamat, [StringLength(30)] string? Telepon);
public record CetakDto(int LebarStrukMm, string UkuranLabel, string? KopStruk, string? CatatanKaki, bool CetakOtomatis);
public record CetakRequest([Range(58, 80)] int LebarStrukMm, [Required, RegularExpression(@"^\d{2,3}x\d{2,3}$", ErrorMessage = "Ukuran label format 50x30.")] string UkuranLabel,
    [StringLength(300)] string? KopStruk, [StringLength(300)] string? CatatanKaki, bool CetakOtomatis);
public record BackupDto(string Nama, long UkuranKb, DateTime Dibuat);
public record ObatMasterDto(int Id, string? KodePusat, string Nama, string Satuan, decimal Harga, int Stok, bool Aktif);

/// <summary>
/// Fitur ADMIN CABANG (satu per cabang). Semua data di-scope ke cabang akun yang login (FacilityId di token), jadi admin
/// tidak bisa melihat/mengubah cabang lain. Aksi penting dicatat di audit log.
/// Master obat dan master dokter TIDAK bisa diubah di sini: datangnya dari pusat (sinkron); admin hanya melihat dan mengatur jadwal dokter.
/// </summary>
