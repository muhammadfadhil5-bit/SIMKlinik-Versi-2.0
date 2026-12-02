using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record KamarDto(int Id, string Kode, string Nama, string Kelas, decimal TarifPerHari, int JumlahBed, int Terisi, List<int> BedTerisi);
public record CatatanInapDto(long Id, string Jenis, string Profesi, string? Subjektif, string? Objektif, string? Asesmen, string? Rencana,
    string? Instruksi, string? Keterangan, DateTime Waktu, string OlehNama);
public record RawatInapDto(int Id, string Nomor, int PasienId, string Nama, string Rm, string? Alergi, int KamarId, string Kamar, string Kelas,
    int NomorBed, int? DokterId, string? Dokter, string Penjamin, string AsalMasuk, string DiagnosisMasuk, DateTime Masuk, DateTime? Keluar,
    int HariRawat, string Status, string? CaraPulang, string? DiagnosisAkhir, string? RingkasanPulang, string? InstruksiPulang,
    decimal TarifKamar, int JumlahVisite, decimal BiayaKamar, decimal BiayaVisite, decimal Total, decimal DibayarPasien, string? MetodeBayar,
    List<CatatanInapDto>? Catatan, decimal BiayaObat = 0, decimal BiayaTindakan = 0, decimal BiayaBhp = 0, decimal BiayaLab = 0, string? KodeTarifKamar = null,
    string? NamaPenjamin = null, decimal DitanggungPenjamin = 0, List<PeriodePenjaminDto>? PeriodePenjamin = null);
public record PeriodePenjaminDto(int Id, string Kategori, string Nama, string? NomorKartu, DateTime Mulai, DateTime? Selesai, string? Alasan, string OlehNama);
public record GantiPenjaminRequest(int? PenjaminPasienId, [StringLength(30)] string? Kategori,
    [Required(ErrorMessage = "Tulis alasan penggantian penjamin."), StringLength(300, MinimumLength = 3, ErrorMessage = "Tulis alasan penggantian penjamin.")] string Alasan);
public record AdmisiBaruRequest(int PasienId, int KamarId, int? DokterId, [Required, StringLength(50)] string Penjamin,
    [Required, RegularExpression("^(IGD|Poli|Rujukan)$")] string AsalMasuk,
    [Required(ErrorMessage = "Isi diagnosis masuk."), StringLength(200)] string DiagnosisMasuk,
    int? KunjunganId = null, int? PenjaminPasienId = null);
public record CatatanInapRequest([Required, RegularExpression("^(CPPT|VISITE)$")] string Jenis,
    [StringLength(1000)] string? Subjektif, [StringLength(1000)] string? Objektif, [StringLength(1000)] string? Asesmen,
    [StringLength(1000)] string? Rencana, [StringLength(1000)] string? Instruksi);
public record PindahKamarRequest(int KamarId, [StringLength(200)] string? Alasan);
public record PulangRequest([Required, StringLength(50)] string CaraPulang, [Required(ErrorMessage = "Isi diagnosis akhir."), StringLength(200)] string DiagnosisAkhir,
    [Required(ErrorMessage = "Isi ringkasan perawatan."), StringLength(2000)] string RingkasanPulang, [StringLength(1000)] string? InstruksiPulang);

/// <summary>Rawat inap: kamar & bed, admisi, CPPT, visite, pindah kamar, pulang, dan pelunasan di kasir.</summary>
[ApiController]
[Route("api/rawat-inap")]
[Authorize(Roles = PeranLihat)]
public class RawatInapController(AppDbContext db, RawatInapService layanan) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.Dokter},{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private IQueryable<RawatInap> RawatInapSaya => db.RawatInap.Include(r => r.Pasien).Include(r => r.Kamar).Include(r => r.Dokter).Include(r => r.Segmen)
        .Where(r => r.FacilityId == FacilityId);

