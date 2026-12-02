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

public record AuditRujukanDto(DateTime Waktu, string OlehNama, string Kolom, string? NilaiLama, string? NilaiBaru, string Alasan);
public record RujukanDto(int Id, string Nomor, int KunjunganId, string NomorAntrean, string Poli, DateOnly TanggalKunjungan, int PasienId, string NamaPasien,
    string Rm, string? JenisKelamin, DateOnly? TanggalLahir, string? Alamat, string? NoHp, string Status,
    string Diagnosis, string Alasan, string? RingkasanKlinis, string? TerapiDiberikan, string? Kondisi, string DokterNama,
    string FaskesTujuan, string? PoliTujuan, DateOnly? TanggalRencana, string Penjamin, string? NoKartu, string? NoRujukanBpjs,
    DateTime DiajukanPada, string? CatatanKembali, string? DikembalikanOleh, DateTime? DikembalikanPada, DateTime? DipanggilPada, string? DipanggilOleh,
    string? DifinalkanOleh, DateTime? DifinalkanPada, string? DicetakOleh, DateTime? DicetakPada, int JumlahCetak, string? AlasanBatal,
    List<AuditRujukanDto>? Riwayat);
public record RingkasRujukanDto(int Baru, int Dikembalikan, int Final);

/// <summary>Dokter: bagian medis (+ usulan tujuan). Kunjungan dari halaman Pemeriksaan.</summary>
public record RujukanDokterRequest(int KunjunganId,
    [Required(ErrorMessage = "Isi diagnosis."), StringLength(200)] string Diagnosis,
    [Required(ErrorMessage = "Isi alasan rujukan."), StringLength(500)] string Alasan,
    [StringLength(1000)] string? RingkasanKlinis, [StringLength(500)] string? TerapiDiberikan, [StringLength(200)] string? Kondisi,
    [Required(ErrorMessage = "Isi rumah sakit / faskes tujuan."), StringLength(150)] string FaskesTujuan, [StringLength(100)] string? PoliTujuan);

/// <summary>
/// Pendaftaran: hanya bagian administratif. Kolom medis ikut diterima supaya permintaan yang mencoba mengubahnya bisa DITOLAK tegas
/// (bukan diabaikan diam-diam): bagian medis hanya dokter.
/// </summary>
public record RujukanAdministrasiRequest(
    [Required(ErrorMessage = "Isi rumah sakit / faskes tujuan."), StringLength(150)] string FaskesTujuan, [StringLength(100)] string? PoliTujuan,
    DateOnly? TanggalRencana, [Required(ErrorMessage = "Pilih penjamin."), StringLength(50)] string Penjamin, [StringLength(30)] string? NoKartu,
    string? Diagnosis = null, string? Alasan = null, string? RingkasanKlinis = null, string? TerapiDiberikan = null, string? Kondisi = null);
public record CatatanRujukanRequest([Required(ErrorMessage = "Tulis catatan / alasan."), StringLength(300)] string Catatan);

/// <summary>
/// Surat rujukan keluar: dokter mengajukan (Diajukan dokter) → pendaftaran memanggil pasien, mengonfirmasi & melengkapi bagian administratif
/// (atau mengembalikan ke dokter dengan catatan) → Final → Dicetak. Bisa Dibatalkan sebelum dicetak.
/// Bagian medis hanya bisa diubah dokter; setiap perubahan tercatat di audit log dan terlihat oleh dokter.
/// Nomor rujukan BPJS masih SIMULASI (belum bridging PCare/VClaim).
/// </summary>
