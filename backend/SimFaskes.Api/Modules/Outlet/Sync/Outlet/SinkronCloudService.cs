using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Outlet;

/// <summary>Keadaan sinkronisasi yang ditampilkan di panel outlet.</summary>
public class StatusSinkron
{
    /// <summary>Simulasi internet mati (untuk demo): kiriman ditahan, pelayanan tetap jalan.</summary>
    public bool SimulasiOffline { get; set; }
    /// <summary>Cloud terakhir berhasil dihubungi.</summary>
    public bool TerhubungCloud { get; set; }
    public DateTime? TerakhirBerhasil { get; set; }
    public DateTime? TerakhirCoba { get; set; }
    public string? Galat { get; set; }
    public int TerkirimTotal { get; set; }

    // ---- Arah cloud → lokal (SinkronMasterService) ----
    /// <summary>Versi data master cloud yang terakhir diterapkan. -1 = belum pernah (diproses saat server menyala).</summary>
    public int MasterVersion { get; set; } = -1;
    public DateTime? MasterTerakhirTarik { get; set; }
    /// <summary>Pesan error tarikan terakhir (null = terakhir berhasil).</summary>
    public string? TarikTerakhirGalat { get; set; }
    /// <summary>Versi pusat yang tersimpan di database dari sesi sebelumnya (info saja).</summary>
    public int VersiTersimpan { get; set; }
    public int Tertunda { get; set; }

    // ---- Realtime (WebSocket ke cloud) ----
    public bool RealtimeTersambung { get; set; }
    public DateTime? RealtimeSejak { get; set; }
    public DateTime? RealtimePesanTerakhir { get; set; }
    public string? RealtimeGalat { get; set; }
    public int RealtimeSambungUlang { get; set; }
    public List<TarifCloud> TarifCloud { get; set; } = [];
    /// <summary>Catatan kiriman terakhir (paling baru di depan).</summary>
    public List<string> Log { get; } = [];

    public void Catat(string teks)
    {
        lock (Log)
        {
            Log.Insert(0, $"{DateTime.Now:HH.mm.ss} {teks}");
            if (Log.Count > 40) Log.RemoveAt(Log.Count - 1);
        }
    }
}

