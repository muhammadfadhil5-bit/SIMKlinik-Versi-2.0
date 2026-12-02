using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>
/// Kesetaraan obat untuk substitusi di kasir: dua obat setara hanya bila ZAT AKTIF, KEKUATAN, dan BENTUK SEDIAAN-nya sama
/// (mis. Paracetamol 500 mg tablet merek A ↔ merek B). Data diambil dari master obat pusat; bila kosong, diurai dari nama obat.
/// Obat yang kekuatannya tidak diketahui tidak punya pengganti (harus dikembalikan ke dokter).
/// </summary>
public static partial class ObatSetara
{
    // Bentuk sediaan baku: kata yang dikenali di nama/master → nama baku.
    private static readonly (string Pola, string Baku)[] Bentuk =
    [
        ("kaplet", "Kaplet"), ("tablet|tab\\b", "Tablet"), ("kapsul|caps?\\b", "Kapsul"), ("sirup|syrup|syr\\b", "Sirup"), ("suspensi", "Suspensi"),
        ("drops?|tetes", "Tetes"), ("salep", "Salep"), ("krim|cream", "Krim"), ("gel\\b", "Gel"), ("infus|botol infus", "Infus"),
        ("injeksi|ampul|vial", "Injeksi"), ("puyer", "Puyer"), ("supositoria|suppositoria", "Supositoria"), ("inhaler", "Inhaler"),
    ];

    [GeneratedRegex(@"(\d+(?:[.,]\d+)?)\s*(mcg|µg|mg|gr|g|ml|iu|%)(?:\s*/\s*(\d+(?:[.,]\d+)?)?\s*(ml|g))?", RegexOptions.IgnoreCase)]
    private static partial Regex PolaKekuatan();

    /// <summary>Bentuk sediaan baku dari teks (master pusat atau nama obat), atau null.</summary>
    public static string? BakuBentuk(string? teks)
    {
        if (string.IsNullOrWhiteSpace(teks)) return null;
        foreach (var (pola, baku) in Bentuk)
            if (Regex.IsMatch(teks, $@"\b({pola})", RegexOptions.IgnoreCase)) return baku;
        return null;
    }

    /// <summary>Urai nama obat: "Paracetamol 500mg Tablet" → (Paracetamol, 500 mg, Tablet).</summary>
    public static (string? Zat, string? Kekuatan, string? Bentuk) Urai(string nama, string? bentukMaster = null)
    {
        var bersih = Regex.Replace(nama, @"\(.*?\)", " ");      // nama merek di dalam kurung tidak termasuk zat aktif
        var m = PolaKekuatan().Match(bersih);
        string? kekuatan = null;
        if (m.Success)
        {
            string Angka(string a) => a.Replace(',', '.');
            var satuan = m.Groups[2].Value.ToLowerInvariant().Replace("µg", "mcg").Replace("gr", "g");
            kekuatan = $"{Angka(m.Groups[1].Value)} {satuan}";
            if (m.Groups[4].Success) kekuatan += $"/{(m.Groups[3].Success ? Angka(m.Groups[3].Value) + " " : "")}{m.Groups[4].Value.ToLowerInvariant()}";
        }
        var bentuk = BakuBentuk(bentukMaster) ?? BakuBentuk(bersih);
        // Zat aktif: teks sebelum kekuatan, tanpa kata bentuk sediaan.
        var zat = m.Success ? bersih[..m.Index] : bersih;
        foreach (var (pola, _) in Bentuk) zat = Regex.Replace(zat, $@"\b({pola})", " ", RegexOptions.IgnoreCase);
        zat = Regex.Replace(zat, @"\s+", " ").Trim(' ', '-', ',', '.');
        return (zat.Length == 0 ? null : zat, kekuatan, bentuk);
    }

    private static string Norm(string? s) => Regex.Replace((s ?? "").ToLowerInvariant(), @"[^a-z0-9./%]", "");

    /// <summary>Kunci kesetaraan, atau null bila datanya tidak lengkap (tidak boleh disubstitusi).</summary>
    public static string? Kunci(ObatKlinik o) =>
        string.IsNullOrWhiteSpace(o.ZatAktif) || string.IsNullOrWhiteSpace(o.Kekuatan) || string.IsNullOrWhiteSpace(o.BentukSediaan) ? null
            : $"{Norm(o.ZatAktif)}|{Norm(o.Kekuatan)}|{Norm(o.BentukSediaan)}";

    public static bool Setara(ObatKlinik a, ObatKlinik b) => Kunci(a) is { } k && k == Kunci(b);

    /// <summary>Lengkapi zat aktif/kekuatan/bentuk obat yang masih kosong dengan menguraikan namanya (aman diulang).</summary>
    public static async Task IsiKosongAsync(AppDbContext db)
    {
        var kosong = await db.ObatKlinik.Where(o => o.ZatAktif == null || o.Kekuatan == null || o.BentukSediaan == null).ToListAsync();
        foreach (var o in kosong)
        {
            var (zat, kekuatan, bentuk) = Urai(o.Nama, o.Satuan);
            o.ZatAktif ??= zat; o.Kekuatan ??= kekuatan; o.BentukSediaan ??= bentuk;
        }
        if (kosong.Count > 0) await db.SaveChangesAsync();
    }
}
