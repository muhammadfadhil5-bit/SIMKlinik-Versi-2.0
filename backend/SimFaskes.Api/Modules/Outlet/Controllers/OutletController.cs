using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Controllers;

public record TautanOutlet(string Nama, string Url);
public record InfoOutlet(string Mode, string? Kode, string? Nama, string? Jenis, string? ErpId, bool RawatInap, string? CloudUrl, List<TautanOutlet>? Tautan = null);
public record SimulasiRequest(bool Offline);
public record StatusSinkronDto(
    bool ModeOutlet, bool SimulasiOffline, bool TerhubungCloud, int Tertunda, int TerkirimTotal,
    DateTime? TerakhirBerhasil, DateTime? TerakhirCoba, string? Galat, List<string> Log,
    List<KirimanDto> Antrean, int MasterVersion, DateTime? MasterTerakhirTarik, int AkunDariCloud,
    bool RealtimeTersambung = false, DateTime? RealtimeSejak = null, DateTime? RealtimePesanTerakhir = null, string? RealtimeGalat = null,
    int RealtimeSambungUlang = 0, string? TarikGalat = null, bool PakaiToken = false, int TransferMenunggu = 0, int PromoAktif = 0);
public record LogSinkronDto(long Id, DateTime Waktu, string Arah, string Tingkat, string Pesan, string? Detail);
public record KirimanDto(string Jenis, string Ringkasan, decimal NilaiJuta, DateTime DibuatPada, DateTime? TerkirimPada);

// Info server lokal untuk frontend (menu mana yang tampil) dan halaman Sinkronisasi di panel outlet.
[ApiController]
[Route("api")]
public class OutletController(AppDbContext db, IOptions<OutletOptions> opsi, StatusSinkron status, IServiceProvider layanan) : ControllerBase
{
    private const string PeranSinkron = $"{Roles.Admin},{Roles.KepalaKlinik},{Roles.Apotek},{Roles.Pendaftaran},{Roles.Kasir}";

    /// <summary>Mode server ini. Publik, karena portal pasien juga perlu tahu cabang mana yang dilayani.</summary>
    [HttpGet("outlet-info")]
    [AllowAnonymous]
    public async Task<InfoOutlet> Info()
    {
        if (OutletAktif.Gabungan) return new InfoOutlet("gabungan", null, null, null, null, true, null);
        if (OutletAktif.Portal)
        {
            // Halaman masuk portal menampilkan tautan ke server tiap outlet dan panel owner di cloud ERP.
            var namaCabang = new Dictionary<string, string> { ["KLINIK01"] = "Klinik Utama", ["KLINIK02"] = "Klinik Pratama", ["APOTEK01"] = "Apotek" };
            return new InfoOutlet("portal", null, "Portal pusat", null, null, true, opsi.Value.CloudWeb,
                opsi.Value.Tujuan.OrderBy(t => t.Key.StartsWith("APOTEK")).ThenBy(t => t.Key).Select(t => new TautanOutlet(namaCabang.GetValueOrDefault(t.Key, t.Key), t.Value)).ToList());
        }
        var o = opsi.Value;
        var nama = await db.Facility.Where(f => f.Kode == o.Kode).Select(f => f.Nama).FirstOrDefaultAsync();
        return new InfoOutlet("outlet", o.Kode, o.ErpNama ?? nama, OutletAktif.Apotek ? "apotek" : "klinik", o.ErpId,
            o.Kode == DemoSeeder.KodeKlinikUtama, o.CloudUrl);
    }

