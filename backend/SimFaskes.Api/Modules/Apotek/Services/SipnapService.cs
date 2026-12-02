using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Controllers;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Services;

/// <summary>
/// SIPNAP bulanan (narkotika & psikotropika) dari buku register apotek: rekap per obat dan pengiriman ke pusat lewat antrean sinkron.
/// </summary>
public static class SipnapService
{
    /// <summary>Rekap satu bulan (yyyy-MM). null bila format bulan salah.</summary>
    public static async Task<List<RekapBulanan>?> RekapAsync(AppDbContext db, int facilityId, string bulan)
    {
        if (!DateTime.TryParse($"{bulan}-01", out var awal)) return null;
        var akhir = awal.AddMonths(1);
        var obat = await db.ObatApotek.AsNoTracking()
            .Where(o => o.FacilityId == facilityId && (o.Kategori == KategoriObat.Narkotika || o.Kategori == KategoriObat.Psikotropika))
            .OrderBy(o => o.Kategori).ThenBy(o => o.Nama).ToListAsync();
        var semua = await db.RegisterNarkotika.AsNoTracking().Where(r => r.FacilityId == facilityId && r.Waktu < akhir).ToListAsync();
        return obat.Select(o =>
        {
            var milik = semua.Where(r => r.ObatApotekId == o.Id).OrderBy(r => r.Id).ToList();
            var sebelum = milik.Where(r => r.Waktu < awal).ToList();
            var bulanIni = milik.Where(r => r.Waktu >= awal).ToList();
            var saldoAwal = sebelum.LastOrDefault()?.Saldo ?? 0;
            // Saldo awal register yang dibuka bulan ini dihitung sebagai saldo awal, bukan penerimaan.
            saldoAwal += bulanIni.Where(r => r.Jenis == JenisRegister.SaldoAwal).Sum(r => r.Jumlah);
            var masuk = bulanIni.Where(r => r.Jenis == JenisRegister.Masuk).Sum(r => r.Jumlah);
            var keluar = -bulanIni.Where(r => r.Jenis == JenisRegister.Keluar).Sum(r => r.Jumlah);
            var sesuai = bulanIni.Where(r => r.Jenis == JenisRegister.Penyesuaian).Sum(r => r.Jumlah);
            return new RekapBulanan(o.Id, o.Nama, o.Kategori, o.Satuan, saldoAwal, masuk, keluar, sesuai, saldoAwal + masuk - keluar + sesuai);
        }).ToList();
    }

    /// <summary>Masukkan rekap bulan itu ke antrean kiriman ke pusat (disimpan bersama SaveChanges pemanggil). Mengembalikan jumlah obat.</summary>
    public static async Task<int?> KirimAsync(AppDbContext db, int facilityId, string bulan, string oleh, bool otomatis)
    {
        var baris = await RekapAsync(db, facilityId, bulan);
        if (baris is null) return null;
        Kiriman.CatatData(db, Kiriman.LaporanSipnap, $"SIPNAP {bulan} ({baris.Count} obat){(otomatis ? " otomatis" : "")}", new
        {
            bulan, dikirimOleh = oleh, otomatis, dikirimPada = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            rows = baris.Select(r => new { obat = r.Obat, kategori = r.Kategori, satuan = r.Satuan, saldoAwal = r.SaldoAwal, masuk = r.Masuk, keluar = r.Keluar, penyesuaian = r.Penyesuaian, saldoAkhir = r.SaldoAkhir }),
        });
        db.SipnapTerkirim.Add(new SipnapTerkirim { FacilityId = facilityId, Bulan = bulan, Otomatis = otomatis, OlehNama = oleh, JumlahObat = baris.Count });
        return baris.Count;
    }
}

/// <summary>
/// Kirim SIPNAP otomatis: di server apotek, setiap awal bulan rekap bulan sebelumnya dikirim ke pusat (sekali; kirim ulang manual tetap bisa).
/// Diperiksa tiap 30 menit, jadi server yang baru menyala atau sempat offline tetap mengirim; antrean kiriman yang membawa ke pusat saat online.
/// </summary>
public class SipnapOtomatisService(IServiceScopeFactory scopes, ILogger<SipnapOtomatisService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!OutletAktif.Apotek) return;
        await Task.Delay(TimeSpan.FromSeconds(30), stop);
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var facilityId = await db.Facility.Where(f => f.Kode == OutletAktif.Opsi.Kode).Select(f => f.Id).FirstOrDefaultAsync(stop);
                var bulanLalu = DateTime.Now.AddMonths(-1).ToString("yyyy-MM");
                if (facilityId != 0 && !await db.SipnapTerkirim.AnyAsync(x => x.FacilityId == facilityId && x.Bulan == bulanLalu, stop))
                {
                    var jumlah = await SipnapService.KirimAsync(db, facilityId, bulanLalu, "Sistem (otomatis)", otomatis: true);
                    await db.SaveChangesAsync(stop);
                    logger.LogInformation("SIPNAP {Bulan} dikirim otomatis ({Jumlah} obat)", bulanLalu, jumlah);
                }
            }
            catch (Exception e) when (!stop.IsCancellationRequested) { logger.LogWarning(e, "SIPNAP otomatis gagal; dicoba lagi nanti"); }
            await Task.Delay(TimeSpan.FromMinutes(30), stop);
        }
    }
}
