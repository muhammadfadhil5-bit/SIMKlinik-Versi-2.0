using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SimFaskes.Api.Outlet;

/// <summary>
/// Koneksi realtime cabang → cloud memakai WebSocket bawaan .NET (ClientWebSocket).
///
/// Server cabang yang membuka koneksi KELUAR ke  ws(s)://&lt;cloud&gt;/ws/sync?outletId=...  (cabang biasanya di balik NAT),
/// dengan header X-Outlet-Token. Cloud hanya mengirim pemberitahuan "data X berubah, versi N"; datanya tetap ditarik lewat
/// GET /sync/pull?sejakVersi=... (<see cref="SinkronMasterService"/>), jadi aturannya sama dengan polling.
///
///  - Saat tersambung: kirim antrean kiriman yang tertunda dan tarik perubahan yang terlewat (pesan "hello" berisi versi pusat).
///  - Putus: sambung ulang dengan jeda bertambah (1, 2, 4 ... maks 60 detik, + acak), sementara polling berkala tetap jalan.
///  - Simulasi offline di panel sinkron juga memutus koneksi ini.
/// </summary>
public class SinkronRealtimeService(IOptions<OutletOptions> opsi, StatusSinkron status, SinkronMasterService master, SinkronCloudService kirim,
    IServiceScopeFactory scopes, ILogger<SinkronRealtimeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var o = opsi.Value;
        if (OutletAktif.Gabungan || OutletAktif.Portal || string.IsNullOrWhiteSpace(o.CloudUrl)) return;
        var alamat = AlamatWebSocket(o);
        await Task.Delay(TimeSpan.FromSeconds(6), stop); // tunggu migrasi & tarikan pertama

        var jeda = 1;
        while (!stop.IsCancellationRequested)
        {
            if (status.SimulasiOffline) { await Task.Delay(TimeSpan.FromSeconds(2), stop); continue; }
            var sempatTersambung = false;
            try
            {
                using var ws = new ClientWebSocket();
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                if (!string.IsNullOrWhiteSpace(o.SyncToken)) ws.Options.SetRequestHeader("X-Outlet-Token", o.SyncToken);
                using (var batas = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    batas.CancelAfter(TimeSpan.FromSeconds(10));
                    await ws.ConnectAsync(alamat, batas.Token);
                }
                sempatTersambung = true;
                jeda = 1;
                status.RealtimeTersambung = true;
                status.RealtimeSejak = DateTime.Now;
                status.RealtimeGalat = null;
                status.Catat("Realtime tersambung ke pusat (WebSocket).");
                CatatanSinkron.Pulih(CatatanSinkron.Realtime);
                await CatatanSinkron.TulisAsync(scopes, o, CatatanSinkron.Realtime, CatatanSinkron.Info, "WebSocket tersambung ke pusat.");

                // Begitu tersambung: antrean lokal → pusat dikirim sekarang juga.
                _ = Task.Run(() => kirim.KirimAsync(stop), stop);
                await BacaPesanAsync(ws, stop);
            }
            catch (Exception e) when (!stop.IsCancellationRequested)
            {
                var pesan = e is WebSocketException { InnerException: HttpRequestException h } ? CatatanSinkron.Jelaskan(h)
                    : e.Message.Contains("401") ? "Token sinkron ditolak pusat (401). Isi Outlet:SyncToken dengan token dari Super Admin."
                    : e.Message;
                status.RealtimeGalat = pesan;
                logger.LogDebug(e, "WebSocket ke cloud gagal");
                await CatatanSinkron.TulisAsync(scopes, o, CatatanSinkron.Realtime, CatatanSinkron.Peringatan,
                    $"WebSocket {(sempatTersambung ? "terputus" : "gagal tersambung")}: {pesan}. Polling berkala tetap jalan.");
            }
            if (status.RealtimeTersambung) status.Catat("Realtime terputus; memakai polling berkala sambil mencoba sambung ulang.");
            status.RealtimeTersambung = false;
            if (stop.IsCancellationRequested) break;

            status.RealtimeSambungUlang++;
            var tunggu = jeda + Random.Shared.NextDouble();
            jeda = Math.Min(jeda * 2, 60);
            await Task.Delay(TimeSpan.FromSeconds(tunggu), stop);
        }
    }

    private async Task BacaPesanAsync(ClientWebSocket ws, CancellationToken stop)
    {
        // Pengawas: putuskan koneksi bila simulasi offline dinyalakan. (Membatalkan ReceiveAsync akan merusak koneksi,
        // jadi pemeriksaan dilakukan terpisah, bukan dengan batas waktu baca.)
        using var selesai = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var pengawas = Task.Run(async () =>
        {
            while (!selesai.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                if (status.SimulasiOffline) { ws.Abort(); return; }
                try { await Task.Delay(1000, selesai.Token); } catch (OperationCanceledException) { return; }
            }
        });
        try
        {
            var buffer = new byte[16 * 1024];
            while (ws.State == WebSocketState.Open && !stop.IsCancellationRequested)
            {
                using var sb = new MemoryStream();
                WebSocketReceiveResult hasil;
                do
                {
                    hasil = await ws.ReceiveAsync(buffer, stop);
                    if (hasil.MessageType == WebSocketMessageType.Close) return;
                    sb.Write(buffer, 0, hasil.Count);
                    if (sb.Length > 1024 * 1024) return; // pesan tidak wajar
                } while (!hasil.EndOfMessage);
                status.RealtimePesanTerakhir = DateTime.Now;
                await TanganiAsync(Encoding.UTF8.GetString(sb.ToArray()), ws, stop);
            }
        }
        finally
        {
            selesai.Cancel();
            await pengawas;
        }
    }

    private async Task TanganiAsync(string teks, ClientWebSocket ws, CancellationToken stop)
    {
        string? jenis = null; int versi = 0; string[] topik = [];
        try
        {
            using var doc = JsonDocument.Parse(teks);
            var r = doc.RootElement;
            jenis = r.TryGetProperty("type", out var t) ? t.GetString() : null;
            versi = r.TryGetProperty("masterVersion", out var v) && v.TryGetInt32(out var n) ? n : 0;
            if (r.TryGetProperty("topics", out var tp) && tp.ValueKind == JsonValueKind.Array)
                topik = [.. tp.EnumerateArray().Select(x => x.GetString() ?? "")];
        }
        catch (JsonException) { return; }

        if (jenis is "hello" or "change" && versi != status.MasterVersion)
        {
            if (jenis == "change") status.Catat($"Pusat memberi tahu perubahan v{versi}: {string.Join(", ", topik)}. Menarik data...");
            await master.TarikAsync(paksa: false, stop);
        }
        if (jenis == "hello")
        {
            // Beri tahu pusat jumlah antrean yang belum terkirim.
            var isi = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { type = "status", pendingCount = status.Tertunda }));
            await ws.SendAsync(isi, WebSocketMessageType.Text, true, stop);
        }
    }

    /// <summary>http://host:5180/api → ws://host:5180/ws/sync?outletId=...; https → wss.</summary>
    public static Uri AlamatWebSocket(OutletOptions o)
    {
        var dasar = new Uri(o.CloudUrl!.TrimEnd('/') + "/");
        var b = new UriBuilder(dasar) { Scheme = dasar.Scheme == "https" ? "wss" : "ws", Port = dasar.Port };
        var jalur = b.Path.TrimEnd('/');
        if (jalur.EndsWith("/api")) jalur = jalur[..^4];
        b.Path = jalur + "/ws/sync";
        b.Query = $"outletId={Uri.EscapeDataString(o.ErpId ?? "")}&outletName={Uri.EscapeDataString(o.ErpNama ?? "")}";
        return b.Uri;
    }
}