    [HttpGet("sinkron/status")]
    [Authorize(Roles = PeranSinkron)]
    public async Task<StatusSinkronDto> Status()
    {
        // Mode gabungan tidak memakai antrean kiriman (tabelnya mungkin belum ada di database lama).
        var antrean = OutletAktif.Gabungan ? [] : await db.SinkronAntrean.AsNoTracking().OrderByDescending(x => x.DibuatPada).Take(30)
            .Select(x => new KirimanDto(x.Jenis, x.Ringkasan, x.NilaiJuta, x.DibuatPada, x.TerkirimPada)).ToListAsync();
        List<string> log;
        lock (status.Log) log = [.. status.Log];
        return new StatusSinkronDto(!OutletAktif.Gabungan, status.SimulasiOffline, status.TerhubungCloud,
            OutletAktif.Gabungan ? 0 : await Kiriman.JumlahTertundaAsync(db), status.TerkirimTotal,
            status.TerakhirBerhasil, status.TerakhirCoba, status.Galat, log, antrean,
            status.MasterVersion, status.MasterTerakhirTarik,
            OutletAktif.Gabungan ? 0 : await db.Users.CountAsync(u => u.ErpUserId != null && u.Aktif),
            status.RealtimeTersambung, status.RealtimeSejak, status.RealtimePesanTerakhir, status.RealtimeGalat, status.RealtimeSambungUlang,
            status.TarikTerakhirGalat, !string.IsNullOrWhiteSpace(opsi.Value.SyncToken),
            OutletAktif.Gabungan ? 0 : await db.TransferMasuk.CountAsync(t => t.FacilityId == User.GetFacilityId() && t.Status == StatusTransfer.Dikirim),
            OutletAktif.Gabungan ? 0 : await db.PromoPusat.CountAsync(p => p.FacilityId == User.GetFacilityId() && p.Aktif));
    }

    // GET /api/sinkron/log?tingkat=ERROR  -> log sinkron tersimpan (untuk menelusuri error)
    [HttpGet("sinkron/log")]
    [Authorize(Roles = PeranSinkron)]
    public async Task<List<LogSinkronDto>> LogSinkron([FromQuery] string? tingkat) =>
        OutletAktif.Gabungan ? [] : await db.LogSinkron.AsNoTracking()
            .Where(l => l.FacilityId == User.GetFacilityId() && (tingkat == null || l.Tingkat == tingkat))
            .OrderByDescending(l => l.Id).Take(200)
            .Select(l => new LogSinkronDto(l.Id, l.Waktu, l.Arah, l.Tingkat, l.Pesan, l.Detail)).ToListAsync();

    /// <summary>Tarik data master dari cloud sekarang juga (tanpa menunggu jadwal polling).</summary>
    [HttpPost("sinkron/tarik")]
    [Authorize(Roles = PeranSinkron)]
    public async Task<IActionResult> TarikSekarang()
    {
        var layananMaster = layanan.GetServices<IHostedService>().OfType<SinkronMasterService>().FirstOrDefault();
        if (layananMaster is not null) await layananMaster.TarikAsync(paksa: true);
        return NoContent();
    }

    /// <summary>Daftar tarif dari Master Tarif cloud (untuk menautkan tarif poli di halaman Master Poli).</summary>
    [HttpGet("sinkron/tarif-cloud")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.KepalaKlinik}")]
    public List<TarifCloud> TarifCloud() => status.TarifCloud;

    /// <summary>Demo: putus / sambung "internet" outlet ini ke cloud. Pelayanan lokal tetap berjalan.</summary>
    [HttpPost("sinkron/simulasi")]
    [Authorize(Roles = PeranSinkron)]
    public async Task<IActionResult> Simulasi(SimulasiRequest input)
    {
        if (OutletAktif.Gabungan) return BadRequest("Server ini tidak berjalan sebagai outlet.");
        status.SimulasiOffline = input.Offline;
        if (!input.Offline) status.Catat("Internet tersambung lagi (simulasi). Mengirim data tertunda...");
        await KirimSekarang();
        return NoContent();
    }

    [HttpPost("sinkron/kirim")]
    [Authorize(Roles = PeranSinkron)]
    public async Task<IActionResult> KirimSekarang()
    {
        var layananSinkron = layanan.GetServices<IHostedService>().OfType<SinkronCloudService>().FirstOrDefault();
        if (layananSinkron is not null) await layananSinkron.KirimAsync();
        return NoContent();
    }
}
