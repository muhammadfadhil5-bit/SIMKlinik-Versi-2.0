using Microsoft.EntityFrameworkCore;

namespace SimFaskes.Api.Data;

// Portal pasien belum punya login, jadi cabang dipilih lewat kode di alamat,
// misalnya /api/poli/publik?fasilitas=KLINIK02.
public static class FasilitasPublik
{
    /// <summary>Cabang yang dipakai jika alamat tidak menyebut kode cabang (Klinik Utama).</summary>
    public const int Utama = 1;

    /// <summary>
    /// Ubah kode cabang menjadi Id fasilitas. Tanpa kode: Klinik Utama.
    /// Kode tidak dikenal atau cabang nonaktif: null, supaya controller menjawab 404.
    /// </summary>
    public static async Task<int?> CariIdAsync(AppDbContext db, string? kode) =>
        string.IsNullOrWhiteSpace(kode)
            ? (Outlet.OutletAktif.Gabungan ? Utama : await db.Facility.Where(f => f.Kode == Outlet.OutletAktif.Opsi.Kode).Select(f => (int?)f.Id).FirstOrDefaultAsync())
            : await db.Facility.Where(f => f.Kode == kode.Trim().ToUpper() && f.Aktif)
                .Select(f => (int?)f.Id).FirstOrDefaultAsync();
}
