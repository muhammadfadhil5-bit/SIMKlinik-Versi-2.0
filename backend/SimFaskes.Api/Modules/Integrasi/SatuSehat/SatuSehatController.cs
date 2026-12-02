using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record StatusSatuSehatDto(bool Terpasang, string Lingkungan, string? OrganizationId, string? ClientId, string? AuthUrl, string? BaseUrl, DateTime? TokenBerlakuSampai);
public record TesSatuSehatDto(bool Berhasil, string Lingkungan, string OrganizationId, string? NamaOrganisasi, DateTime? TokenBerlakuSampai);
public record IhsDto(string Ihs, string? Nama, string Lingkungan);

/// <summary>
/// Bridging SATUSEHAT (Kemenkes) cabang ini: status pengaturan, tes akses (token + data organisasi), dan cari ID SATUSEHAT
/// (IHS) pasien/dokter dari NIK. Semuanya hanya MEMBACA dari SATUSEHAT; belum ada data yang dikirim.
/// </summary>
[ApiController]
[Route("api/satusehat")]
[Authorize]
public partial class SatuSehatController(SatuSehatClient satuSehat) : ControllerBase
{
    [GeneratedRegex(@"^\d{16}$")] private static partial Regex PolaNik();

    /// <summary>Client ID disamarkan (4 awal + 4 akhir) supaya tidak terbaca utuh di layar.</summary>
    private static string? Samar(string? s) => string.IsNullOrEmpty(s) ? null : s.Length <= 8 ? new string('•', s.Length) : $"{s[..4]}••••{s[^4..]}";

    // GET /api/satusehat/status
    [HttpGet("status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.KepalaKlinik}")]
    public StatusSatuSehatDto Status()
    {
        var o = satuSehat.Opsi;
        return new StatusSatuSehatDto(o.Terpasang, o.Lingkungan, o.OrganizationId, Samar(o.ClientId), o.AuthUrl, o.BaseUrl, satuSehat.TokenBerlakuSampai);
    }

    // POST /api/satusehat/tes  -> minta token baru lalu baca data Organization milik klinik (tanpa mengirim data apa pun)
    [HttpPost("tes")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<TesSatuSehatDto>> Tes()
    {
        try
        {
            await satuSehat.TokenAsync(paksa: true);
            var org = satuSehat.Opsi.OrganizationId!;
            using var j = await satuSehat.GetAsync($"Organization/{Uri.EscapeDataString(org)}");
            var nama = j.RootElement.TryGetProperty("name", out var n) ? n.GetString() : null;
            return new TesSatuSehatDto(true, satuSehat.Opsi.Lingkungan, org, nama, satuSehat.TokenBerlakuSampai);
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    // GET /api/satusehat/pasien?nik=...  -> ID SATUSEHAT (IHS) pasien
    [HttpGet("pasien")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public Task<ActionResult<IhsDto>> Pasien([FromQuery] string? nik) => Cari("Patient", nik, "Pasien");

    // GET /api/satusehat/dokter?nik=...  -> ID SATUSEHAT (IHS) tenaga kesehatan
    [HttpGet("dokter")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.KepalaKlinik}")]
    public Task<ActionResult<IhsDto>> Dokter([FromQuery] string? nik) => Cari("Practitioner", nik, "Tenaga kesehatan");

    private async Task<ActionResult<IhsDto>> Cari(string sumber, string? nik, string label)
    {
        if (!PolaNik().IsMatch(nik ?? "")) return BadRequest("NIK harus 16 digit angka.");
        try
        {
            var h = await satuSehat.CariDariNikAsync(sumber, nik!);
            return h is { } x ? new IhsDto(x.Id, x.Nama, satuSehat.Opsi.Lingkungan) : NotFound($"{label} dengan NIK ini belum terdaftar di SATUSEHAT.");
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }
}
