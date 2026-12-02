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
    DateOnly Tanggal, string? JamJanji, string? MetodeBayar, string? OlehUserId,
    string? AsalRujukan = null, string? NoRujukan = null, string? NoSep = null);

public class KunjunganService(AppDbContext db)
{
    public static DateOnly HariIni => DateOnly.FromDateTime(DateTime.Now);

    public async Task<Kunjungan> BuatAsync(DataKunjunganBaru d)
    {
        var poli = await db.Poli.FirstOrDefaultAsync(p => p.Id == d.PoliId && p.FacilityId == d.FacilityId && p.Aktif)
            ?? throw new AturanException(400, "Poli tidak tersedia.");
        // Dokter nonaktif di master pusat tidak bisa dipilih untuk kunjungan baru.
        var dokter = await db.Dokter.FirstOrDefaultAsync(x => x.Id == d.DokterId && x.FacilityId == d.FacilityId && x.Aktif)
            ?? throw new AturanException(400, "Dokter tidak tersedia di poli ini.");
        var jadwal = await db.JadwalPraktik.AsNoTracking()
            .Where(j => j.DokterId == d.DokterId && j.PoliId == d.PoliId && j.FacilityId == d.FacilityId && j.Aktif).ToListAsync();
        if (jadwal.Count == 0) throw new AturanException(400, "Dokter tidak punya jadwal praktik di poli ini.");

        if (d.JamJanji is not null) ValidasiJadwal(jadwal, d.Tanggal, d.JamJanji);

        await using var tx = await db.Database.BeginTransactionAsync();

        // Booking online (ada jam janji) hanya reservasi: belum mengambil nomor antrean.
        // Nomor asli diberikan saat pasien konfirmasi datang (lihat PindahStatusAsync), supaya urutan sesuai kedatangan.
        var reservasi = d.JamJanji is not null;
        var nomor = reservasi ? 0 : await AmbilNomorAsync(d.FacilityId, d.PoliId, d.Tanggal);
        var kodeBooking = reservasi ? await BuatKodeBookingAsync(d.FacilityId) : null;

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
            NomorAntrean = kodeBooking ?? $"{poli.Prefix}-{nomor:D3}",
            KodeBooking = kodeBooking,
            Penjamin = d.Penjamin,
            Keluhan = d.Keluhan,
            JamJanji = d.JamJanji,
            MetodeBayar = d.MetodeBayar,
            AsalRujukan = string.IsNullOrWhiteSpace(d.AsalRujukan) ? null : d.AsalRujukan.Trim(),
            NoRujukan = string.IsNullOrWhiteSpace(d.NoRujukan) ? null : d.NoRujukan.Trim(),
            NoSep = string.IsNullOrWhiteSpace(d.NoSep) ? null : d.NoSep.Trim(),
            Riwayat = [new KunjunganRiwayat { Status = StatusKunjungan.Registered, OlehUserId = d.OlehUserId }],
        };
        db.Kunjungan.Add(kunjungan);
        // Dikirim ke cloud ERP sebagai kunjungan outlet (tanpa nama pasien). Reservasi online baru dihitung saat pasien datang.
        if (!reservasi)
            Outlet.Kiriman.Catat(db, Outlet.Kiriman.Pendaftaran,
                $"Pendaftaran {kunjungan.NomorAntrean} {poli.Nama} ({d.Penjamin})",
                data: new(d.Penjamin, poli.Nama, dokter.Nama, "Loket", d.Tanggal));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return kunjungan;
    }

    public async Task PindahStatusAsync(int facilityId, int id, string statusBaru, IEnumerable<string> rolesUser, string userId)
    {
        var k = await db.Kunjungan.Include(x => x.Poli).Include(x => x.Dokter).AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == facilityId)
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

        // Konfirmasi datang untuk reservasi online: baru sekarang pasien mendapat nomor antrean, di belakang yang sudah datang.
        if (k.ReservasiBelumDatang && statusBaru == StatusKunjungan.Waiting)
        {
            if (k.Tanggal != HariIni)
                throw new AturanException(409, k.Tanggal > HariIni
                    ? $"Reservasi ini untuk tanggal {k.Tanggal:dd-MM-yyyy}. Konfirmasi datang hanya bisa di hari janji."
                    : "Reservasi ini sudah lewat tanggalnya. Daftarkan sebagai kunjungan baru.");
            var nomor = await AmbilNomorAsync(facilityId, k.PoliId, k.Tanggal);
            var nomorAntrean = $"{k.Poli!.Prefix}-{nomor:D3}";
            await db.Kunjungan.Where(x => x.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.NomorUrut, nomor).SetProperty(x => x.NomorAntrean, nomorAntrean));
            // Baru dihitung sebagai kunjungan di cloud saat pasien benar-benar datang.
            Outlet.Kiriman.Catat(db, Outlet.Kiriman.Pendaftaran,
                $"Pendaftaran {nomorAntrean} {k.Poli.Nama} ({k.Penjamin}), booking online {k.KodeBooking}",
                data: new(k.Penjamin, k.Poli.Nama, k.Dokter?.Nama, "Online", k.Tanggal));
        }

        db.KunjunganRiwayat.Add(new KunjunganRiwayat { KunjunganId = id, Status = statusBaru, OlehUserId = userId });
        // Kunjungan ini sudah terhitung di cloud saat Pendaftaran; kirim koreksi supaya jumlah kunjungan & bauran penjamin turun.
        // Reservasi online yang belum datang tidak pernah dikirim, jadi tidak perlu koreksi.
        if (statusBaru is StatusKunjungan.Cancelled or StatusKunjungan.NoShow && !k.ReservasiBelumDatang)
            Outlet.Kiriman.Catat(db, Outlet.Kiriman.Pembatalan,
                $"{(statusBaru == StatusKunjungan.NoShow ? "Tidak datang" : "Batal")} {k.NomorAntrean} {k.Poli?.Nama} ({k.Penjamin})",
                data: new(k.Penjamin, k.Poli?.Nama, k.Dokter?.Nama, k.JamJanji is null ? "Loket" : "Online", k.Tanggal));
        await db.SaveChangesAsync();
        if (tx is not null) await tx.CommitAsync();
    }

    /// <summary>
    /// Nomor antrean berikutnya untuk poli dan tanggal ini. Harus dipanggil di dalam transaksi:
    /// baris penghitung terkunci sampai transaksi selesai, jadi dua pendaftaran bersamaan tidak mendapat nomor kembar.
    /// </summary>
    private async Task<int> AmbilNomorAsync(int facilityId, int poliId, DateOnly tanggal)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO antrean_counter (FacilityId, PoliId, Tanggal, NomorTerakhir)
            VALUES ({facilityId}, {poliId}, {tanggal}, 1)
            ON DUPLICATE KEY UPDATE NomorTerakhir = NomorTerakhir + 1");
        return await db.AntreanCounter.AsNoTracking()
            .Where(c => c.FacilityId == facilityId && c.PoliId == poliId && c.Tanggal == tanggal)
            .Select(c => c.NomorTerakhir)
            .FirstAsync();
    }

    /// <summary>Kode booking acak, mis. BK-7F3A2 (tanpa huruf yang mirip angka: O, I, L, 0, 1).</summary>
    private async Task<string> BuatKodeBookingAsync(int facilityId)
    {
        const string huruf = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        for (var coba = 0; coba < 10; coba++)
        {
            var kode = "BK-" + string.Concat(Enumerable.Range(0, 5).Select(_ => huruf[Random.Shared.Next(huruf.Length)]));
            if (!await db.Kunjungan.AnyAsync(k => k.FacilityId == facilityId && k.KodeBooking == kode)) return kode;
        }
        throw new AturanException(500, "Gagal membuat kode booking. Coba lagi.");
    }

    /// <summary>
    /// Reservasi online yang tidak dikonfirmasi datang sampai hari janjinya lewat dianggap hangus (NO_SHOW).
    /// Dipanggil saat daftar kunjungan dimuat, jadi tidak perlu tugas terjadwal.
    /// </summary>
    public async Task HanguskanReservasiLewatAsync(int facilityId)
    {
        var hariIni = HariIni;
        var lewat = await db.Kunjungan
            .Where(k => k.FacilityId == facilityId && k.KodeBooking != null && k.NomorUrut == 0
                && k.Status == StatusKunjungan.Registered && k.Tanggal < hariIni)
            .Select(k => k.Id).ToListAsync();
        if (lewat.Count == 0) return;
        await db.Kunjungan.Where(k => lewat.Contains(k.Id)).ExecuteUpdateAsync(s => s.SetProperty(k => k.Status, StatusKunjungan.NoShow));
        db.KunjunganRiwayat.AddRange(lewat.Select(id => new KunjunganRiwayat { KunjunganId = id, Status = StatusKunjungan.NoShow }));
        await db.SaveChangesAsync();
    }

    private static void ValidasiJadwal(List<JadwalPraktik> jadwal, DateOnly tanggal, string jam)
    {
        if (tanggal < HariIni || tanggal > HariIni.AddDays(30))
            throw new AturanException(400, "Tanggal janji harus antara hari ini dan 30 hari ke depan.");
        var hari = ((int)tanggal.DayOfWeek).ToString();
        var jadwalHariItu = jadwal.Where(j => j.Hari.Split(',').Contains(hari)).ToList();
        if (jadwalHariItu.Count == 0)
            throw new AturanException(400, "Dokter tidak praktik pada tanggal tersebut.");
        if (!jadwalHariItu.Any(j => j.Slot.Split(',').Contains(jam)))
            throw new AturanException(400, "Jam praktik tidak tersedia.");
        if (tanggal == HariIni && string.CompareOrdinal(jam, DateTime.Now.ToString("HH.mm")) <= 0)
            throw new AturanException(400, "Jam praktik tersebut sudah lewat.");
    }
}
