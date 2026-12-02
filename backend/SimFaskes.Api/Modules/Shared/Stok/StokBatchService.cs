using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>
/// Stok per batch (tabel stok_batch) untuk farmasi klinik dan apotek. Angka Stok di master obat tetap total yang dipakai
/// pengecekan "stok cukup"; di sini dicatat sisa per batch beserta kedaluwarsanya.
///  - Tambah: penerimaan (transfer pusat, penerimaan PBF, opname lebih) masuk ke batch-nya.
///  - Kurangi: obat keluar diambil dari batch yang kedaluwarsa paling dulu (FEFO; batch tanpa tanggal paling akhir).
/// Stok lama yang belum punya batch tetap bisa keluar (dicatat "tanpa batch"), jadi pelayanan tidak pernah terhalang.
/// Dipanggil di dalam transaksi database pemanggil; perubahan ikut SaveChanges pemanggil.
/// </summary>
public static class StokBatchService
{
    public static async Task TambahAsync(AppDbContext db, int facilityId, int? obatKlinikId, int? obatApotekId,
        string noBatch, string? kedaluwarsa, int jumlah, string sumber)
    {
        if (jumlah <= 0) return;
        noBatch = string.IsNullOrWhiteSpace(noBatch) ? "TANPA-BATCH" : noBatch.Trim();
        // Cek juga baris yang baru ditambahkan di transaksi ini (belum tersimpan).
        var b = db.StokBatch.Local.FirstOrDefault(x => x.FacilityId == facilityId && x.ObatKlinikId == obatKlinikId
                && x.ObatApotekId == obatApotekId && x.NoBatch == noBatch)
            ?? await db.StokBatch.FirstOrDefaultAsync(x => x.FacilityId == facilityId && x.ObatKlinikId == obatKlinikId
                && x.ObatApotekId == obatApotekId && x.NoBatch == noBatch);
        if (b is null)
        {
            b = new StokBatch { FacilityId = facilityId, ObatKlinikId = obatKlinikId, ObatApotekId = obatApotekId, NoBatch = noBatch, Kedaluwarsa = kedaluwarsa, Sumber = sumber };
            db.StokBatch.Add(b);
        }
        else if (string.IsNullOrWhiteSpace(b.Kedaluwarsa) && !string.IsNullOrWhiteSpace(kedaluwarsa)) b.Kedaluwarsa = kedaluwarsa;
        b.Sisa += jumlah;
    }

    /// <summary>Batch sudah kedaluwarsa per hari ini? Format YYYY-MM-DD, atau YYYY-MM (dianggap akhir bulan). Kosong = tidak diketahui.</summary>
    public static bool SudahKedaluwarsa(string? kedaluwarsa, DateOnly hariIni)
    {
        if (string.IsNullOrWhiteSpace(kedaluwarsa)) return false;
        if (DateOnly.TryParseExact(kedaluwarsa, "yyyy-MM-dd", out var t)) return t < hariIni;
        if (DateOnly.TryParseExact(kedaluwarsa + "-01", "yyyy-MM-dd", out var b)) return b.AddMonths(1).AddDays(-1) < hariIni;
        return false;
    }

    /// <summary>
    /// Jumlah yang boleh dijual: stok total dikurangi sisa batch yang sudah kedaluwarsa. Batch kedaluwarsa tidak boleh dijual
    /// (cukup dipisahkan lalu diretur ke pusat).
    /// </summary>
    public static async Task<int> BolehDijualAsync(AppDbContext db, int facilityId, int? obatKlinikId, int? obatApotekId, int stokTotal)
    {
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        var batch = await db.StokBatch.AsNoTracking().Where(x => x.FacilityId == facilityId && x.ObatKlinikId == obatKlinikId && x.ObatApotekId == obatApotekId && x.Sisa > 0)
            .Select(x => new { x.Kedaluwarsa, x.Sisa }).ToListAsync();
        return Math.Max(0, stokTotal - batch.Where(b => SudahKedaluwarsa(b.Kedaluwarsa, hariIni)).Sum(b => b.Sisa));
    }

