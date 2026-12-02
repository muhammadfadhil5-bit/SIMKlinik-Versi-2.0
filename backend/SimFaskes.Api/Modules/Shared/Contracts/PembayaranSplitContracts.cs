using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

public record BarisBayarInput(string Metode, decimal Jumlah, string? NoReferensi);

/// <summary>Metode bayar dari master: kode (disimpan) dan label (tampil).</summary>
public record MetodeBayarDto(string Kode, string Label, bool Tunai);

/// <summary>Hasil validasi split payment: baris yang disimpan, kembalian (hanya dari tunai), dan label metode gabungan.</summary>
public record HasilSplit(List<BarisPembayaran> Baris, decimal Kembalian, decimal UangDiterima, string Label);

/// <summary>
/// Split payment kasir klinik & apotek. Aturan (ditegakkan di server):
/// - Total semua baris harus melunasi tagihan; kurang → ditolak (tidak bisa disimpan sebagai lunas).
/// - Nominal non-tunai tidak boleh melebihi sisa tagihan (non-tunai tidak boleh "kembalian").
/// - Kembalian hanya dari bagian tunai: tunai yang diserahkan − sisa setelah non-tunai.
/// - Nomor referensi wajib untuk non-tunai.
/// </summary>