/// <summary>
/// Mengirim antrean kiriman ke cloud ERP secara berkala, memakai protokol ERP:
/// POST {cloud}/sync/status (online/offline + jumlah tertunda) dan POST {cloud}/sync/push (transaksi).
/// Hanya berjalan di mode outlet.
/// </summary>
public class SinkronCloudService(IServiceScopeFactory scopes, IHttpClientFactory http, IOptions<OutletOptions> opsi,
    StatusSinkron status, ILogger<SinkronCloudService> logger) : BackgroundService
{
    private readonly SemaphoreSlim kunci = new(1, 1);
    private readonly SemaphoreSlim sinyal = new(0, 1);
    private bool laporOfflineTerkirim;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (OutletAktif.Gabungan || string.IsNullOrWhiteSpace(opsi.Value.CloudUrl)) return;
        // Kiriman baru membangunkan putaran kirim (jeda 1 detik supaya transaksi pemanggil sudah tersimpan).
        Kiriman.SaatAdaBaru = () => { try { if (sinyal.CurrentCount == 0) sinyal.Release(); } catch (SemaphoreFullException) { } };
        await Task.Delay(TimeSpan.FromSeconds(3), stop);
        while (!stop.IsCancellationRequested)
        {
            await KirimAsync(stop);
            if (await sinyal.WaitAsync(TimeSpan.FromSeconds(Math.Max(3, opsi.Value.JedaSinkronDetik)), stop))
                await Task.Delay(TimeSpan.FromSeconds(1), stop);
        }
    }

    /// <summary>Satu putaran kirim. Dipanggil berkala dan dari tombol "Kirim sekarang".</summary>
    public async Task KirimAsync(CancellationToken stop = default)
    {
        if (!await kunci.WaitAsync(0, stop)) return;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var o = opsi.Value;
            var client = http.CreateClient("cloud");
            var tertunda = await Kiriman.JumlahTertundaAsync(db);
            status.TerakhirCoba = DateTime.Now;

            if (status.SimulasiOffline)
            {
                // Simulasi: beri tahu cloud sekali bahwa outlet terputus, lalu berhenti mengirim.
                if (!laporOfflineTerkirim)
                {
                    await client.PostAsJsonAsync($"{o.CloudUrl}/sync/status",
                        new { outletId = o.ErpId, outletName = o.ErpNama, isOnline = false, pendingCount = tertunda }, stop);
                    laporOfflineTerkirim = true;
                    status.Catat("Internet diputus (simulasi). Transaksi disimpan di server lokal.");
                }
                status.TerhubungCloud = false;
                return;
            }
            laporOfflineTerkirim = false;

            var jawabStatus = await client.PostAsJsonAsync($"{o.CloudUrl}/sync/status",
                new { outletId = o.ErpId, outletName = o.ErpNama, isOnline = true, pendingCount = tertunda }, stop);
            jawabStatus.EnsureSuccessStatusCode();

            // Kirim habis per 50: antrean yang menumpuk selama offline langsung diproses semua begitu tersambung (maks 2.000 per putaran).
            var putaran = 0;
            List<SinkronAntrean> paket;
            do
            {
            paket = await db.SinkronAntrean.Where(x => x.TerkirimPada == null).OrderBy(x => x.DibuatPada).Take(50).ToListAsync(stop);
            if (paket.Count > 0)
            {
                var jawab = await client.PostAsJsonAsync($"{o.CloudUrl}/sync/push", new
                {
                    outletId = o.ErpId,
                    outletName = o.ErpNama,
                    items = paket.Select(x => new
                    {
                        id = x.Id, entityType = x.Jenis, summary = x.Ringkasan, amountMillions = x.NilaiJuta, createdAt = x.DibuatPada,
                        payer = x.Penjamin, poli = x.Poli, doctorName = x.Dokter, channel = x.Kanal,
                        visitDate = x.TanggalKunjungan.HasValue ? x.TanggalKunjungan.Value.ToString("yyyy-MM-dd") : null,
                        payload = BacaPayload(x.Payload),
                    }),
                }, stop);
                jawab.EnsureSuccessStatusCode();
                var hasil = await jawab.Content.ReadFromJsonAsync<JawabPush>(cancellationToken: stop);
                var diterima = (hasil?.AcceptedIds ?? []).ToHashSet();
                var sekarang = DateTime.Now;
                foreach (var x in paket.Where(x => diterima.Contains(x.Id))) x.TerkirimPada = sekarang;
                foreach (var x in paket.Where(x => !diterima.Contains(x.Id))) x.Percobaan++;
                await SimpanWaktuKirimAsync(db, stop);
                await db.SaveChangesAsync(stop);
                status.TerkirimTotal += diterima.Count;
                status.Catat($"{diterima.Count} kiriman terkirim ke cloud.");
                if (diterima.Count == 0) break; // cloud tidak menerima apa pun: jangan berputar terus
            }
            } while (paket.Count == 50 && ++putaran < 40 && !stop.IsCancellationRequested);
            status.Tertunda = await Kiriman.JumlahTertundaAsync(db);
            if (paket.Count == 0) { await SimpanWaktuKirimAsync(db, stop); await db.SaveChangesAsync(stop); }
            if (!status.TerhubungCloud)
            {
                status.Catat("Terhubung ke cloud.");
                CatatanSinkron.Pulih(CatatanSinkron.Kirim);
                await CatatanSinkron.TulisAsync(scopes, o, CatatanSinkron.Kirim, CatatanSinkron.Info, $"Terhubung ke cloud; {tertunda} antrean kiriman diproses.");
            }
            status.TerhubungCloud = true;
            status.TerakhirBerhasil = DateTime.Now;
            status.Galat = null;
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            // Semua kegagalan (jaringan, jawaban cloud aneh, database) hanya dicatat; server lokal tetap jalan dan mencoba lagi.
            if (status.TerhubungCloud || status.Galat is null) status.Catat("Cloud tidak bisa dihubungi. Transaksi menunggu di server lokal.");
            status.TerhubungCloud = false;
            var pesan = CatatanSinkron.Jelaskan(e);
            status.Galat = pesan;
            var jaringan = e is HttpRequestException { StatusCode: null } or TaskCanceledException;
            if (jaringan) logger.LogDebug(e, "Sinkron ke cloud gagal"); else logger.LogWarning(e, "Sinkron ke cloud gagal");
            await CatatanSinkron.TulisAsync(scopes, opsi.Value, CatatanSinkron.Kirim, jaringan ? CatatanSinkron.Peringatan : CatatanSinkron.Error,
                $"Kirim ke pusat gagal: {pesan}", jaringan ? null : e.ToString());
        }
        finally
        {
            kunci.Release();
        }
    }

    private static JsonNode? BacaPayload(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonNode.Parse(json); } catch { return null; }
    }

    private async Task SimpanWaktuKirimAsync(AppDbContext db, CancellationToken stop)
    {
        var id = await db.Facility.Where(f => f.Kode == opsi.Value.Kode).Select(f => f.Id).FirstOrDefaultAsync(stop);
        if (id == 0) return;
        var s = await db.StatusSinkronLokal.FindAsync([id], stop);
        if (s is null) { s = new StatusSinkronLokal { FacilityId = id }; db.StatusSinkronLokal.Add(s); }
        s.TerakhirKirim = DateTime.Now;
    }

    private record JawabPush(List<string>? AcceptedIds);
}
