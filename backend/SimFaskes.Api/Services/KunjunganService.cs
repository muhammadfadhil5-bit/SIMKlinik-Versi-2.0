using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

// Kesalahan aturan bisnis yang diubah controller menjadi jawaban HTTP.
public class AturanException(int kodeHttp, string pesan) : Exception(pesan)
{
    public int KodeHttp { get; } = kodeHttp;
}

public record DataKunjunganBaru(
    int FacilityId, int PasienId, int PoliId, int DokterId, string Penjamin, string? Keluhan,
    DateOnly Tanggal, string? JamJanji, string? MetodeBayar, string? OlehUserId);

public class KunjunganService(AppDbContext db)
{
    public static DateOnly HariIni => DateOnly.FromDateTime(DateTime.Now);

    public async Task<Kunjungan> BuatAsync(DataKunjunganBaru d)
    {
        var poli = await db.Poli.FirstOrDefaultAsync(p => p.Id == d.PoliId && p.FacilityId == d.FacilityId && p.Aktif)
            ?? throw new AturanException(400, "Poli tidak tersedia.");
        var dokter = await db.Dokter.FirstOrDefaultAsync(x => x.Id == d.DokterId && x.FacilityId == d.FacilityId && x.PoliId == d.PoliId && x.Aktif)
            ?? throw new AturanException(400, "Dokter tidak tersedia di poli ini.");

        if (d.JamJanji is not null) ValidasiJadwal(dokter, d.Tanggal, d.JamJanji);

        await using var tx = await db.Database.BeginTransactionAsync();

        // Baris penghitung terkunci sampai transaksi selesai, jadi dua pendaftaran
        // yang bersamaan pada poli yang sama harus antre dan tidak mendapat nomor kembar.
        await db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO antrean_counter (FacilityId, PoliId, Tanggal, NomorTerakhir)
            VALUES ({d.FacilityId}, {d.PoliId}, {d.Tanggal}, 1)
            ON DUPLICATE KEY UPDATE NomorTerakhir = NomorTerakhir + 1");

        var nomor = await db.AntreanCounter.AsNoTracking()
            .Where(c => c.FacilityId == d.FacilityId && c.PoliId == d.PoliId && c.Tanggal == d.Tanggal)
            .Select(c => c.NomorTerakhir)
            .FirstAsync();

        if (d.JamJanji is not null)
        {
            var terisi = await db.Kunjungan.AnyAsync(k => k.DokterId == d.DokterId && k.Tanggal == d.Tanggal
                && k.JamJanji == d.JamJanji && k.Status != StatusKunjungan.Cancelled);
            if (terisi) throw new AturanException(409, "Jam ini baru saja terisi. Silakan pilih jam lain.");
        }

        var kunjungan = new Kunjungan
        {
            FacilityId = d.FacilityId,
            PasienId = d.PasienId,
            PoliId = d.PoliId,
            DokterId = d.DokterId,
            Tanggal = d.Tanggal,
            NomorUrut = nomor,
            NomorAntrean = $"{poli.Prefix}-{nomor:D3}",
            Penjamin = d.Penjamin,
            Keluhan = d.Keluhan,
            JamJanji = d.JamJanji,
            MetodeBayar = d.MetodeBayar,
            Riwayat = [new KunjunganRiwayat { Status = StatusKunjungan.Registered, OlehUserId = d.OlehUserId }],
        };
        db.Kunjungan.Add(kunjungan);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return kunjungan;
    }

    public async Task PindahStatusAsync(int facilityId, int id, string statusBaru, IEnumerable<string> rolesUser, string userId)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");

        var boleh = StatusKunjungan.RoleYangBoleh(k.Status, statusBaru)
            ?? throw new AturanException(409, $"Status tidak bisa berpindah dari {k.Status} ke {statusBaru}.");
        if (!boleh.Intersect(rolesUser).Any())
            throw new AturanException(403, "Peran kamu tidak boleh melakukan perubahan status ini.");

        // Ikut transaksi yang sudah berjalan (misalnya pembayaran di kasir), atau buka transaksi sendiri.
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;

        // Hanya berhasil jika status belum diubah orang lain, mencegah aksi ganda.
        var berubah = await db.Kunjungan
            .Where(x => x.Id == id && x.Status == k.Status)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, statusBaru));
        if (berubah == 0) throw new AturanException(409, "Status kunjungan sudah diubah petugas lain.");

        db.KunjunganRiwayat.Add(new KunjunganRiwayat { KunjunganId = id, Status = statusBaru, OlehUserId = userId });
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
    }

    private static void ValidasiJadwal(Dokter dokter, DateOnly tanggal, string jam)
    {
        if (tanggal < HariIni || tanggal > HariIni.AddDays(30))
            throw new AturanException(400, "Tanggal janji harus antara hari ini dan 30 hari ke depan.");
        if (!dokter.HariPraktik.Split(',').Contains(((int)tanggal.DayOfWeek).ToString()))
            throw new AturanException(400, "Dokter tidak praktik pada tanggal tersebut.");
        if (!dokter.JamPraktik.Split(',').Contains(jam))
            throw new AturanException(400, "Jam praktik tidak tersedia.");
        if (tanggal == HariIni && string.CompareOrdinal(jam, DateTime.Now.ToString("HH.mm")) <= 0)
            throw new AturanException(400, "Jam praktik tersebut sudah lewat.");
    }
}
