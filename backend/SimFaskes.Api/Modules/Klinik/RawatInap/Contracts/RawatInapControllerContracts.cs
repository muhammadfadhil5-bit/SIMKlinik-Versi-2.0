using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record KamarDto(int Id, string Kode, string Nama, string Kelas, decimal TarifPerHari, int JumlahBed, int Terisi, List<int> BedTerisi);
public record CatatanInapDto(long Id, string Jenis, string Profesi, string? Subjektif, string? Objektif, string? Asesmen, string? Rencana,
    string? Instruksi, string? Keterangan, DateTime Waktu, string OlehNama);
public record RawatInapDto(int Id, string Nomor, int PasienId, string Nama, string Rm, string? Alergi, int KamarId, string Kamar, string Kelas,
    int NomorBed, int? DokterId, string? Dokter, string Penjamin, string AsalMasuk, string DiagnosisMasuk, DateTime Masuk, DateTime? Keluar,
    int HariRawat, string Status, string? CaraPulang, string? DiagnosisAkhir, string? RingkasanPulang, string? InstruksiPulang,
    decimal TarifKamar, int JumlahVisite, decimal BiayaKamar, decimal BiayaVisite, decimal Total, decimal DibayarPasien, string? MetodeBayar,
    List<CatatanInapDto>? Catatan, decimal BiayaObat = 0, decimal BiayaTindakan = 0, decimal BiayaBhp = 0, decimal BiayaLab = 0, string? KodeTarifKamar = null,
    string? NamaPenjamin = null, decimal DitanggungPenjamin = 0, List<PeriodePenjaminDto>? PeriodePenjamin = null);
public record PeriodePenjaminDto(int Id, string Kategori, string Nama, string? NomorKartu, DateTime Mulai, DateTime? Selesai, string? Alasan, string OlehNama);
public record GantiPenjaminRequest(int? PenjaminPasienId, [StringLength(30)] string? Kategori,
    [Required(ErrorMessage = "Tulis alasan penggantian penjamin."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan penggantian penjamin.")] string Alasan);
public record AdmisiBaruRequest(int PasienId, int KamarId, int? DokterId, [Required, StringLength(50)] string Penjamin,
    [Required, RegularExpression("^(IGD|Poli|Rujukan)$")] string AsalMasuk,
    [Required(ErrorMessage = "Isi diagnosis masuk."), StringLength(200)] string DiagnosisMasuk,
    int? KunjunganId = null, int? PenjaminPasienId = null);
public record CatatanInapRequest([Required, RegularExpression("^(CPPT|VISITE)$")] string Jenis,
    [StringLength(1000)] string? Subjektif, [StringLength(1000)] string? Objektif, [StringLength(1000)] string? Asesmen,
    [StringLength(1000)] string? Rencana, [StringLength(1000)] string? Instruksi);
public record PindahKamarRequest(int KamarId, [StringLength(200)] string? Alasan);
public record PulangRequest([Required, StringLength(50)] string CaraPulang, [Required(ErrorMessage = "Isi diagnosis akhir."), StringLength(200)] string DiagnosisAkhir,
    [Required(ErrorMessage = "Isi ringkasan perawatan."), StringLength(2000)] string RingkasanPulang, [StringLength(1000)] string? InstruksiPulang);

/// <summary>Rawat inap: kamar & bed, admisi, CPPT, visite, pindah kamar, pulang, dan pelunasan di kasir.</summary>
