using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Controllers;

public record RiwayatRawatJalan(int Id, DateOnly Tanggal, string Tiket, string Poli, string? Dokter, string Penjamin, string Status,
    string? Keluhan, string? Diagnosis, string? Asesmen, List<string> Resep, List<string> HasilLab, string? Resume);
public record RiwayatIgd(int Id, DateOnly Tanggal, string Nomor, string? Triase, string KeluhanUtama, string? DiagnosisKerja, string? Disposisi, string? Dokter);
public record RiwayatInap(int Id, string Nomor, DateTime Masuk, DateTime? Keluar, string Kamar, string DiagnosisMasuk, string? DiagnosisAkhir, string? CaraPulang, string? Dokter);
public record ConsentDto(int Id, string Konteks, int RefId, string Tindakan, string PenjelasanRisiko, string Keputusan,
    string NamaPenandatangan, string Hubungan, string? Saksi, string DokterNama, DateTime Waktu);
public record RekamMedisPasien(PasienDto Pasien, List<RiwayatRawatJalan> RawatJalan, List<RiwayatIgd> Igd, List<RiwayatInap> RawatInap, List<ConsentDto> Consent);
public record ResumeRawatJalan(PasienDto Pasien, string NamaFasilitas, DateOnly Tanggal, string Tiket, string Poli, string? Dokter, string Penjamin,
    JsonNode? Vital, JsonNode? Soap, string? Diagnosis, List<string> Resep, List<string> HasilLab, JsonNode? Resume, List<ConsentDto> Consent,
    List<string>? DiagnosisTambahan = null, List<string>? Tindakan = null, JsonNode? Surat = null, string? AlamatFasilitas = null);
