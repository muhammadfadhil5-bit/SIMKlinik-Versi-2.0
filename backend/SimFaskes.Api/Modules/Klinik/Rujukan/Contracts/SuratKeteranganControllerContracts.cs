using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record SuratKeteranganDto(int Id, string Nomor, string Jenis, int KunjunganId, string NomorAntrean, string Poli, DateOnly TanggalKunjungan,
    int PasienId, string NamaPasien, string Rm, string? JenisKelamin, DateOnly? TanggalLahir, string? Alamat, string? NoHp, string Status, string? Diagnosis,
    DateOnly? MulaiIstirahat, int LamaHari, string? Keperluan, string? Hasil, string? Catatan, string DokterNama, DateTime DiajukanPada,
    string? CatatanKembali, string? DikembalikanOleh, DateTime? DipanggilPada, string? DicetakOleh, DateTime? DicetakPada, int JumlahCetak, string? AlasanBatal,
    List<AuditRujukanDto>? Riwayat);
public record SuratKeteranganRequest(int KunjunganId, [Required, RegularExpression("^(SAKIT|SEHAT)$")] string Jenis, [StringLength(200)] string? Diagnosis,
    DateOnly? MulaiIstirahat, [Range(0, 30, ErrorMessage = "Lama istirahat 1 sampai 30 hari.")] int LamaHari, [StringLength(150)] string? Keperluan,
    [RegularExpression("^(SEHAT|TIDAK_SEHAT)$")] string? Hasil, [StringLength(200)] string? Catatan);

/// <summary>
/// Surat keterangan sakit & sehat: dokter mengajukan dari Pemeriksaan → pendaftaran memanggil pasien → dicetak di pendaftaran.
/// Isi surat hanya dokter yang mengubah (pendaftaran bisa mengembalikan dengan catatan). Satu surat per jenis per kunjungan.
/// </summary>
