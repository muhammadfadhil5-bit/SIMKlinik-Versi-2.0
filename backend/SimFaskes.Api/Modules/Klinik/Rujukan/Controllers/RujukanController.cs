using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record AuditRujukanDto(DateTime Waktu, string OlehNama, string Kolom, string? NilaiLama, string? NilaiBaru, string Alasan);
public record RujukanDto(int Id, string Nomor, int KunjunganId, string NomorAntrean, string Poli, DateOnly TanggalKunjungan, int PasienId, string NamaPasien,
    string Rm, string? JenisKelamin, DateOnly? TanggalLahir, string? Alamat, string? NoHp, string Status,
    string Diagnosis, string Alasan, string? RingkasanKlinis, string? TerapiDiberikan, string? Kondisi, string DokterNama,
    string FaskesTujuan, string? PoliTujuan, DateOnly? TanggalRencana, string Penjamin, string? NoKartu, string? NoRujukanBpjs,
    DateTime DiajukanPada, string? CatatanKembali, string? DikembalikanOleh, DateTime? DikembalikanPada, DateTime? DipanggilPada, string? DipanggilOleh,
    string? DifinalkanOleh, DateTime? DifinalkanPada, string? DicetakOleh, DateTime? DicetakPada, int JumlahCetak, string? AlasanBatal,
    List<AuditRujukanDto>? Riwayat);
public record RingkasRujukanDto(int Baru, int Dikembalikan, int Final);

/// <summary>Dokter: bagian medis (+ usulan tujuan). Kunjungan dari halaman Pemeriksaan.</summary>
public record RujukanDokterRequest(int KunjunganId,
    [Required(ErrorMessage = "Isi diagnosis."), StringLength(200)] string Diagnosis,
    [Required(ErrorMessage = "Isi alasan rujukan."), StringLength(500)] string Alasan,
    [StringLength(1000)] string? RingkasanKlinis, [StringLength(500)] string? TerapiDiberikan, [StringLength(200)] string? Kondisi,
    [Required(ErrorMessage = "Isi rumah sakit / faskes tujuan."), StringLength(150)] string FaskesTujuan, [StringLength(100)] string? PoliTujuan);

/// <summary>
/// Pendaftaran: hanya bagian administratif. Kolom medis ikut diterima supaya permintaan yang mencoba mengubahnya bisa DITOLAK tegas
/// (bukan diabaikan diam-diam): bagian medis hanya dokter.
/// </summary>
public record RujukanAdministrasiRequest(
    [Required(ErrorMessage = "Isi rumah sakit / faskes tujuan."), StringLength(150)] string FaskesTujuan, [StringLength(100)] string? PoliTujuan,
    DateOnly? TanggalRencana, [Required(ErrorMessage = "Pilih penjamin."), StringLength(50)] string Penjamin, [StringLength(30)] string? NoKartu,
    string? Diagnosis = null, string? Alasan = null, string? RingkasanKlinis = null, string? TerapiDiberikan = null, string? Kondisi = null);
public record CatatanRujukanRequest([Required(ErrorMessage = "Tulis catatan / alasan."), StringLength(300)] string Catatan);

