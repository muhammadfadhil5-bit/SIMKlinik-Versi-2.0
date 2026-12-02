using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Undangan penilaian kepuasan saat kunjungan selesai (dibayar / pelunasan). Idempoten: satu undangan per kunjungan.</summary>
public static class PenilaianService
{
    public const int MasaBerlakuHari = 7;
    public const string JenisKiriman = "Penilaian Pasien";

    /// <summary>Buat undangan (ikut SaveChanges pemanggil). Bila kunjungan ini sudah punya undangan, tidak dibuat lagi (mis. bayar ulang setelah koreksi).</summary>
    public static async Task UndangAsync(AppDbContext db, int facilityId, string konteks, int refId, int pasienId, string layanan)
    {
        if (await db.PenilaianKunjungan.AnyAsync(p => p.FacilityId == facilityId && p.Konteks == konteks && p.RefId == refId)) return;
        if (db.PenilaianKunjungan.Local.Any(p => p.FacilityId == facilityId && p.Konteks == konteks && p.RefId == refId)) return;
        db.PenilaianKunjungan.Add(new PenilaianKunjungan
        {
            FacilityId = facilityId, Konteks = konteks, RefId = refId, PasienId = pasienId, Layanan = layanan.Length > 200 ? layanan[..200] : layanan,
            Token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_').TrimEnd('='),
            KedaluwarsaPada = DateTime.Now.AddDays(MasaBerlakuHari),
        });
    }

    /// <summary>Persentase kepuasan = rating 4–5 ÷ total penilaian × 100 (dibulatkan 1 desimal). Null bila belum ada penilaian.</summary>
    public static decimal? Persen(int puas, int total) => total == 0 ? null : Math.Round(puas * 100m / total, 1);
}
