using Microsoft.Extensions.Options;

namespace SimFaskes.Api.Outlet;

/// <summary>
/// Portal pusat: setiap permintaan /api diteruskan ke server outlet pemilik datanya.
/// Cabang dipilih dari ?fasilitas=KODE; tanpa kode, /api/apotek ke Apotek dan lainnya ke Klinik Utama.
/// Bila server outlet mati, pengunjung mendapat pesan bahwa cabang itu sedang tidak terhubung.
/// </summary>
public static class PortalPusat
{
    private static readonly HashSet<string> HeaderDilewati = new(StringComparer.OrdinalIgnoreCase)
        { "Host", "Connection", "Transfer-Encoding", "Keep-Alive", "Upgrade", "Proxy-Connection" };

    public static async Task TeruskanAsync(HttpContext ctx, Func<Task> lanjut)
    {
        var path = ctx.Request.Path.Value ?? "";
        if (!path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) || path.Equals("/api/outlet-info", StringComparison.OrdinalIgnoreCase))
        {
            await lanjut();
            return;
        }

        var opsi = ctx.RequestServices.GetRequiredService<IOptions<OutletOptions>>().Value;
        var kode = ctx.Request.Query["fasilitas"].ToString().Trim().ToUpperInvariant();
        if (kode.Length == 0) kode = path.StartsWith("/api/apotek", StringComparison.OrdinalIgnoreCase) ? "APOTEK01" : "KLINIK01";
        if (!opsi.Tujuan.TryGetValue(kode, out var basis))
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            await ctx.Response.WriteAsync("Cabang tidak ditemukan.");
            return;
        }

        var permintaan = new HttpRequestMessage(new HttpMethod(ctx.Request.Method), $"{basis.TrimEnd('/')}{path}{ctx.Request.QueryString}");
        if (ctx.Request.ContentLength > 0 || ctx.Request.Headers.TransferEncoding.Count > 0)
        {
            permintaan.Content = new StreamContent(ctx.Request.Body);
            foreach (var h in ctx.Request.Headers.Where(h => h.Key.StartsWith("Content-", StringComparison.OrdinalIgnoreCase)))
                permintaan.Content.Headers.TryAddWithoutValidation(h.Key, h.Value.ToArray());
        }
        foreach (var h in ctx.Request.Headers.Where(h => !HeaderDilewati.Contains(h.Key) && !h.Key.StartsWith("Content-", StringComparison.OrdinalIgnoreCase)))
            permintaan.Headers.TryAddWithoutValidation(h.Key, h.Value.ToArray());

        try
        {
            var client = ctx.RequestServices.GetRequiredService<IHttpClientFactory>().CreateClient("portal");
            using var jawab = await client.SendAsync(permintaan, HttpCompletionOption.ResponseHeadersRead, ctx.RequestAborted);
            ctx.Response.StatusCode = (int)jawab.StatusCode;
            foreach (var h in jawab.Headers.Concat(jawab.Content.Headers).Where(h => !HeaderDilewati.Contains(h.Key)))
                ctx.Response.Headers[h.Key] = h.Value.ToArray();
            await jawab.Content.CopyToAsync(ctx.Response.Body, ctx.RequestAborted);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            if (ctx.Response.HasStarted) return;
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            ctx.Response.ContentType = "text/plain; charset=utf-8";
            await ctx.Response.WriteAsync("Cabang ini sedang tidak terhubung. Silakan coba beberapa saat lagi.");
        }
    }
}