    /// <summary>Selama dirawat angka biaya = tagihan berjalan (dihitung ulang); setelah pulang = angka yang tersimpan saat pulang.</summary>
    private async Task<RawatInapDto> KeDtoAsync(RawatInap r, bool denganCatatan)
    {
        RincianTagihan? t = r.Status == StatusInap.Dirawat ? await TagihanLayanan.RawatInapAsync(db, r) : null;
        var visite = r.Catatan.Count(c => c.Jenis == "VISITE");
        var hari = t?.HariRawat ?? TagihanLayanan.HitungKamar(r.Segmen, r.Keluar ?? DateTime.Now).Sum(x => x.Hari);
        if (hari == 0) hari = RawatInapService.HariRawat(r.Masuk, r.Keluar ?? DateTime.Now);
        return new RawatInapDto(r.Id, r.Nomor, r.PasienId, r.Pasien?.Nama ?? "", r.Pasien?.NoRm ?? "", r.Pasien?.Alergi, r.KamarId, r.Kamar?.Nama ?? "",
            r.Kamar?.Kelas ?? "", r.NomorBed, r.DokterId, r.Dokter?.Nama, r.Penjamin, r.AsalMasuk, r.DiagnosisMasuk, r.Masuk, r.Keluar, hari, r.Status,
            r.CaraPulang, r.DiagnosisAkhir, r.RingkasanPulang, r.InstruksiPulang, r.Kamar?.TarifPerHari ?? 0, visite,
            t?.Kamar ?? r.BiayaKamar, t?.Visite ?? r.BiayaVisite, t?.Total ?? r.Total,
            r.DibayarPasien, r.MetodeBayar,
            denganCatatan ? r.Catatan.OrderByDescending(c => c.Waktu).Select(c => new CatatanInapDto(c.Id, c.Jenis, c.Profesi, c.Subjektif, c.Objektif,
                c.Asesmen, c.Rencana, c.Instruksi, c.Keterangan, c.Waktu, c.OlehNama)).ToList() : null,
            t?.Obat ?? r.BiayaObat, t?.Tindakan ?? r.BiayaTindakan, t?.Bhp ?? r.BiayaBhp, t?.Lab ?? r.BiayaLab, r.Kamar?.KodeTarif,
            r.NamaPenjamin ?? r.Penjamin, r.DitanggungPenjamin,
            denganCatatan ? (await TagihanLayanan.PeriodeAsync(db, r)).Select(p => new PeriodePenjaminDto(p.Id, p.Kategori, p.Nama, p.NomorKartu, p.Mulai, p.Selesai, p.Alasan, p.OlehNama)).ToList() : null);
    }

    // GET /api/rawat-inap/kamar  -> kamar beserta bed yang terisi
    [HttpGet("kamar")]
    public async Task<List<KamarDto>> Kamar()
    {
        var kamar = await db.Kamar.AsNoTracking().Where(k => k.FacilityId == FacilityId && k.Aktif).OrderBy(k => k.Kode).ToListAsync();
        var terisi = await db.RawatInap.AsNoTracking().Where(r => r.FacilityId == FacilityId && r.Status == StatusInap.Dirawat)
            .Select(r => new { r.KamarId, r.NomorBed }).ToListAsync();
        return kamar.Select(k =>
        {
            var bed = terisi.Where(t => t.KamarId == k.Id).Select(t => t.NomorBed).OrderBy(b => b).ToList();
            return new KamarDto(k.Id, k.Kode, k.Nama, k.Kelas, k.TarifPerHari, k.JumlahBed, bed.Count, bed);
        }).ToList();
    }

    // GET /api/rawat-inap  -> pasien yang sedang dirawat + menunggu pelunasan + pulang hari ini
    [HttpGet]
    public async Task<List<RawatInapDto>> Daftar()
    {
        var hariIni = DateTime.Today;
        var daftar = await RawatInapSaya.Include(r => r.Catatan).AsNoTracking()
            .Where(r => r.Status != StatusInap.Pulang || r.Keluar >= hariIni).OrderBy(r => r.Status).ThenBy(r => r.Masuk).ToListAsync();
        var hasil = new List<RawatInapDto>();
        foreach (var r in daftar) hasil.Add(await KeDtoAsync(r, false));
        return hasil;
    }

    // GET /api/rawat-inap/5/tagihan  -> rincian tagihan berjalan (kamar per segmen, visite, obat, BHP, tindakan, lab)
    [HttpGet("{id:int}/tagihan")]
    public async Task<ActionResult<RincianTagihan>> Tagihan(int id)
    {
        var r = await RawatInapSaya.Include(x => x.Catatan).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return r is null ? NotFound("Data rawat inap tidak ditemukan.") : await TagihanLayanan.RawatInapAsync(db, r);
    }

    // GET /api/rawat-inap/5  -> detail termasuk CPPT
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RawatInapDto>> Detail(int id)
    {
        var r = await RawatInapSaya.Include(x => x.Catatan).AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return r is null ? NotFound("Data rawat inap tidak ditemukan.") : await KeDtoAsync(r, true);
    }

