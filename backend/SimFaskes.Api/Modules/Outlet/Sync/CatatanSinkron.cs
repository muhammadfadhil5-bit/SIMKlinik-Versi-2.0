using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Outlet;

/// <summary>
/// Log sinkron yang tersimpan di database lokal (tabel log_sinkron) supaya error bisa ditelusuri admin cabang
/// walau server sudah restart. Pesan yang sama berturut-turut tidak ditulis ulang (mencegah log penuh saat internet mati lama).
/// </summary>
public static class CatatanSinkron
{
    public const string Kirim = "KIRIM", Tarik = "TARIK", Realtime = "REALTIME";
    public const string Info = "INFO", Peringatan = "PERINGATAN", Error = "ERROR";

    private static readonly Dictionary<string, string> Terakhir = [];

    public static async Task TulisAsync(IServiceScopeFactory scopes, OutletOptions opsi, string arah, string tingkat, string pesan, string? detail = null)
    {
        lock (Terakhir)
        {
            if (Terakhir.TryGetValue(arah, out var lama) && lama == pesan) return;
            Terakhir[arah] = pesan;
        }
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var facilityId = await db.Facility.Where(f => f.Kode == opsi.Kode).Select(f => f.Id).FirstOrDefaultAsync();
            if (facilityId == 0) return;
            db.LogSinkron.Add(new LogSinkron
            {
                FacilityId = facilityId, Arah = arah, Tingkat = tingkat,
                Pesan = pesan.Length > 300 ? pesan[..300] : pesan,
                Detail = detail is { Length: > 2000 } ? detail[..2000] : detail,
            });
            await db.SaveChangesAsync();
        }
        catch { /* log tidak boleh menghentikan sinkron */ }
    }

    /// <summary>Lupakan pesan terakhir (dipanggil saat kembali normal, supaya error yang sama nanti tercatat lagi).</summary>
    public static void Pulih(string arah) { lock (Terakhir) Terakhir.Remove(arah); }

    /// <summary>Pesan ramah untuk error HTTP dari cloud.</summary>
    public static string Jelaskan(Exception e) => e switch
    {
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized } => "Token sinkron cabang ditolak pusat (401). Isi Outlet:SyncToken dengan token dari Super Admin.",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden } => "Pusat menolak cabang ini (403): cabang diarsipkan?",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound } => "Cabang tidak dikenal di pusat (404). Periksa Outlet:ErpId / ErpNama.",
        HttpRequestException h when h.StatusCode is null => $"Cloud tidak bisa dihubungi: {h.Message}",
        TaskCanceledException => "Cloud tidak menjawab (timeout).",
        _ => e.Message,
    };
}
