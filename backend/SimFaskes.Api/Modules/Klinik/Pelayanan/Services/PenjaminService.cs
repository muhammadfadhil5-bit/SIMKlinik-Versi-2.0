using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Pilihan penjamin untuk satu episode: Umum (selalu ada) atau salah satu penjamin milik pasien.</summary>
public record PilihanPenjamin(int? Id, string Kategori, string Nama, string? NomorKartu, string? Keterangan);

/// <summary>Penjamin milik pasien dan penetapan penjamin episode (multi-penjamin: tiap episode layanan bisa berbeda penjamin).</summary>
public static class PenjaminLayanan
{
    /// <summary>
    /// Daftar penjamin pasien: Umum + penjamin aktif yang terdaftar. Pasien lama yang punya nomor BPJS di data pasien tapi belum punya
    /// baris BPJS otomatis dibuatkan (sekali), supaya bisa dipilih.
    /// </summary>
    public static async Task<List<PilihanPenjamin>> DaftarAsync(AppDbContext db, int facilityId, int pasienId)
    {
        var p = await db.Pasien.AsNoTracking().FirstOrDefaultAsync(x => x.Id == pasienId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Pasien tidak ditemukan.");
        var baris = await db.PenjaminPasien.Where(x => x.PasienId == pasienId && x.FacilityId == facilityId).ToListAsync();
        if (!string.IsNullOrWhiteSpace(p.NoBpjs) && !baris.Any(x => x.Kategori == KategoriPenjamin.Bpjs))
        {
            var bpjs = new PenjaminPasien { FacilityId = facilityId, PasienId = pasienId, Kategori = KategoriPenjamin.Bpjs, Nama = KategoriPenjamin.Bpjs, NomorKartu = p.NoBpjs };
            db.PenjaminPasien.Add(bpjs);
            await db.SaveChangesAsync();
            baris.Add(bpjs);
        }
        return [new PilihanPenjamin(null, KategoriPenjamin.Umum, KategoriPenjamin.Umum, null, null),
            .. baris.Where(x => x.Aktif).OrderBy(x => x.Kategori).ThenBy(x => x.Nama).Select(x => new PilihanPenjamin(x.Id, x.Kategori, x.Nama, x.NomorKartu, x.Keterangan))];
    }

    /// <summary>
    /// Tentukan penjamin episode: dari penjamin pasien yang dipilih (id), atau Umum (id null & kategori Umum). Bila id null dan kategori
    /// BPJS/asuransi (data lama / alur lama), dipakai penjamin pasien pertama dengan kategori itu.
    /// </summary>
    public static async Task<PilihanPenjamin> TentukanAsync(AppDbContext db, int facilityId, int pasienId, int? penjaminPasienId, string? kategori)
    {
        var daftar = await DaftarAsync(db, facilityId, pasienId);
        if (penjaminPasienId is int id)
            return daftar.FirstOrDefault(x => x.Id == id) ?? throw new AturanException(400, "Penjamin tidak terdaftar (atau nonaktif) untuk pasien ini.");
        var k = string.IsNullOrWhiteSpace(kategori) ? KategoriPenjamin.Umum : kategori.Trim();
        return daftar.FirstOrDefault(x => x.Kategori == k) ?? new PilihanPenjamin(null, k, k, null, null);
    }
}