public record ConsentRequest(
    [Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId,
    [Required, StringLength(300, MinimumLength = 3, ErrorMessage = "Isi nama tindakan.")] string Tindakan,
    [Required, StringLength(1000, MinimumLength = 10, ErrorMessage = "Tuliskan risiko/penjelasan yang disampaikan (minimal 10 huruf).")] string PenjelasanRisiko,
    [Required, RegularExpression("^(SETUJU|MENOLAK)$")] string Keputusan,
    [Required, StringLength(150, MinimumLength = 3, ErrorMessage = "Isi nama penandatangan.")] string NamaPenandatangan,
    [Required, StringLength(50)] string Hubungan,
    [StringLength(150)] string? Saksi);

/// <summary>
/// Rekam medis pasien di server lokal: riwayat berobat (rawat jalan, IGD, rawat inap), data resume medis untuk dicetak,
/// dan informed consent. Hanya tenaga medis klinik ini yang boleh membuka (bukan owner / kasir).
/// </summary>
[ApiController]
[Route("api/rekam-medis")]
[Authorize(Roles = PeranMedis)]
public class RekamMedisController(AppDbContext db, IOptions<OutletOptions> opsiOutlet) : ControllerBase
{
    private const string PeranMedis = $"{Roles.Dokter},{Roles.Perawat},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();

    private static JsonObject Parse(string? json) => (json is null ? null : JsonNode.Parse(json)?.AsObject()) ?? new JsonObject();
    private static List<string> Resep(JsonObject d) => (d["resep"] as JsonArray ?? [])
        .Select(r => $"{r?["nama"]} · {r?["jumlah"]} · {r?["aturan"]}").ToList();
    private static List<string> HasilLab(JsonObject d) => (d["labOrders"] as JsonArray ?? [])
        .Where(l => l?["valid"]?.GetValue<bool>() == true).Select(l => $"{l?["nama"]}: {l?["hasil"]}").ToList();
    private static ConsentDto KeDto(InformedConsent c) => new(c.Id, c.Konteks, c.RefId, c.Tindakan, c.PenjelasanRisiko, c.Keputusan,
        c.NamaPenandatangan, c.Hubungan, c.Saksi, c.DokterNama, c.Waktu);

    // GET /api/rekam-medis/pasien/5  -> seluruh riwayat berobat pasien di klinik ini, terbaru di atas
    [HttpGet("pasien/{pasienId:int}")]
    public async Task<ActionResult<RekamMedisPasien>> Pasien(int pasienId)
    {
        var pasien = await db.Pasien.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pasienId && p.FacilityId == FacilityId);
        if (pasien is null) return NotFound("Pasien tidak ditemukan.");

        var rj = await db.Kunjungan.AsNoTracking().Include(k => k.Poli).Include(k => k.Dokter)
            .Where(k => k.PasienId == pasienId && k.FacilityId == FacilityId)
            .OrderByDescending(k => k.Tanggal).ThenByDescending(k => k.Id).Take(50).ToListAsync();
        var ids = rj.Select(k => k.Id).ToList();
        var detail = await db.KunjunganDetail.AsNoTracking().Where(d => ids.Contains(d.KunjunganId)).ToDictionaryAsync(d => d.KunjunganId, d => d.Data);

        // Obat yang diganti kasir (substitusi setara) ditampilkan ke dokter di riwayat: obat asli → pengganti + alasan.
        var substitusi = (await db.SubstitusiObat.AsNoTracking().Where(s => ids.Contains(s.KunjunganId)).OrderBy(s => s.Id).ToListAsync())
            .GroupBy(s => s.KunjunganId).ToDictionary(g => g.Key, g => g.Select(s =>
                $"Diganti kasir ({s.OlehNama}, {s.Waktu:dd MMM HH:mm}): {s.NamaAsal} → {s.NamaBaru} ×{s.Jumlah}. Alasan: {s.Alasan}").ToList());
        var rawatJalan = rj.Select(k =>
        {
            var d = Parse(detail.GetValueOrDefault(k.Id));
            return new RiwayatRawatJalan(k.Id, k.Tanggal, k.NomorAntrean, k.Poli?.Nama ?? "-", k.Dokter?.Nama, k.Penjamin, k.Status, k.Keluhan,
                d["diagnosis"]?.ToString(), d["soap"]?["asesmen"]?.ToString(), [.. Resep(d), .. substitusi.GetValueOrDefault(k.Id) ?? []], HasilLab(d), d["resume"]?["ringkasan"]?.ToString());
        }).ToList();

        var igd = await db.KunjunganIgd.AsNoTracking().Where(i => i.PasienId == pasienId && i.FacilityId == FacilityId)
            .OrderByDescending(i => i.Datang).Take(30)
            .Select(i => new RiwayatIgd(i.Id, i.Tanggal, i.Nomor, i.Triase, i.KeluhanUtama, i.DiagnosisKerja, i.Disposisi, i.Dokter!.Nama)).ToListAsync();
        var inap = await db.RawatInap.AsNoTracking().Where(r => r.PasienId == pasienId && r.FacilityId == FacilityId)
            .OrderByDescending(r => r.Masuk).Take(30)
            .Select(r => new RiwayatInap(r.Id, r.Nomor, r.Masuk, r.Keluar, r.Kamar!.Nama, r.DiagnosisMasuk, r.DiagnosisAkhir, r.CaraPulang, r.Dokter!.Nama)).ToListAsync();
        var consent = await db.InformedConsent.AsNoTracking().Where(c => c.PasienId == pasienId && c.FacilityId == FacilityId)
            .OrderByDescending(c => c.Waktu).ToListAsync();

        return new RekamMedisPasien(PasienDto.Dari(pasien), rawatJalan, igd, inap, consent.Select(KeDto).ToList());
    }

    // GET /api/rekam-medis/resume/12  -> data resume medis rawat jalan untuk dicetak
    [HttpGet("resume/{kunjunganId:int}")]
    public async Task<ActionResult<ResumeRawatJalan>> Resume(int kunjunganId)
    {
        var k = await db.Kunjungan.AsNoTracking().Include(x => x.Pasien).Include(x => x.Poli).Include(x => x.Dokter).Include(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        var d = Parse(await db.KunjunganDetail.AsNoTracking().Where(x => x.KunjunganId == kunjunganId).Select(x => x.Data).FirstOrDefaultAsync());
        var consent = await db.InformedConsent.AsNoTracking().Where(c => c.Konteks == "RJ" && c.RefId == kunjunganId && c.FacilityId == FacilityId).ToListAsync();
        // Nama outlet sama dengan yang tampil di aplikasi (mis. "Klinik Utama"); mode gabungan memakai nama di database.
        var namaFasilitas = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? k.Facility?.Nama ?? "";
        return new ResumeRawatJalan(PasienDto.Dari(k.Pasien!), namaFasilitas, k.Tanggal, k.NomorAntrean, k.Poli?.Nama ?? "-", k.Dokter?.Nama, k.Penjamin,
            d["vital"]?.DeepClone(), d["soap"]?.DeepClone(), d["diagnosis"]?.ToString(), Resep(d), HasilLab(d), d["resume"]?.DeepClone(),
            consent.Select(KeDto).ToList(),
            (d["diagnosisTambahan"] as JsonArray ?? []).Select(x => x?.ToString() ?? "").Where(x => x != "").ToList(),
            (d["tindakan"] as JsonArray ?? []).Select(t => $"{t?["nama"]}{(t?["jumlah"]?.GetValue<int>() is > 1 and var j ? " x" + j : "")}").ToList(),
            d["surat"]?.DeepClone(), k.Facility?.Alamat);
    }

    // GET /api/rekam-medis/consent?konteks=RJ&refId=12
    [HttpGet("consent")]
    public async Task<List<ConsentDto>> DaftarConsent([FromQuery] string konteks, [FromQuery] int refId) =>
        (await db.InformedConsent.AsNoTracking().Where(c => c.FacilityId == FacilityId && c.Konteks == konteks && c.RefId == refId)
            .OrderByDescending(c => c.Waktu).ToListAsync()).Select(KeDto).ToList();

    // POST /api/rekam-medis/consent  -> catat persetujuan / penolakan tindakan
    [HttpPost("consent")]
    [Authorize(Roles = $"{Roles.Dokter},{Roles.Perawat}")]
    public async Task<ActionResult<ConsentDto>> TambahConsent(ConsentRequest input)
    {
        int? pasienId = input.Konteks switch
        {
            "RJ" => await db.Kunjungan.Where(k => k.Id == input.RefId && k.FacilityId == FacilityId).Select(k => (int?)k.PasienId).FirstOrDefaultAsync(),
            "IGD" => await db.KunjunganIgd.Where(k => k.Id == input.RefId && k.FacilityId == FacilityId).Select(k => (int?)k.PasienId).FirstOrDefaultAsync(),
            _ => await db.RawatInap.Where(k => k.Id == input.RefId && k.FacilityId == FacilityId).Select(k => (int?)k.PasienId).FirstOrDefaultAsync(),
        };
        if (pasienId is null) return NotFound("Kunjungan tidak ditemukan.");

        var c = new InformedConsent
        {
            FacilityId = FacilityId, PasienId = pasienId.Value, Konteks = input.Konteks, RefId = input.RefId,
            Tindakan = input.Tindakan.Trim(), PenjelasanRisiko = input.PenjelasanRisiko.Trim(), Keputusan = input.Keputusan,
            NamaPenandatangan = input.NamaPenandatangan.Trim(), Hubungan = input.Hubungan.Trim(), Saksi = input.Saksi?.Trim(),
            DokterNama = User.FindFirstValue(AppClaims.Name) ?? "", OlehUserId = User.GetUserId(),
        };
        db.InformedConsent.Add(c);
        await db.SaveChangesAsync();
        return KeDto(c);
    }
}
