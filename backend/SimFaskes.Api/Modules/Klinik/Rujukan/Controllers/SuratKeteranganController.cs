using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record SuratKeteranganDto(int Id, string Nomor, string Jenis, int KunjunganId, string NomorAntrean, string Poli, DateOnly TanggalKunjungan,
    int PasienId, string NamaPasien, string Rm, string? JenisKelamin, DateOnly? TanggalLahir, string? Alamat, string? NoHp, string Status, string? Diagnosis,
    DateOnly? MulaiIstirahat, int LamaHari, string? Keperluan, string? Hasil, string? Catatan, string DokterNama, DateTime DiajukanPada,
    string? CatatanKembali, string? DikembalikanOleh, DateTime? DipanggilPada, string? DicetakOleh, DateTime? DicetakPada, int JumlahCetak, string? AlasanBatal,
    List<AuditRujukanDto>? Riwayat);
public record SuratKeteranganRequest(int KunjunganId, [Required, RegularExpression("^(SAKIT|SEHAT)$")] string Jenis, [StringLength(200)] string? Diagnosis,
    DateOnly? MulaiIstirahat, [Range(0, 30, ErrorMessage = "Lama istirahat 1 sampai 30 hari.")] int LamaHari, [StringLength(150)] string? Keperluan,
    [RegularExpression("^(SEHAT|TIDAK_SEHAT)$")] string? Hasil, [StringLength(200)] string? Catatan);

