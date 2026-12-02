using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Uang yang diterima / dikembalikan per metode bayar dalam satu shift.</summary>
public record RincianMetode(string Metode, decimal Diterima, decimal Dikembalikan, int Transaksi);

/// <summary>
/// Shift kasir (apotek & klinik). Satu kasir hanya punya satu shift terbuka; pembayaran/penjualan/retur dicatat dengan ShiftId.
/// Ringkasan dihitung dari transaksi yang masih berlaku di shift itu, jadi pembatalan bayar (koreksi Kepala Klinik) di shift yang
/// sama otomatis mengurangi kas seharusnya (uangnya memang dikembalikan dari laci).
/// Kas seharusnya = modal awal + tunai diterima − tunai dikembalikan.
/// </summary>
public static class ShiftKasirService
{
    public static bool Tunai(string? metode) => string.Equals(metode?.Trim(), "TUNAI", StringComparison.OrdinalIgnoreCase);

    public static Task<ShiftKasir?> TerbukaAsync(AppDbContext db, int facilityId, string userId) =>
        db.ShiftKasir.FirstOrDefaultAsync(x => x.FacilityId == facilityId && x.UserId == userId && x.DitutupPada == null);

    /// <summary>Rincian per metode dari semua sumber kas: penjualan & retur apotek, pembayaran rawat jalan, IGD, rawat inap.</summary>
    public static async Task<List<RincianMetode>> RincianAsync(AppDbContext db, int shiftId)
    {
        var masuk = new List<(string Metode, decimal Nilai)>();
        // Split payment: tiap baris pembayaran dihitung di metodenya sendiri (tunai masuk kas fisik, non-tunai terpisah).
        // Transaksi lama (sebelum ada baris pembayaran) tetap dihitung dari metode bayar transaksinya.
        var baris = await db.BarisPembayaran.AsNoTracking().Where(b => b.ShiftId == shiftId && !b.Batal).Select(b => new { b.Konteks, b.RefId, b.Metode, b.Nominal }).ToListAsync();
        var adaBaris = baris.Select(b => (b.Konteks, b.RefId)).ToHashSet();
        masuk.AddRange(baris.Select(b => (b.Metode, b.Nominal)));
        masuk.AddRange((await db.PenjualanApotek.AsNoTracking().Where(p => p.ShiftId == shiftId).Select(p => new { p.Id, p.MetodeBayar, p.Total }).ToListAsync())
            .Where(p => !adaBaris.Contains(("APT", p.Id))).Select(p => (p.MetodeBayar, p.Total)));
        masuk.AddRange((await db.Pembayaran.AsNoTracking().Where(p => p.ShiftId == shiftId && p.DibayarPasien > 0).Select(p => new { p.KunjunganId, p.MetodeBayar, p.DibayarPasien }).ToListAsync())
            .Where(p => !adaBaris.Contains(("RJ", p.KunjunganId))).Select(p => (p.MetodeBayar, p.DibayarPasien)));
        masuk.AddRange((await db.KunjunganIgd.AsNoTracking().Where(i => i.ShiftId == shiftId && i.DibayarPasien > 0).Select(i => new { i.Id, i.MetodeBayar, i.DibayarPasien }).ToListAsync())
            .Where(i => !adaBaris.Contains(("IGD", i.Id))).Select(i => (i.MetodeBayar ?? "-", i.DibayarPasien)));
        masuk.AddRange((await db.RawatInap.AsNoTracking().Where(r => r.ShiftId == shiftId && r.DibayarPasien > 0).Select(r => new { r.Id, r.MetodeBayar, r.DibayarPasien }).ToListAsync())
            .Where(r => !adaBaris.Contains(("RI", r.Id))).Select(r => (r.MetodeBayar ?? "-", r.DibayarPasien)));
        var keluar = (await db.ReturPenjualan.AsNoTracking().Where(r => r.ShiftId == shiftId).Select(r => new { r.MetodeBayar, r.TotalRefund }).ToListAsync())
            .Select(r => (r.MetodeBayar, Nilai: r.TotalRefund)).ToList();
        var metode = masuk.Select(m => m.Metode).Concat(keluar.Select(k => k.MetodeBayar)).Distinct(StringComparer.OrdinalIgnoreCase);
        return metode.Select(m => new RincianMetode(m,
            masuk.Where(x => string.Equals(x.Metode, m, StringComparison.OrdinalIgnoreCase)).Sum(x => x.Nilai),
            keluar.Where(x => string.Equals(x.MetodeBayar, m, StringComparison.OrdinalIgnoreCase)).Sum(x => x.Nilai),
            masuk.Count(x => string.Equals(x.Metode, m, StringComparison.OrdinalIgnoreCase))))
            .OrderByDescending(r => Tunai(r.Metode)).ThenBy(r => r.Metode).ToList();
    }

    public static decimal KasSeharusnya(ShiftKasir s, List<RincianMetode> rincian) =>
        s.ModalAwal + rincian.Where(r => Tunai(r.Metode)).Sum(r => r.Diterima - r.Dikembalikan);

    /// <summary>Tutup shift: hitung & simpan ringkasan. Mengembalikan pesan galat bila selisih tanpa catatan.</summary>
    public static async Task<string?> TutupAsync(AppDbContext db, ShiftKasir s, decimal uangFisik, string? catatan)
    {
        var rincian = await RincianAsync(db, s.Id);
        var seharusnya = KasSeharusnya(s, rincian);
        var selisih = uangFisik - seharusnya;
        if (selisih != 0 && string.IsNullOrWhiteSpace(catatan))
            return $"Uang fisik berbeda Rp{selisih:N0} dari kas seharusnya (Rp{seharusnya:N0}). Tulis catatan penjelasan selisih.";
        decimal Jumlah(Func<string, bool> cocok) => rincian.Where(r => cocok(r.Metode)).Sum(r => r.Diterima);
        s.DitutupPada = DateTime.Now; s.UangFisik = uangFisik;
        s.TotalTunai = Jumlah(Tunai);
        s.TotalQris = Jumlah(m => m.Contains("QRIS", StringComparison.OrdinalIgnoreCase));
        s.TotalDebit = Jumlah(m => !Tunai(m) && !m.Contains("QRIS", StringComparison.OrdinalIgnoreCase));
        s.ReturTunai = rincian.Where(r => Tunai(r.Metode)).Sum(r => r.Dikembalikan);
        s.KasSeharusnya = seharusnya; s.Selisih = selisih; s.JumlahTransaksi = rincian.Sum(r => r.Transaksi);
        s.Catatan = string.IsNullOrWhiteSpace(catatan) ? null : catatan.Trim();
        s.RincianMetode = JsonSerializer.Serialize(rincian, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return null;
    }

    /// <summary>Rincian yang tersimpan saat tutup (shift lama), atau dihitung ulang bila shift masih terbuka.</summary>
    public static async Task<List<RincianMetode>> RincianTampilAsync(AppDbContext db, ShiftKasir s)
    {
        if (s.Terbuka || string.IsNullOrWhiteSpace(s.RincianMetode)) return await RincianAsync(db, s.Id);
        try { return JsonSerializer.Deserialize<List<RincianMetode>>(s.RincianMetode, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? []; }
        catch (JsonException) { return []; }
    }
}
