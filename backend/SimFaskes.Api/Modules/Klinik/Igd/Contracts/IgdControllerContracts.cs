using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record IgdDto(int Id, string Nomor, DateOnly Tanggal, DateTime Datang, int PasienId, string Nama, string Rm, string? Alergi, string Penjamin,
    string? CaraDatang, string KeluhanUtama, string? Triase, string? Tensi, string? Nadi, string? Napas, string? Suhu, string? SpO2, string? Gcs,
    int? DokterId, string? Dokter, string? Anamnesis, string? Tindakan, string? Terapi, string? DiagnosisKerja, string? Disposisi,
    string? CatatanDisposisi, int? RawatInapId, string Status, decimal Biaya, decimal DibayarPasien, string? MetodeBayar,
    bool PasienBelumLengkap = false, string? JenisKelamin = null, decimal BiayaObat = 0, decimal BiayaTindakan = 0, decimal BiayaLab = 0,
    string? NamaPenjamin = null, decimal DitanggungPenjamin = 0);
public record IgdBaruRequest(int PasienId, [Required, StringLength(50)] string Penjamin, [StringLength(50)] string? CaraDatang,
    [Required(ErrorMessage = "Isi keluhan utama."), StringLength(500)] string KeluhanUtama, int? PenjaminPasienId = null);
/// <summary>Pasien baru yang datang gawat darurat: cukup nama (boleh kosong = tanpa identitas), jenis kelamin, perkiraan umur.</summary>
public record IgdDaruratRequest(
    [StringLength(150)] string? Nama,
    [Required(ErrorMessage = "Pilih jenis kelamin."), RegularExpression("^[LP]$", ErrorMessage = "Jenis kelamin L atau P.")] string JenisKelamin,
    [Range(0, 120, ErrorMessage = "Perkiraan umur 0 sampai 120 tahun.")] int PerkiraanUmur,
    [Required, StringLength(50)] string Penjamin, [StringLength(50)] string? CaraDatang,
    [Required(ErrorMessage = "Isi keluhan utama."), StringLength(500)] string KeluhanUtama);
public record TriaseRequest([Required, RegularExpression("^(MERAH|KUNING|HIJAU|HITAM)$")] string Triase,
    [StringLength(20)] string? Tensi, [StringLength(20)] string? Nadi, [StringLength(20)] string? Napas,
    [StringLength(20)] string? Suhu, [StringLength(20)] string? SpO2, [StringLength(20)] string? Gcs,
    [StringLength(200)] string? Alergi = null);
public record PenangananRequest(int? DokterId, [StringLength(1000)] string? Anamnesis, [StringLength(1000)] string? Tindakan,
    [StringLength(1000)] string? Terapi, [StringLength(200)] string? DiagnosisKerja);
public record DisposisiRequest([Required, RegularExpression("^(PULANG|RAWAT_INAP|RUJUK|MENINGGAL)$")] string Disposisi,
    [StringLength(500)] string? Catatan, int? KamarId, int? PenjaminPasienId = null, [StringLength(30)] string? PenjaminKategori = null);
public record BayarLayananRequest([StringLength(50)] string? Metode, List<BarisBayarInput>? Pembayaran = null);
public record CatatanIgdDto(long Id, DateTime Waktu, string Profesi, string OlehNama, string? Tensi, string? Nadi, string? Napas,
    string? Suhu, string? SpO2, string? Gcs, string? Tindakan, string? Keterangan);
public record CatatanIgdRequest([StringLength(20)] string? Tensi, [StringLength(20)] string? Nadi, [StringLength(20)] string? Napas,
    [StringLength(20)] string? Suhu, [StringLength(20)] string? SpO2, [StringLength(20)] string? Gcs,
    [StringLength(500)] string? Tindakan, [StringLength(1000)] string? Keterangan);

/// <summary>
/// Instalasi Gawat Darurat (versi dasar): daftar cepat → triase (MERAH/KUNING/HIJAU/HITAM) + tanda vital →
/// penanganan dokter → disposisi (pulang, rawat inap, rujuk, meninggal) → bayar di kasir.
/// Setiap kunjungan IGD dikirim ke cloud ERP sebagai kunjungan; pembayarannya masuk jurnal pendapatan.
/// </summary>
