using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

public record PetugasTindakan(string UserId, string Peran);
public record BhpTindakan(int ObatId, int Jumlah);
public record CatatTindakanData(string Konteks, int RefId, int TindakanMedisId, int Jumlah, DateTime? Waktu, List<PetugasTindakan> Petugas,
    List<BhpTindakan>? Bhp, string? Catatan);

/// <summary>Petugas klinik yang bisa menjadi pelaksana tindakan (akun aktif berperan Dokter / Perawat).</summary>
public record PetugasDto(string UserId, string Nama, string? Email, string Peran);

/// <summary>
/// Pencatatan tindakan pasien (RJ, IGD, rawat inap) beserta petugas pelaksana, BHP yang dipakai, dan jasa medis (fee) tiap petugas.
/// Tarif dan aturan fee disalin dari Master Tarif pusat saat dicatat. Pembatalan mengembalikan stok BHP, membatalkan fee,
/// menulis audit log, dan mengirim koreksi fee ke cloud ERP (rekap gaji ada di pusat).
/// </summary>