    /// <summary>
    /// Kurangi FEFO. Hasil: teks batch yang dipakai, mis. "BCH-01×5, BCH-02×3" (untuk kartu stok).
    /// lewatiKedaluwarsa = true untuk penjualan/peracikan: batch yang sudah kedaluwarsa tidak diambil.
    /// </summary>
    public static async Task<string?> KurangiAsync(AppDbContext db, int facilityId, int? obatKlinikId, int? obatApotekId, int jumlah, bool lewatiKedaluwarsa = false)
    {
        if (jumlah <= 0) return null;
        var hariIni = DateOnly.FromDateTime(DateTime.Now);
        var batch = (await db.StokBatch.Where(x => x.FacilityId == facilityId && x.ObatKlinikId == obatKlinikId && x.ObatApotekId == obatApotekId && x.Sisa > 0)
            .ToListAsync()).Where(b => !lewatiKedaluwarsa || !SudahKedaluwarsa(b.Kedaluwarsa, hariIni)).ToList();
        var dipakai = new List<string>();
        foreach (var b in batch.OrderBy(x => string.IsNullOrWhiteSpace(x.Kedaluwarsa) ? "9999-12-31" : x.Kedaluwarsa).ThenBy(x => x.Id))
        {
            if (jumlah == 0) break;
            var ambil = Math.Min(b.Sisa, jumlah);
            b.Sisa -= ambil;
            jumlah -= ambil;
            dipakai.Add($"{b.NoBatch}×{ambil}");
        }
        if (jumlah > 0) dipakai.Add($"tanpa batch×{jumlah}");
        var teks = string.Join(", ", dipakai);
        return teks.Length > 200 ? teks[..200] : teks;
    }

    /// <summary>Sesuaikan batch ke stok fisik hasil opname: selisih kurang diambil FEFO, selisih lebih masuk batch "OPNAME-yyyyMMdd".</summary>
    public static async Task<string?> SesuaikanAsync(AppDbContext db, int facilityId, int? obatKlinikId, int? obatApotekId, int selisih)
    {
        if (selisih < 0) return await KurangiAsync(db, facilityId, obatKlinikId, obatApotekId, -selisih);
        if (selisih == 0) return null;
        var nama = $"OPNAME-{DateTime.Now:yyyyMMdd}";
        await TambahAsync(db, facilityId, obatKlinikId, obatApotekId, nama, null, selisih, "OPNAME");
        return $"{nama}×{selisih}";
    }

    /// <summary>Obat yang punya stok tapi belum punya baris batch sama sekali → satu batch "stok awal" (idempoten).</summary>
    public static async Task IsiStokAwalAsync(AppDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync(@"INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
            SELECT o.FacilityId, o.Id, NULL, LEFT(COALESCE(NULLIF(TRIM(o.Batch), ''), 'STOK-AWAL'), 50), LEFT(NULLIF(TRIM(o.Kedaluwarsa), ''), 10), o.Stok, NOW(), 'STOK AWAL'
            FROM obat_klinik o WHERE o.Stok > 0 AND NOT EXISTS (SELECT 1 FROM stok_batch b WHERE b.ObatKlinikId = o.Id)");
        await db.Database.ExecuteSqlRawAsync(@"INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
            SELECT o.FacilityId, NULL, o.Id, 'STOK-AWAL', NULL, o.Stok, NOW(), 'STOK AWAL'
            FROM obat_apotek o WHERE o.Stok > 0 AND NOT EXISTS (SELECT 1 FROM stok_batch b WHERE b.ObatApotekId = o.Id)");
    }

    /// <summary>Kurangi dari satu batch tertentu (retur ke pusat). Mengembalikan false bila sisa batch tidak cukup.</summary>
    public static async Task<bool> KurangiBatchAsync(AppDbContext db, long batchId, int facilityId, int jumlah)
    {
        var b = await db.StokBatch.FirstOrDefaultAsync(x => x.Id == batchId && x.FacilityId == facilityId);
        if (b is null || b.Sisa < jumlah) return false;
        b.Sisa -= jumlah;
        return true;
    }

    /// <summary>Kembalikan ke batch asal (teks "BCH-01×5, BCH-02×3" dari penjualan), sebanyak jumlah. Sisanya ke batch "RETUR".</summary>
    public static async Task<string> KembalikanAsync(AppDbContext db, int facilityId, int? obatKlinikId, int? obatApotekId, string? asal, int jumlah)
    {
        var dipakai = new List<string>();
        foreach (var bagian in (asal ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries))
        {
            if (jumlah == 0) break;
            var p = bagian.Split('×');
            if (p.Length != 2 || !int.TryParse(p[1], out var n) || p[0] == "tanpa batch") continue;
            var ambil = Math.Min(n, jumlah);
            await TambahAsync(db, facilityId, obatKlinikId, obatApotekId, p[0], null, ambil, "RETUR");
            dipakai.Add($"{p[0]}×{ambil}");
            jumlah -= ambil;
        }
        if (jumlah > 0) { await TambahAsync(db, facilityId, obatKlinikId, obatApotekId, $"RETUR-{DateTime.Now:yyyyMMdd}", null, jumlah, "RETUR"); dipakai.Add($"RETUR-{DateTime.Now:yyyyMMdd}×{jumlah}"); }
        return string.Join(", ", dipakai);
    }
}
