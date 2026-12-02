using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace SimFaskes.Api.Services;

/// <summary>
/// Pengaturan bridging SATUSEHAT (Kemenkes) satu cabang. Diisi lewat variabel lingkungan SatuSehat__* oleh jalankan-erp.ps1
/// dari file lokal satusehat.json (TIDAK ikut git). Kredensial tidak pernah disimpan di kode atau database.
/// </summary>
public class SatuSehatOptions
{
    public string? AuthUrl { get; set; }
    public string? BaseUrl { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? OrganizationId { get; set; }

    public bool Terpasang => !string.IsNullOrWhiteSpace(AuthUrl) && !string.IsNullOrWhiteSpace(BaseUrl)
        && !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret) && !string.IsNullOrWhiteSpace(OrganizationId);

    /// <summary>Server staging Kemenkes memakai host "-stg"; selain itu Production (data asli).</summary>
    public string Lingkungan => (BaseUrl ?? "").Contains("-stg", StringComparison.OrdinalIgnoreCase) ? "Sandbox" : "Production";
}

/// <summary>
/// Klien API SATUSEHAT: token OAuth2 (client credentials, disimpan di memori sampai hampir kedaluwarsa) dan permintaan FHIR.
/// Pesan galat tidak pernah memuat client secret atau token. Galat dari SATUSEHAT memakai HTTP 424 (bukan 5xx) supaya
/// pesannya tampil di layar; web menampilkan pesan umum untuk semua 5xx.
/// </summary>
public class SatuSehatClient(IHttpClientFactory http, IOptions<SatuSehatOptions> opsi, ILogger<SatuSehatClient> log)
{
    public const string SistemNik = "https://fhir.kemkes.go.id/id/nik";
    private readonly SemaphoreSlim kunci = new(1, 1);
    private string? token;
    private DateTime berlakuSampai;

    public SatuSehatOptions Opsi => opsi.Value;
    public DateTime? TokenBerlakuSampai => token is null ? null : berlakuSampai;

    private HttpClient Klien() => http.CreateClient("satusehat");

    /// <summary>Token akses; diminta ulang 60 detik sebelum kedaluwarsa.</summary>
    public async Task<string> TokenAsync(bool paksa = false)
    {
        if (!Opsi.Terpasang) throw new AturanException(409, "Bridging SATUSEHAT belum diatur untuk cabang ini (isi satusehat.json lalu jalankan ulang server).");
        await kunci.WaitAsync();
        try
        {
            if (!paksa && token is not null && DateTime.Now < berlakuSampai) return token;
            var url = $"{Opsi.AuthUrl!.TrimEnd('/')}/accesstoken?grant_type=client_credentials";
            using var isi = new FormUrlEncodedContent([new("client_id", Opsi.ClientId!), new("client_secret", Opsi.ClientSecret!)]);
            HttpResponseMessage r;
            try { r = await Klien().PostAsync(url, isi); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            { throw new AturanException(424, "Server SATUSEHAT tidak bisa dihubungi. Periksa koneksi internet."); }
            using (r)
            {
                var teks = await r.Content.ReadAsStringAsync();
                if (!r.IsSuccessStatusCode)
                {
                    var alasan = AlasanKemenkes(teks);
                    log.LogWarning("SATUSEHAT token ditolak: {Status} {Alasan}", (int)r.StatusCode, alasan);
                    throw new AturanException(424, (int)r.StatusCode switch
                    {
                        429 => "SATUSEHAT membatasi percobaan login (terlalu banyak percobaan). Tunggu beberapa menit lalu tes lagi.",
                        400 or 401 => $"Client ID / client secret ditolak SATUSEHAT{(alasan is null ? "" : $" ({alasan})")}. Periksa isi satusehat.json (dan lingkungan Production/Sandbox).",
                        _ => $"SATUSEHAT menolak permintaan token (HTTP {(int)r.StatusCode}){(alasan is null ? "" : $": {alasan}")}.",
                    });
                }
                using var j = JsonDocument.Parse(teks);
                token = j.RootElement.GetProperty("access_token").GetString();
                var detik = j.RootElement.TryGetProperty("expires_in", out var e) && int.TryParse(e.ToString(), out var d) ? d : 3599;
                berlakuSampai = DateTime.Now.AddSeconds(Math.Max(60, detik - 60));
                return token!;
            }
        }
        finally { kunci.Release(); }
    }

    /// <summary>
    /// Alasan penolakan dari jawaban Kemenkes (OperationOutcome atau error OAuth), dipotong 200 karakter.
    /// Client ID/secret dihapus dari teks seandainya ikut tercantum.
    /// </summary>
    private string? AlasanKemenkes(string teks)
    {
        string? a = null;
        try
        {
            using var j = JsonDocument.Parse(teks);
            var r = j.RootElement;
            if (r.TryGetProperty("issue", out var issue) && issue.GetArrayLength() > 0)
            {
                var i = issue[0];
                a = i.TryGetProperty("details", out var d) && d.TryGetProperty("text", out var t) ? t.GetString()
                    : i.TryGetProperty("diagnostics", out var g) ? g.GetString() : null;
            }
            a ??= r.TryGetProperty("error_description", out var ed) ? ed.GetString() : r.TryGetProperty("error", out var er) ? er.GetString() : null;
        }
        catch (JsonException) { a = teks.Length > 0 ? teks : null; }
        if (string.IsNullOrWhiteSpace(a)) return null;
        foreach (var rahasia in new[] { Opsi.ClientSecret, Opsi.ClientId }) if (!string.IsNullOrEmpty(rahasia)) a = a.Replace(rahasia, "•••");
        return a.Length > 200 ? a[..200] + "…" : a;
    }

    /// <summary>GET sumber FHIR (path relatif terhadap BaseUrl). Token kedaluwarsa (401) diminta ulang sekali.</summary>
    public async Task<JsonDocument> GetAsync(string path)
    {
        for (var coba = 0; ; coba++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"{Opsi.BaseUrl!.TrimEnd('/')}/{path.TrimStart('/')}");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(paksa: coba > 0));
            HttpResponseMessage r;
            try { r = await Klien().SendAsync(req); }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            { throw new AturanException(424, "Server SATUSEHAT tidak bisa dihubungi. Periksa koneksi internet."); }
            using (r)
            {
                if (r.StatusCode == System.Net.HttpStatusCode.Unauthorized && coba == 0) continue;
                var teks = await r.Content.ReadAsStringAsync();
                if (!r.IsSuccessStatusCode)
                {
                    log.LogWarning("SATUSEHAT GET {Path} gagal: {Status}", path.Split('?')[0], (int)r.StatusCode);
                    throw new AturanException(424, $"SATUSEHAT menjawab HTTP {(int)r.StatusCode} untuk {path.Split('?')[0]}.");
                }
                return JsonDocument.Parse(teks);
            }
        }
    }

    /// <summary>Cari ID SATUSEHAT (IHS) dari NIK pada sumber Patient atau Practitioner. Null bila tidak terdaftar.</summary>
    public async Task<(string Id, string? Nama)?> CariDariNikAsync(string sumber, string nik)
    {
        using var j = await GetAsync($"{sumber}?identifier={Uri.EscapeDataString($"{SistemNik}|{nik}")}");
        if (!j.RootElement.TryGetProperty("entry", out var entry) || entry.GetArrayLength() == 0) return null;
        var res = entry[0].GetProperty("resource");
        string? nama = null;
        if (res.TryGetProperty("name", out var n) && n.GetArrayLength() > 0 && n[0].TryGetProperty("text", out var t)) nama = t.GetString();
        return (res.GetProperty("id").GetString()!, nama);
    }
}
