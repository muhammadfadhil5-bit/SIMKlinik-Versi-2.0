using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Satu baris obat yang dihitung promonya.</summary>
public record BarisPromo(string? KodePusat, string? KategoriPusat, decimal Harga, int Jumlah);

/// <summary>Hasil promo untuk satu transaksi. Promo = null bila tidak ada yang berlaku.</summary>
public record HasilPromo(decimal Diskon, PromoPusat? Promo, string? Keterangan);

/// <summary>
/// Promo obat dari pusat diterapkan otomatis di kasir (apotek & obat tagihan klinik pasien umum).
/// Aturan:
///  - promo aktif, untuk obat, dan tanggal hari ini di dalam periode Mulai..Selesai;
///  - berlaku untuk obat yang kodenya / kategorinya tercantum (kosong keduanya = semua obat);
///  - minimal belanja dihitung dari subtotal obat yang termasuk promo;
///  - Persen = % dari subtotal obat yang termasuk (dibatasi MaksimalDiskon bila diisi); Nominal = potongan sekali per transaksi;
///  - tidak digabung: dipilih SATU promo dengan potongan terbesar. Potongan tidak pernah melebihi subtotal obat yang termasuk.
/// Harga selalu dihitung di server (bukan dari angka browser).
/// </summary>
public static class PromoService
{
    public static async Task<List<PromoPusat>> BerlakuAsync(AppDbContext db, int facilityId, DateOnly tanggal) =>
        await db.PromoPusat.AsNoTracking()
            .Where(p => p.FacilityId == facilityId && p.Aktif && p.BerlakuUntuk == "Obat"
                && (p.Mulai == null || p.Mulai <= tanggal) && (p.Selesai == null || p.Selesai >= tanggal))
            .ToListAsync();

    public static HasilPromo Hitung(List<PromoPusat> promo, IReadOnlyList<BarisPromo> baris)
    {
        HasilPromo terbaik = new(0, null, null);
        foreach (var p in promo)
        {
            var kode = Pisah(p.KodeObat);
            var kategori = Pisah(p.Kategori);
            var semua = kode.Count == 0 && kategori.Count == 0;
            var termasuk = baris.Where(b => semua
                || (b.KodePusat is not null && kode.Contains(b.KodePusat))
                || (b.KategoriPusat is not null && kategori.Contains(b.KategoriPusat))).ToList();
            var subtotal = termasuk.Sum(b => b.Harga * b.Jumlah);
            if (subtotal <= 0 || subtotal < p.MinimalBelanja) continue;
            var diskon = p.JenisDiskon == "Nominal" ? p.NilaiDiskon : Math.Round(subtotal * p.NilaiDiskon / 100m, 0, MidpointRounding.AwayFromZero);
            if (p.JenisDiskon != "Nominal" && p.MaksimalDiskon > 0) diskon = Math.Min(diskon, p.MaksimalDiskon);
            diskon = Math.Min(diskon, subtotal);
            if (diskon > terbaik.Diskon)
                terbaik = new(diskon, p, $"{p.Nama} ({(p.JenisDiskon == "Nominal" ? $"Rp{p.NilaiDiskon:N0}" : $"{p.NilaiDiskon:0.##}%")})");
        }
        return terbaik;
    }

    private static HashSet<string> Pisah(string teks) =>
        teks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