/// <summary>
/// Surat rujukan keluar: dokter mengajukan (Diajukan dokter) → pendaftaran memanggil pasien, mengonfirmasi & melengkapi bagian administratif
/// (atau mengembalikan ke dokter dengan catatan) → Final → Dicetak. Bisa Dibatalkan sebelum dicetak.
/// Bagian medis hanya bisa diubah dokter; setiap perubahan tercatat di audit log dan terlihat oleh dokter.
/// Nomor rujukan BPJS masih SIMULASI (belum bridging PCare/VClaim).
/// </summary>
[ApiController]
[Route("api/rujukan")]
[Authorize(Roles = PeranLihat)]
public class RujukanController(AppDbContext db, Microsoft.Extensions.Options.IOptions<Outlet.OutletOptions> opsiOutlet) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Dokter},{Roles.Pendaftaran},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";
    private bool Dokter => User.HasClaim(AppClaims.Role, Roles.Dokter);
    private bool Pendaftaran => User.HasClaim(AppClaims.Role, Roles.Pendaftaran);

    private IQueryable<Rujukan> RujukanSaya => db.Rujukan.Include(r => r.Pasien).Include(r => r.Kunjungan).ThenInclude(k => k!.Poli)
        .Where(r => r.FacilityId == FacilityId);

    private async Task<RujukanDto> KeDtoAsync(Rujukan r, bool denganRiwayat)
    {
        List<AuditRujukanDto>? riwayat = null;
        if (denganRiwayat)
            riwayat = await db.AuditLog.AsNoTracking().Where(a => a.FacilityId == FacilityId && a.Konteks == "RUJ" && a.RefId == r.Id).OrderBy(a => a.Waktu)
                .Select(a => new AuditRujukanDto(a.Waktu, a.OlehNama, a.Kolom, a.NilaiLama, a.NilaiBaru, a.Alasan)).ToListAsync();
        var p = r.Pasien; var k = r.Kunjungan;
        return new RujukanDto(r.Id, r.Nomor, r.KunjunganId, k?.NomorAntrean ?? "", k?.Poli?.Nama ?? "", k?.Tanggal ?? default, r.PasienId, p?.Nama ?? "", p?.NoRm ?? "",
            p?.JenisKelamin, p?.TanggalLahir, p?.Alamat, p?.NoHp, r.Status, r.Diagnosis, r.Alasan, r.RingkasanKlinis, r.TerapiDiberikan, r.Kondisi, r.DokterNama,
            r.FaskesTujuan, r.PoliTujuan, r.TanggalRencana, r.Penjamin, r.NoKartu, r.NoRujukanBpjs, r.DiajukanPada, r.CatatanKembali, r.DikembalikanOleh,
            r.DikembalikanPada, r.DipanggilPada, r.DipanggilOleh, r.DifinalkanOleh, r.DifinalkanPada, r.DicetakOleh, r.DicetakPada, r.JumlahCetak, r.AlasanBatal, riwayat);
    }

    private void Catat(Rujukan r, string kolom, string? lama, string? baru, string? alasan = null) =>
        Audit.Catat(db, User, "Rujukan", $"Rujukan {r.Nomor}", kolom, lama, baru, alasan, "RUJ", r.Id);

    /// <summary>Ubah satu kolom dan catat di audit bila nilainya berubah.</summary>
    private void Ubah(Rujukan r, string kolom, string? lama, string? baru, Action<string?> set)
    {
        var a = string.IsNullOrWhiteSpace(lama) ? null : lama.Trim();
        var b = string.IsNullOrWhiteSpace(baru) ? null : baru.Trim();
        if (a == b) return;
        Catat(r, kolom, a, b);
        set(b);
    }

    // GET /api/rujukan?status=DIAJUKAN  -> antrean rujukan (pendaftaran), terbaru dulu; tanpa status: belum selesai + 7 hari terakhir
    [HttpGet]
    public async Task<List<RujukanDto>> Daftar([FromQuery] string? status)
    {
        var sejak = DateTime.Today.AddDays(-7);
        var q = RujukanSaya.AsNoTracking();
        q = status is { Length: > 0 } ? q.Where(r => r.Status == status)
            : q.Where(r => r.Status == StatusRujukan.Diajukan || r.Status == StatusRujukan.Dikembalikan || r.Status == StatusRujukan.Final || r.DiajukanPada >= sejak);
        var hasil = new List<RujukanDto>();
        foreach (var r in await q.OrderByDescending(r => r.DiajukanPada).Take(200).ToListAsync()) hasil.Add(await KeDtoAsync(r, false));
        return hasil;
    }

    // GET /api/rujukan/ringkas  -> penanda jumlah (rujukan baru dari dokter, dikembalikan, final belum dicetak)
    [HttpGet("ringkas")]
    public async Task<RingkasRujukanDto> Ringkas()
    {
        var s = await db.Rujukan.Where(r => r.FacilityId == FacilityId).GroupBy(r => r.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        int N(string st) => s.FirstOrDefault(x => x.Key == st)?.N ?? 0;
        return new RingkasRujukanDto(N(StatusRujukan.Diajukan), N(StatusRujukan.Dikembalikan), N(StatusRujukan.Final));
    }

    // GET /api/rujukan/saran  -> faskes & poli tujuan yang pernah dipakai (saran isian)
    [HttpGet("saran")]
    public async Task<object> Saran()
    {
        var faskes = await db.Rujukan.Where(r => r.FacilityId == FacilityId).GroupBy(r => r.FaskesTujuan).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(50).ToListAsync();
        var poli = await db.Rujukan.Where(r => r.FacilityId == FacilityId && r.PoliTujuan != null).GroupBy(r => r.PoliTujuan!).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(50).ToListAsync();
        return new { faskes, poli };
    }

    // GET /api/rujukan/kunjungan/12  -> rujukan kunjungan ini (untuk dokter di Pemeriksaan), termasuk riwayat perubahan
    [HttpGet("kunjungan/{kunjunganId:int}")]
    public async Task<ActionResult<RujukanDto?>> PerKunjungan(int kunjunganId)
    {
        var r = await RujukanSaya.AsNoTracking().Where(x => x.KunjunganId == kunjunganId && x.Status != StatusRujukan.Dibatalkan)
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        return r is null ? Ok(null) : await KeDtoAsync(r, true);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RujukanDto>> Detail(int id)
    {
        var r = await RujukanSaya.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return r is null ? NotFound("Rujukan tidak ditemukan.") : await KeDtoAsync(r, true);
    }

    // GET /api/rujukan/5/cetak  -> data surat rujukan siap cetak; hanya yang sudah FINAL (atau dicetak ulang)
    [HttpGet("{id:int}/cetak")]
    public async Task<ActionResult<object>> DataCetak(int id)
    {
        var r = await RujukanSaya.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status is not (StatusRujukan.Final or StatusRujukan.Dicetak)) return Conflict("Surat rujukan baru bisa dicetak setelah difinalkan pendaftaran.");
        var f = await db.Facility.AsNoTracking().FirstAsync(x => x.Id == FacilityId);
        var nama = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? f.Nama;
        return new { rujukan = await KeDtoAsync(r, false), namaFasilitas = nama, alamatFasilitas = f.Alamat, teleponFasilitas = f.Telepon };
    }

    private Task<Rujukan?> AmbilAsync(int id) => RujukanSaya.FirstOrDefaultAsync(x => x.Id == id);

    // POST /api/rujukan  -> dokter mengajukan rujukan (atau memperbarui yang masih diajukan/dikembalikan untuk kunjungan ini)
    [HttpPost]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<RujukanDto>> Ajukan(RujukanDokterRequest input)
    {
        var k = await db.Kunjungan.Include(x => x.Pasien).FirstOrDefaultAsync(x => x.Id == input.KunjunganId && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        var ada = await db.Rujukan.FirstOrDefaultAsync(r => r.KunjunganId == k.Id && r.Status != StatusRujukan.Dibatalkan);
        if (ada is not null) return await UbahMedis(ada.Id, input);

        var awalan = $"RUJ-{DateTime.Now:yyMM}-";
        var urut = await db.Rujukan.CountAsync(r => r.FacilityId == FacilityId && r.Nomor.StartsWith(awalan)) + 1;
        var bpjs = k.Penjamin == PelayananService.PenjaminBpjs;
        var r = new Rujukan
        {
            FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", KunjunganId = k.Id, PasienId = k.PasienId,
            Diagnosis = input.Diagnosis.Trim(), Alasan = input.Alasan.Trim(), RingkasanKlinis = Rapi(input.RingkasanKlinis), TerapiDiberikan = Rapi(input.TerapiDiberikan),
            Kondisi = Rapi(input.Kondisi), DokterNama = NamaSaya, DokterUserId = User.GetUserId(),
            FaskesTujuan = input.FaskesTujuan.Trim(), PoliTujuan = Rapi(input.PoliTujuan), Penjamin = k.Penjamin,
            NoKartu = bpjs ? k.Pasien?.NoBpjs : null, TanggalRencana = DateOnly.FromDateTime(DateTime.Today),
        };
        db.Rujukan.Add(r);
        await db.SaveChangesAsync();
        Catat(r, "Status", null, "Diajukan dokter", $"Tujuan usulan dokter: {r.FaskesTujuan}");
        await db.SaveChangesAsync();
        return StatusCode(201, await KeDtoAsync((await AmbilAsync(r.Id))!, true));
    }

    // PUT /api/rujukan/5/medis  -> HANYA dokter: bagian medis (+ usulan tujuan). Bila dikembalikan pendaftaran, rujukan diajukan lagi.
    [HttpPut("{id:int}/medis")]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<RujukanDto>> UbahMedis(int id, RujukanDokterRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status is not (StatusRujukan.Diajukan or StatusRujukan.Dikembalikan))
            return Conflict("Rujukan sudah final/dicetak/dibatalkan. Minta pendaftaran membatalkan bila perlu diganti.");
        Ubah(r, "Diagnosis", r.Diagnosis, input.Diagnosis, v => r.Diagnosis = v ?? "");
        Ubah(r, "Alasan rujukan", r.Alasan, input.Alasan, v => r.Alasan = v ?? "");
        Ubah(r, "Ringkasan klinis", r.RingkasanKlinis, input.RingkasanKlinis, v => r.RingkasanKlinis = v);
        Ubah(r, "Terapi diberikan", r.TerapiDiberikan, input.TerapiDiberikan, v => r.TerapiDiberikan = v);
        Ubah(r, "Kondisi", r.Kondisi, input.Kondisi, v => r.Kondisi = v);
        Ubah(r, "Faskes tujuan", r.FaskesTujuan, input.FaskesTujuan, v => r.FaskesTujuan = v ?? "");
        Ubah(r, "Poli tujuan", r.PoliTujuan, input.PoliTujuan, v => r.PoliTujuan = v);
        if (string.IsNullOrWhiteSpace(r.Diagnosis) || string.IsNullOrWhiteSpace(r.Alasan) || string.IsNullOrWhiteSpace(r.FaskesTujuan))
            return BadRequest("Diagnosis, alasan rujukan, dan faskes tujuan wajib diisi.");
        if (r.Status == StatusRujukan.Dikembalikan)
        {
            Catat(r, "Status", "Dikembalikan ke dokter", "Diajukan dokter", "Diperbaiki dokter");
            r.Status = StatusRujukan.Diajukan;
        }
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // PUT /api/rujukan/5/administrasi  -> HANYA pendaftaran: faskes & poli tujuan, tanggal rencana, penjamin. Bagian medis DITOLAK.
    [HttpPut("{id:int}/administrasi")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<RujukanDto>> UbahAdministrasi(int id, RujukanAdministrasiRequest input)
    {
        if (new[] { input.Diagnosis, input.Alasan, input.RingkasanKlinis, input.TerapiDiberikan, input.Kondisi }.Any(v => v is not null))
            return StatusCode(403, "Bagian medis (diagnosis, alasan, ringkasan klinis, terapi, kondisi) hanya bisa diubah dokter. Kembalikan ke dokter dengan catatan.");
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status != StatusRujukan.Diajukan) return Conflict("Hanya rujukan berstatus Diajukan dokter yang bisa diubah pendaftaran.");
        Ubah(r, "Faskes tujuan", r.FaskesTujuan, input.FaskesTujuan, v => r.FaskesTujuan = v ?? "");
        Ubah(r, "Poli tujuan", r.PoliTujuan, input.PoliTujuan, v => r.PoliTujuan = v);
        Ubah(r, "Tanggal rencana", r.TanggalRencana?.ToString("yyyy-MM-dd"), input.TanggalRencana?.ToString("yyyy-MM-dd"), _ => r.TanggalRencana = input.TanggalRencana);
        Ubah(r, "Penjamin", r.Penjamin, input.Penjamin, v => r.Penjamin = v ?? "");
        Ubah(r, "No. kartu", r.NoKartu, input.NoKartu, v => r.NoKartu = v);
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rujukan/5/panggil  -> pendaftaran memanggil pasien untuk konfirmasi tujuan rujukan
    [HttpPost("{id:int}/panggil")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<RujukanDto>> Panggil(int id)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status != StatusRujukan.Diajukan) return Conflict("Rujukan ini tidak sedang menunggu konfirmasi pendaftaran.");
        r.DipanggilPada = DateTime.Now; r.DipanggilOleh = NamaSaya;
        Catat(r, "Pasien dipanggil", null, $"Konfirmasi tujuan: {r.FaskesTujuan}");
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rujukan/5/kembalikan  -> pendaftaran mengembalikan ke dokter (mis. bagian medis salah), catatan wajib
    [HttpPost("{id:int}/kembalikan")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<RujukanDto>> Kembalikan(int id, CatatanRujukanRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status != StatusRujukan.Diajukan) return Conflict("Hanya rujukan berstatus Diajukan dokter yang bisa dikembalikan.");
        r.Status = StatusRujukan.Dikembalikan; r.CatatanKembali = input.Catatan.Trim(); r.DikembalikanOleh = NamaSaya; r.DikembalikanPada = DateTime.Now;
        Catat(r, "Status", "Diajukan dokter", "Dikembalikan ke dokter", r.CatatanKembali);
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rujukan/5/final  -> pendaftaran memfinalkan setelah pasien dipanggil & tujuan dikonfirmasi. BPJS: nomor rujukan SIMULASI.
    [HttpPost("{id:int}/final")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<RujukanDto>> Final(int id)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status != StatusRujukan.Diajukan) return Conflict("Hanya rujukan berstatus Diajukan dokter yang bisa difinalkan.");
        if (r.DipanggilPada is null) return Conflict("Panggil pasien dulu untuk memastikan rumah sakit tujuan sebelum memfinalkan.");
        if (r.TanggalRencana is null || string.IsNullOrWhiteSpace(r.FaskesTujuan) || string.IsNullOrWhiteSpace(r.Penjamin))
            return BadRequest("Lengkapi faskes tujuan, tanggal rencana rujukan, dan penjamin.");
        if (r.Penjamin == PelayananService.PenjaminBpjs)
        {
            if (string.IsNullOrWhiteSpace(r.NoKartu)) return BadRequest("Isi nomor kartu BPJS pasien.");
            // SIMULASI: belum bridging PCare/VClaim. Format mengikuti pola nomor rujukan (kode faskes + tanggal + urut).
            var kode = await db.Facility.Where(f => f.Id == FacilityId).Select(f => f.Kode).FirstAsync();
            r.NoRujukanBpjs ??= $"{kode}{DateTime.Now:yyMMdd}SIM{r.Id:D4}";
        }
        r.Status = StatusRujukan.Final; r.DifinalkanOleh = NamaSaya; r.DifinalkanPada = DateTime.Now;
        Catat(r, "Status", "Diajukan dokter", "Final", r.NoRujukanBpjs is null ? null : $"No. rujukan BPJS (simulasi) {r.NoRujukanBpjs}");
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rujukan/5/cetak  -> tandai dicetak (hanya yang sudah final); cetak ulang dicatat jumlahnya
    [HttpPost("{id:int}/cetak")]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<RujukanDto>> Cetak(int id)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status is not (StatusRujukan.Final or StatusRujukan.Dicetak)) return Conflict("Rujukan harus difinalkan pendaftaran sebelum dicetak.");
        var lama = r.Status;
        r.Status = StatusRujukan.Dicetak; r.DicetakOleh = NamaSaya; r.DicetakPada = DateTime.Now; r.JumlahCetak++;
        Catat(r, "Status", lama == StatusRujukan.Final ? "Final" : "Dicetak", r.JumlahCetak > 1 ? $"Dicetak ulang (ke-{r.JumlahCetak})" : "Dicetak");
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rujukan/5/batal  -> dibatalkan (pasien tidak jadi dirujuk / salah), alasan wajib. Yang sudah dicetak tidak bisa dibatalkan.
    [HttpPost("{id:int}/batal")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Dokter}")]
    public async Task<ActionResult<RujukanDto>> Batal(int id, CatatanRujukanRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Rujukan tidak ditemukan.");
        if (r.Status is StatusRujukan.Dicetak or StatusRujukan.Dibatalkan) return Conflict("Rujukan yang sudah dicetak atau dibatalkan tidak bisa dibatalkan.");
        var lama = r.Status;
        r.Status = StatusRujukan.Dibatalkan; r.AlasanBatal = input.Catatan.Trim(); r.DibatalkanOleh = NamaSaya; r.DibatalkanPada = DateTime.Now;
        Catat(r, "Status", lama, "Dibatalkan", r.AlasanBatal);
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    private static string? Rapi(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