/// <summary>
/// Surat keterangan sakit & sehat: dokter mengajukan dari Pemeriksaan → pendaftaran memanggil pasien → dicetak di pendaftaran.
/// Isi surat hanya dokter yang mengubah (pendaftaran bisa mengembalikan dengan catatan). Satu surat per jenis per kunjungan.
/// </summary>
[ApiController]
[Route("api/surat-keterangan")]
[Authorize(Roles = $"{Roles.Dokter},{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
public class SuratKeteranganController(AppDbContext db, PelayananService pelayanan, IOptions<OutletOptions> opsiOutlet) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";
    private static readonly Dictionary<string, string> Judul = new() { ["SAKIT"] = "Surat sakit", ["SEHAT"] = "Surat sehat" };
    private static readonly Dictionary<string, string> LabelStatus = new()
        { [StatusRujukan.Diajukan] = "Diajukan dokter", [StatusRujukan.Dikembalikan] = "Dikembalikan ke dokter", [StatusRujukan.Dicetak] = "Dicetak", [StatusRujukan.Dibatalkan] = "Dibatalkan" };

    private IQueryable<SuratKeterangan> SuratSaya => db.SuratKeterangan.Include(s => s.Pasien).Include(s => s.Kunjungan).ThenInclude(k => k!.Poli)
        .Where(s => s.FacilityId == FacilityId);

    private async Task<SuratKeteranganDto> KeDtoAsync(SuratKeterangan s, bool riwayat)
    {
        var r = riwayat ? await db.AuditLog.AsNoTracking().Where(a => a.FacilityId == FacilityId && a.Konteks == "SKT" && a.RefId == s.Id).OrderBy(a => a.Waktu)
            .Select(a => new AuditRujukanDto(a.Waktu, a.OlehNama, a.Kolom, a.NilaiLama, a.NilaiBaru, a.Alasan)).ToListAsync() : null;
        var p = s.Pasien; var k = s.Kunjungan;
        return new SuratKeteranganDto(s.Id, s.Nomor, s.Jenis, s.KunjunganId, k?.NomorAntrean ?? "", k?.Poli?.Nama ?? "", k?.Tanggal ?? default, s.PasienId,
            p?.Nama ?? "", p?.NoRm ?? "", p?.JenisKelamin, p?.TanggalLahir, p?.Alamat, p?.NoHp, s.Status, s.Diagnosis, s.MulaiIstirahat, s.LamaHari, s.Keperluan, s.Hasil,
            s.Catatan, s.DokterNama, s.DiajukanPada, s.CatatanKembali, s.DikembalikanOleh, s.DipanggilPada, s.DicetakOleh, s.DicetakPada, s.JumlahCetak, s.AlasanBatal, r);
    }

    private void Catat(SuratKeterangan s, string kolom, string? lama, string? baru, string? alasan = null) =>
        Audit.Catat(db, User, "Surat Dokter", $"{Judul[s.Jenis]} {s.Nomor}", kolom, lama, baru, alasan, "SKT", s.Id);

    // GET /api/surat-keterangan  -> antrean pendaftaran: belum dicetak + 7 hari terakhir
    [HttpGet]
    public async Task<List<SuratKeteranganDto>> Daftar()
    {
        var sejak = DateTime.Today.AddDays(-7);
        var hasil = new List<SuratKeteranganDto>();
        foreach (var s in await SuratSaya.AsNoTracking().Where(s => s.Status == StatusRujukan.Diajukan || s.Status == StatusRujukan.Dikembalikan || s.DiajukanPada >= sejak)
                     .OrderByDescending(s => s.DiajukanPada).Take(200).ToListAsync())
            hasil.Add(await KeDtoAsync(s, false));
        return hasil;
    }

    // GET /api/surat-keterangan/ringkas  -> jumlah surat baru dari dokter (penanda di Pendaftaran)
    [HttpGet("ringkas")]
    public async Task<object> Ringkas() => new
    {
        baru = await db.SuratKeterangan.CountAsync(s => s.FacilityId == FacilityId && s.Status == StatusRujukan.Diajukan),
        dikembalikan = await db.SuratKeterangan.CountAsync(s => s.FacilityId == FacilityId && s.Status == StatusRujukan.Dikembalikan),
    };

    // GET /api/surat-keterangan/kunjungan/12  -> surat sakit/sehat kunjungan ini (dokter)
    [HttpGet("kunjungan/{kunjunganId:int}")]
    public async Task<List<SuratKeteranganDto>> PerKunjungan(int kunjunganId)
    {
        var hasil = new List<SuratKeteranganDto>();
        foreach (var s in await SuratSaya.AsNoTracking().Where(s => s.KunjunganId == kunjunganId && s.Status != StatusRujukan.Dibatalkan).ToListAsync())
            hasil.Add(await KeDtoAsync(s, true));
        return hasil;
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SuratKeteranganDto>> Detail(int id)
    {
        var s = await SuratSaya.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return s is null ? NotFound("Surat tidak ditemukan.") : await KeDtoAsync(s, true);
    }

    // POST /api/surat-keterangan  -> dokter mengajukan (atau memperbarui yang belum dicetak) surat sakit/sehat untuk kunjungan ini
    [HttpPost]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<SuratKeteranganDto>> Ajukan(SuratKeteranganRequest input)
    {
        var k = await db.Kunjungan.FirstOrDefaultAsync(x => x.Id == input.KunjunganId && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        if (input.Jenis == "SAKIT" && (input.MulaiIstirahat is null || input.LamaHari < 1)) return BadRequest("Isi tanggal mulai dan lama istirahat (hari).");
        if (input.Jenis == "SEHAT" && (string.IsNullOrWhiteSpace(input.Keperluan) || input.Hasil is null)) return BadRequest("Isi keperluan dan hasil pemeriksaan.");

        var s = await db.SuratKeterangan.FirstOrDefaultAsync(x => x.KunjunganId == k.Id && x.Jenis == input.Jenis && x.Status != StatusRujukan.Dibatalkan);
        if (s?.Status == StatusRujukan.Dicetak) return Conflict($"{Judul[input.Jenis]} kunjungan ini sudah dicetak. Minta pendaftaran mencetak ulang bila perlu.");
        var baru = s is null;
        if (s is null)
        {
            var awalan = $"{(input.Jenis == "SAKIT" ? "SKS" : "SKSH")}-{DateTime.Now:yyMM}-";
            var urut = await db.SuratKeterangan.CountAsync(x => x.FacilityId == FacilityId && x.Nomor.StartsWith(awalan)) + 1;
            s = new SuratKeterangan { FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", Jenis = input.Jenis, KunjunganId = k.Id, PasienId = k.PasienId };
            db.SuratKeterangan.Add(s);
        }
        static string? Rapi(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        s.Diagnosis = Rapi(input.Diagnosis); s.MulaiIstirahat = input.Jenis == "SAKIT" ? input.MulaiIstirahat : null; s.LamaHari = input.Jenis == "SAKIT" ? input.LamaHari : 0;
        s.Keperluan = input.Jenis == "SEHAT" ? Rapi(input.Keperluan) : null; s.Hasil = input.Jenis == "SEHAT" ? input.Hasil : null; s.Catatan = Rapi(input.Catatan);
        s.DokterNama = NamaSaya; s.DokterUserId = User.GetUserId();
        var lama = s.Status;
        s.Status = StatusRujukan.Diajukan; s.DiajukanPada = DateTime.Now;
        await db.SaveChangesAsync();
        Catat(s, "Status", baru ? null : LabelStatus[lama], "Diajukan dokter", baru ? null : "Diperbarui dokter");
        await db.SaveChangesAsync();
        return await KeDtoAsync((await SuratSaya.FirstAsync(x => x.Id == s.Id)), true);
    }

    private Task<SuratKeterangan?> AmbilAsync(int id) => SuratSaya.FirstOrDefaultAsync(x => x.Id == id);

    // POST /api/surat-keterangan/5/panggil  -> pendaftaran memanggil pasien
    [HttpPost("{id:int}/panggil")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<SuratKeteranganDto>> Panggil(int id)
    {
        var s = await AmbilAsync(id);
        if (s is null) return NotFound("Surat tidak ditemukan.");
        if (s.Status != StatusRujukan.Diajukan) return Conflict("Surat ini tidak sedang menunggu di pendaftaran.");
        s.DipanggilPada = DateTime.Now;
        Catat(s, "Pasien dipanggil", null, NamaSaya);
        await db.SaveChangesAsync();
        return await KeDtoAsync(s, true);
    }

    // POST /api/surat-keterangan/5/kembalikan  -> isi surat salah: kembali ke dokter dengan catatan
    [HttpPost("{id:int}/kembalikan")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<SuratKeteranganDto>> Kembalikan(int id, CatatanRujukanRequest input)
    {
        var s = await AmbilAsync(id);
        if (s is null) return NotFound("Surat tidak ditemukan.");
        if (s.Status != StatusRujukan.Diajukan) return Conflict("Hanya surat yang diajukan dokter yang bisa dikembalikan.");
        s.Status = StatusRujukan.Dikembalikan; s.CatatanKembali = input.Catatan.Trim(); s.DikembalikanOleh = NamaSaya;
        Catat(s, "Status", "Diajukan dokter", "Dikembalikan ke dokter", s.CatatanKembali);
        await db.SaveChangesAsync();
        return await KeDtoAsync(s, true);
    }

    // POST /api/surat-keterangan/5/cetak  -> pendaftaran mencetak (cetak ulang dicatat)
    [HttpPost("{id:int}/cetak")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<SuratKeteranganDto>> Cetak(int id)
    {
        var s = await AmbilAsync(id);
        if (s is null) return NotFound("Surat tidak ditemukan.");
        if (s.Status is not (StatusRujukan.Diajukan or StatusRujukan.Dicetak)) return Conflict("Surat ini dikembalikan ke dokter atau dibatalkan.");
        var lama = s.Status;
        s.Status = StatusRujukan.Dicetak; s.DicetakOleh = NamaSaya; s.DicetakPada = DateTime.Now; s.JumlahCetak++;
        Catat(s, "Status", LabelStatus[lama], s.JumlahCetak > 1 ? $"Dicetak ulang (ke-{s.JumlahCetak})" : "Dicetak");
        await db.SaveChangesAsync();
        return await KeDtoAsync(s, true);
    }

    // POST /api/surat-keterangan/5/batal  -> dibatalkan sebelum dicetak (alasan wajib)
    [HttpPost("{id:int}/batal")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Dokter}")]
    public async Task<ActionResult<SuratKeteranganDto>> Batal(int id, CatatanRujukanRequest input)
    {
        var s = await AmbilAsync(id);
        if (s is null) return NotFound("Surat tidak ditemukan.");
        if (s.Status is StatusRujukan.Dicetak or StatusRujukan.Dibatalkan) return Conflict("Surat yang sudah dicetak atau dibatalkan tidak bisa dibatalkan.");
        var lama = s.Status;
        s.Status = StatusRujukan.Dibatalkan; s.AlasanBatal = input.Catatan.Trim();
        Catat(s, "Status", LabelStatus[lama], "Dibatalkan", s.AlasanBatal);
        await db.SaveChangesAsync();
        return await KeDtoAsync(s, true);
    }

    // GET /api/surat-keterangan/5/cetak  -> data surat siap cetak (+ tanda vital kunjungan untuk surat sehat)
    [HttpGet("{id:int}/cetak")]
    public async Task<ActionResult<object>> DataCetak(int id)
    {
        var s = await SuratSaya.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s is null) return NotFound("Surat tidak ditemukan.");
        if (s.Status is not (StatusRujukan.Diajukan or StatusRujukan.Dicetak)) return Conflict("Surat ini dikembalikan ke dokter atau dibatalkan.");
        var f = await db.Facility.AsNoTracking().FirstAsync(x => x.Id == FacilityId);
        var vital = (await pelayanan.BacaDetailAsync(s.KunjunganId))["vital"] as JsonObject;
        string? V(string kunci) => vital?[kunci]?.ToString();
        return new
        {
            surat = await KeDtoAsync(s, false), namaFasilitas = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? f.Nama, alamatFasilitas = f.Alamat,
            vital = new { tinggi = V("tinggi"), berat = V("berat"), tensi = V("tensi"), nadi = V("nadi"), suhu = V("suhu") },
        };
    }
}