    // POST /api/rawat-inap  -> admisi dari poli atau rujukan (dari IGD lewat disposisi IGD)
    [HttpPost]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.Dokter},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RawatInapDto>> Admisi(AdmisiBaruRequest input)
    {
        try
        {
            var ri = await layanan.AdmisiAsync(FacilityId, new AdmisiRequest(input.PasienId, input.KamarId, input.DokterId, input.Penjamin,
                input.AsalMasuk, input.DiagnosisMasuk, KunjunganRawatJalanId: input.KunjunganId, PenjaminPasienId: input.PenjaminPasienId), User);
            return StatusCode(201, await Detail(ri.Id) is { Value: { } dto } ? dto : null);
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    private async Task<RawatInap?> AmbilAsync(int id) => await RawatInapSaya.Include(r => r.Catatan).AsSplitQuery().FirstOrDefaultAsync(r => r.Id == id);

    // POST /api/rawat-inap/5/catatan  -> CPPT (perawat/dokter) atau visite (dokter saja; masuk tagihan & honor dokter)
    [HttpPost("{id:int}/catatan")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Dokter}")]  // catatan klinis format SOAP: bukan untuk kepala klinik
    public async Task<ActionResult<RawatInapDto>> Catatan(int id, CatatanInapRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Data rawat inap tidak ditemukan.");
        if (r.Status != StatusInap.Dirawat) return Conflict("Pasien sudah pulang.");
        var dokter = User.IsInRole(Roles.Dokter) || User.HasClaim(AppClaims.Role, Roles.Dokter);
        if (input.Jenis == "VISITE" && !dokter) return StatusCode(403, "Visite hanya dicatat oleh dokter.");
        if (new[] { input.Subjektif, input.Objektif, input.Asesmen, input.Rencana, input.Instruksi }.All(string.IsNullOrWhiteSpace))
            return BadRequest("Isi minimal satu bagian catatan.");

        // Tarif visite disalin dari Master Tarif pusat saat dicatat (perubahan tarif tidak mengubah visite lama).
        var tarifVisite = input.Jenis == "VISITE" ? (await TagihanLayanan.TarifAsync(db, FacilityId, KategoriTarif.Visite))?.Harga ?? 0 : 0;
        r.Catatan.Add(new CatatanInap
        {
            Tarif = tarifVisite,
            Jenis = input.Jenis, Profesi = dokter ? "Dokter" : User.HasClaim(AppClaims.Role, Roles.Perawat) ? "Perawat" : "Kepala Klinik", Subjektif = input.Subjektif?.Trim(), Objektif = input.Objektif?.Trim(),
            Asesmen = input.Asesmen?.Trim(), Rencana = input.Rencana?.Trim(), Instruksi = input.Instruksi?.Trim(),
            OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        if (input.Jenis == "VISITE")
            Outlet.Kiriman.Catat(db, "Visite Dokter", $"Visite {r.Nomor} oleh {NamaSaya}",
                data: new(r.Penjamin, r.Kamar?.Nama, NamaSaya, null, DateOnly.FromDateTime(DateTime.Now)));
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rawat-inap/5/pindah-kamar
    [HttpPost("{id:int}/pindah-kamar")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Pendaftaran},{Roles.Dokter},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RawatInapDto>> PindahKamar(int id, PindahKamarRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Data rawat inap tidak ditemukan.");
        if (r.Status != StatusInap.Dirawat) return Conflict("Pasien sudah pulang.");
        if (input.KamarId == r.KamarId) return BadRequest("Pasien sudah di kamar ini.");
        var kamar = await db.Kamar.FirstOrDefaultAsync(k => k.Id == input.KamarId && k.FacilityId == FacilityId && k.Aktif);
        if (kamar is null) return BadRequest("Kamar tidak tersedia.");
        var bed = await layanan.BedKosongAsync(kamar, r.Id);
        if (bed is null) return Conflict($"{kamar.Nama} penuh.");

        var lama = r.Kamar?.Nama;
        // Segmen kamar lama ditutup, segmen baru dibuka dengan tarif kamar baru (biaya kamar dihitung per segmen).
        var sekarang = DateTime.Now;
        foreach (var sg in r.Segmen.Where(x => x.Selesai is null)) sg.Selesai = sekarang;
        if (r.Segmen.Count == 0 && r.Kamar is not null)   // data lama sebelum ada segmen
            r.Segmen.Add(new SegmenKamar { KamarId = r.KamarId, NamaKamar = r.Kamar.Nama, Kelas = r.Kamar.Kelas, KodeTarif = r.Kamar.KodeTarif,
                TarifPerHari = r.Kamar.TarifPerHari, NomorBed = r.NomorBed, Mulai = r.Masuk, Selesai = sekarang });
        r.Segmen.Add(RawatInapService.SegmenBaru(kamar, bed.Value, sekarang));
        r.KamarId = kamar.Id; r.Kamar = kamar; r.NomorBed = bed.Value;
        r.Catatan.Add(new CatatanInap
        {
            Jenis = "CPPT", Profesi = "Admisi", Keterangan = $"Pindah dari {lama} ke {kamar.Nama} bed {bed}{(string.IsNullOrWhiteSpace(input.Alasan) ? "" : $": {input.Alasan.Trim()}")}",
            OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rawat-inap/5/penjamin  -> ganti penjamin di tengah perawatan: periode lama ditutup sekarang, periode baru dibuka.
    // Item sebelum waktu penggantian tetap di penjamin lama, sesudahnya di penjamin baru; kamar dipotong per hari (sensus tengah malam).
    [HttpPost("{id:int}/penjamin")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RawatInapDto>> GantiPenjamin(int id, GantiPenjaminRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Data rawat inap tidak ditemukan.");
        if (r.Status == StatusInap.Pulang) return Conflict("Tagihan rawat inap ini sudah lunas. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik).");
        PilihanPenjamin baru;
        try { baru = await PenjaminLayanan.TentukanAsync(db, FacilityId, r.PasienId, input.PenjaminPasienId, input.Kategori); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        var periode = await db.PeriodePenjaminInap.Where(p => p.RawatInapId == r.Id).OrderBy(p => p.Mulai).ToListAsync();
        var sekarang = r.Status == StatusInap.MenungguBayar && r.Keluar is { } keluar && keluar < DateTime.Now ? keluar : DateTime.Now;
        if (periode.Count == 0)   // data lama sebelum multi-penjamin: periode awal dari penjamin episode
        {
            var awal = new PeriodePenjaminInap { RawatInapId = r.Id, Kategori = r.Penjamin, Nama = r.NamaPenjamin ?? r.Penjamin, NomorKartu = r.NoKartuPenjamin, Mulai = r.Masuk, OlehNama = "sistem" };
            db.PeriodePenjaminInap.Add(awal); periode.Add(awal);
        }
        var aktif = periode[^1];
        if (aktif.Kategori == baru.Kategori && aktif.Nama == baru.Nama && aktif.NomorKartu == baru.NomorKartu) return BadRequest("Penjamin itu sudah dipakai sekarang.");
        aktif.Selesai = sekarang;
        db.PeriodePenjaminInap.Add(new PeriodePenjaminInap
        {
            RawatInapId = r.Id, Kategori = baru.Kategori, Nama = baru.Nama, NomorKartu = baru.NomorKartu, PenjaminPasienId = baru.Id, Mulai = sekarang,
            Alasan = input.Alasan.Trim(), OlehNama = NamaSaya,
        });
        Audit.Catat(db, User, "Rawat Inap", $"Penjamin {r.Nomor}", "Penjamin", $"{aktif.Nama}{(aktif.NomorKartu is null ? "" : " " + aktif.NomorKartu)}",
            $"{baru.Nama}{(baru.NomorKartu is null ? "" : " " + baru.NomorKartu)} (mulai {sekarang:dd MMM HH:mm})", input.Alasan, "RI", r.Id);
        r.Penjamin = baru.Kategori; r.NamaPenjamin = baru.Nama; r.NoKartuPenjamin = baru.NomorKartu;
        await db.SaveChangesAsync();
        if (r.Status == StatusInap.MenungguBayar) { TagihanLayanan.SimpanTotalRi(r, await TagihanLayanan.RawatInapAsync(db, r)); await db.SaveChangesAsync(); }
        return await KeDtoAsync(r, true);
    }

    // POST /api/rawat-inap/5/pulang  -> dokter memulangkan pasien; biaya dihitung, bed dikosongkan, lanjut pelunasan di kasir
    [HttpPost("{id:int}/pulang")]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<RawatInapDto>> Pulang(int id, PulangRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Data rawat inap tidak ditemukan.");
        if (r.Status != StatusInap.Dirawat) return Conflict("Pasien sudah dipulangkan.");
        // Obat selama dirawat ikut ditagih. Permintaan yang belum diproses farmasi harus diserahkan atau dibatalkan dulu.
        var obat = await db.ResepLayanan.Where(x => x.FacilityId == FacilityId && x.Konteks == "RI" && x.RefId == r.Id
            && x.Status == StatusResepLayanan.Diminta).Select(x => x.Id).ToListAsync();
        if (obat.Count > 0)
            return Conflict("Masih ada permintaan obat yang belum diserahkan farmasi. Serahkan atau batalkan dulu.");

        r.Keluar = DateTime.Now;
        r.CaraPulang = input.CaraPulang.Trim(); r.DiagnosisAkhir = input.DiagnosisAkhir.Trim();
        r.RingkasanPulang = input.RingkasanPulang.Trim(); r.InstruksiPulang = input.InstruksiPulang?.Trim();
        foreach (var sg in r.Segmen.Where(x => x.Selesai is null)) sg.Selesai = r.Keluar;
        if (r.Segmen.Count == 0 && r.Kamar is not null)   // data lama sebelum ada segmen
            r.Segmen.Add(new SegmenKamar { KamarId = r.KamarId, NamaKamar = r.Kamar.Nama, Kelas = r.Kamar.Kelas, KodeTarif = r.Kamar.KodeTarif,
                TarifPerHari = r.Kamar.TarifPerHari, NomorBed = r.NomorBed, Mulai = r.Masuk, Selesai = r.Keluar });
        // Total = kamar per segmen + visite + obat & racikan + BHP + tindakan + lab (semua dari harga snapshot).
        TagihanLayanan.SimpanTotalRi(r, await TagihanLayanan.RawatInapAsync(db, r));
        r.Status = StatusInap.MenungguBayar;
        r.Catatan.Add(new CatatanInap { Jenis = "CPPT", Profesi = "Dokter", Keterangan = $"Pulang ({r.CaraPulang}). Diagnosis akhir: {r.DiagnosisAkhir}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya });
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }

    // POST /api/rawat-inap/5/bayar  -> kasir melunasi (BPJS Rp0); pendapatan dikirim ke cloud ERP
    [HttpPost("{id:int}/bayar")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<RawatInapDto>> Bayar(int id, BayarLayananRequest input)
    {
        var r = await AmbilAsync(id);
        if (r is null) return NotFound("Data rawat inap tidak ditemukan.");
        if (r.Status != StatusInap.MenungguBayar) return Conflict("Tagihan rawat inap ini belum siap atau sudah lunas.");
        // Multi-penjamin: tiap periode penjamin menanggung itemnya; pasien membayar bagian Umum + item yang dipindah ke tagihan pribadi.
        var tagihan = await TagihanLayanan.RawatInapAsync(db, r);
        TagihanLayanan.SimpanTotalRi(r, tagihan);
        r.DibayarPasien = tagihan.TotalPasien;
        r.DitanggungPenjamin = tagihan.TotalPenjamin;
        HasilSplit split;
        try { split = PembayaranSplit.Dari(r.DibayarPasien, input.Pembayaran, input.Metode); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        var metode = r.DibayarPasien == 0 ? r.Penjamin : split.Label;
        // Uang pasien hanya boleh diterima di dalam shift kasir yang terbuka (tagihan pasien Rp0 tidak memakai laci kas).
        var shift = await ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId());
        if (r.DibayarPasien > 0 && shift is null) return Conflict("Buka shift kasir dulu (modal awal) di halaman Kasir sebelum menerima pembayaran.");
        r.MetodeBayar = metode;
        r.DibayarPada = DateTime.Now;
        r.ShiftId = r.DibayarPasien > 0 ? shift?.Id : null;
        r.Status = StatusInap.Pulang;
        await PembayaranSplit.SimpanAsync(db, FacilityId, "RI", r.Id, r.Nomor, split, r.ShiftId, User.GetUserId());
        await PenilaianService.UndangAsync(db, FacilityId, "RI", r.Id, r.PasienId, $"Rawat inap · {r.Kamar?.Nama}{(r.Dokter is null ? "" : " · " + r.Dokter.Nama)}");
        Outlet.Kiriman.Catat(db, "Pembayaran Rawat Inap", $"Pelunasan {r.Nomor} ({metode})", r.DibayarPasien,
            new(r.Penjamin, r.Kamar?.Nama, r.Dokter?.Nama, null, DateOnly.FromDateTime(r.Keluar ?? DateTime.Now)));
        await db.SaveChangesAsync();
        return await KeDtoAsync(r, true);
    }
}
