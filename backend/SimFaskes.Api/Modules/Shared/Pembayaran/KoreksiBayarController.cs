using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record TransaksiKasirDto(string Konteks, int RefId, string Nomor, string NamaPasien, string Penjamin, string Metode,
    decimal Dibayar, DateTime DibayarPada, bool AdaPengajuan);
public record PerubahanDto(string Kolom, string? NilaiLama, string? NilaiBaru);
public record KoreksiDto(int Id, string Konteks, int RefId, string Jenis, string? MetodeBaru, string? PenjaminBaru, string Alasan,
    string Nomor, string NamaPasien, string Penjamin, string MetodeSebelum, decimal NilaiDibayar, string Status,
    string DiajukanOleh, DateTime DiajukanPada, string? DiputuskanOleh, DateTime? DiputuskanPada, string? CatatanKeputusan,
    List<PerubahanDto> Perubahan);
public record AuditLogDto(long Id, DateTime Waktu, string OlehNama, string Modul, string Objek, string Kolom, string? NilaiLama, string? NilaiBaru, string Alasan);
public record AjukanKoreksiRequest(
    [Required, RegularExpression("^(RJ|IGD|RI)$")] string Konteks, int RefId,
    [Required, RegularExpression("^(METODE|BATAL)$")] string Jenis,
    [StringLength(50)] string? MetodeBaru, [StringLength(50)] string? PenjaminBaru,
    [Required(ErrorMessage = "Tulis alasan koreksi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record KeputusanRequest([StringLength(300)] string? Catatan);

/// <summary>
/// Koreksi transaksi kasir yang sudah tersimpan (spesifikasi final pembimbing):
/// - Kasir TIDAK bisa mengedit transaksi tersimpan; kasir hanya bisa mengajukan permintaan koreksi.
/// - Kepala klinik BISA mengedit transaksi tersimpan, langsung atau dengan menyetujui permintaan kasir; edit kepala klinik = approval.
/// - Setiap edit tercatat di audit log per kolom: siapa, kapan, kolom, nilai lama → nilai baru, dan alasan (wajib).
/// Edit yang didukung: ganti metode bayar (nominal tetap) dan batalkan pembayaran (uang dikembalikan, tagihan dibayar ulang;
/// bisa sekaligus mengganti penjamin). Obat yang sudah diserahkan tidak dikembalikan ke stok.
/// </summary>
[ApiController]
[Route("api/koreksi-bayar")]
[Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
public class KoreksiBayarController(AppDbContext db, PelayananService pelayanan, TindakanService tindakan) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";
    private static readonly Dictionary<string, string> NamaKonteks = new() { ["RJ"] = "Pembayaran rawat jalan", ["IGD"] = "Pembayaran IGD", ["RI"] = "Pelunasan rawat inap" };
    private static string Rupiah(decimal n) => "Rp" + n.ToString("#,0", CultureInfo.GetCultureInfo("id-ID"));

    private async Task<KoreksiDto> KeDtoAsync(KoreksiPembayaran k)
    {
        var perubahan = await db.AuditLog.AsNoTracking().Where(a => a.KoreksiId == k.Id).OrderBy(a => a.Id)
            .Select(a => new PerubahanDto(a.Kolom, a.NilaiLama, a.NilaiBaru)).ToListAsync();
        return new(k.Id, k.Konteks, k.RefId, k.Jenis, k.MetodeBaru, k.PenjaminBaru, k.Alasan, k.Nomor, k.NamaPasien, k.Penjamin,
            k.MetodeSebelum, k.NilaiDibayar, k.Status, k.DiajukanOleh, k.DiajukanPada, k.DiputuskanOleh, k.DiputuskanPada, k.CatatanKeputusan, perubahan);
    }

    /// <summary>Pembayaran yang tersimpan (rawat jalan, IGD, rawat inap) dalam rentang waktu, terbaru di atas.</summary>
    private async Task<List<TransaksiKasirDto>> TransaksiAsync(DateTime mulai, DateTime sampai, string? konteks = null, int? refId = null)
    {
        var menunggu = (await db.KoreksiPembayaran.Where(k => k.FacilityId == FacilityId && k.Status == StatusKoreksi.Menunggu)
            .Select(k => new { k.Konteks, k.RefId }).ToListAsync()).Select(k => $"{k.Konteks}:{k.RefId}").ToHashSet();
        var hasil = new List<TransaksiKasirDto>();
        if (konteks is null or "RJ")
            hasil.AddRange(await db.Pembayaran.AsNoTracking()
                .Where(p => p.FacilityId == FacilityId && p.DibayarPada >= mulai && p.DibayarPada < sampai && (refId == null || p.KunjunganId == refId))
                .Select(p => new TransaksiKasirDto("RJ", p.KunjunganId, p.Kunjungan!.NomorAntrean, p.Kunjungan.Pasien!.Nama, p.Penjamin, p.MetodeBayar,
                    p.DibayarPasien, p.DibayarPada, false)).ToListAsync());
        if (konteks is null or "IGD")
            hasil.AddRange(await db.KunjunganIgd.AsNoTracking()
                .Where(i => i.FacilityId == FacilityId && i.Status == StatusIgd.Selesai && i.DibayarPada >= mulai && i.DibayarPada < sampai && (refId == null || i.Id == refId))
                .Select(i => new TransaksiKasirDto("IGD", i.Id, i.Nomor, i.Pasien!.Nama, i.Penjamin, i.MetodeBayar ?? "", i.DibayarPasien, i.DibayarPada!.Value, false))
                .ToListAsync());
        if (konteks is null or "RI")
            hasil.AddRange(await db.RawatInap.AsNoTracking()
                .Where(r => r.FacilityId == FacilityId && r.Status == StatusInap.Pulang && r.DibayarPada >= mulai && r.DibayarPada < sampai && (refId == null || r.Id == refId))
                .Select(r => new TransaksiKasirDto("RI", r.Id, r.Nomor, r.Pasien!.Nama, r.Penjamin, r.MetodeBayar ?? "", r.DibayarPasien, r.DibayarPada!.Value, false))
                .ToListAsync());
        return [.. hasil.OrderByDescending(t => t.DibayarPada).Select(t => t with { AdaPengajuan = menunggu.Contains($"{t.Konteks}:{t.RefId}") })];
    }

    /// <summary>Satu transaksi tersimpan (tanpa batas tanggal), atau null bila belum/tidak lagi tercatat lunas.</summary>
    private async Task<TransaksiKasirDto?> CariAsync(string konteks, int refId) =>
        (await TransaksiAsync(DateTime.MinValue, DateTime.MaxValue, konteks, refId)).FirstOrDefault();

    // GET /api/koreksi-bayar/transaksi?tanggal=2026-11-29  -> transaksi tersimpan pada tanggal itu (default hari ini)
    [HttpGet("transaksi")]
    public Task<List<TransaksiKasirDto>> Transaksi([FromQuery] DateOnly? tanggal)
    {
        var hari = (tanggal ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
        return TransaksiAsync(hari, hari.AddDays(1));
    }

    // GET /api/koreksi-bayar?status=MENUNGGU  -> daftar pengajuan/koreksi (terbaru di atas), beserta perubahan yang tercatat
    [HttpGet]
    public async Task<List<KoreksiDto>> Daftar([FromQuery] string? status)
    {
        var daftar = await db.KoreksiPembayaran.AsNoTracking()
            .Where(k => k.FacilityId == FacilityId && (status == null || k.Status == status))
            .OrderByDescending(k => k.DiajukanPada).Take(100).ToListAsync();
        var hasil = new List<KoreksiDto>();
        foreach (var k in daftar) hasil.Add(await KeDtoAsync(k));
        return hasil;
    }

    // GET /api/koreksi-bayar/audit  -> audit log perubahan transaksi (kepala klinik)
    [HttpGet("audit")]
    [Authorize(Roles = Roles.KepalaKlinik)]
    public async Task<List<AuditLogDto>> Audit() =>
        await db.AuditLog.AsNoTracking().Where(a => a.FacilityId == FacilityId).OrderByDescending(a => a.Id).Take(200)
            .Select(a => new AuditLogDto(a.Id, a.Waktu, a.OlehNama, a.Modul, a.Objek, a.Kolom, a.NilaiLama, a.NilaiBaru, a.Alasan)).ToListAsync();

    /// <summary>Periksa isian koreksi terhadap transaksi; null = valid, selain itu pesan galat.</summary>
    private static string? Periksa(AjukanKoreksiRequest input, TransaksiKasirDto t)
    {
        if (input.Jenis != "METODE") return null;
        if (t.Penjamin == PelayananService.PenjaminBpjs) return "Pembayaran BPJS tidak memakai metode bayar. Untuk salah penjamin, pilih batalkan pembayaran.";
        if (string.IsNullOrWhiteSpace(input.MetodeBaru)) return "Pilih metode bayar yang benar.";
        if (input.MetodeBaru.Trim() == t.Metode) return "Metode baru sama dengan metode sekarang.";
        return null;
    }

    /// <summary>Ganti metode tidak berlaku untuk pembayaran split (beberapa metode): batalkan lalu bayar ulang.</summary>
    private async Task<string?> SplitAsync(AjukanKoreksiRequest input, TransaksiKasirDto t) =>
        input.Jenis == "METODE" && await db.BarisPembayaran.CountAsync(b => b.FacilityId == FacilityId && b.Konteks == t.Konteks && b.RefId == t.RefId && !b.Batal) > 1
            ? "Pembayaran ini memakai beberapa metode (split payment). Untuk mengoreksi, pilih batalkan pembayaran lalu bayar ulang." : null;

    private KoreksiPembayaran Baru(AjukanKoreksiRequest input, TransaksiKasirDto t) => new()
    {
        FacilityId = FacilityId, Konteks = t.Konteks, RefId = t.RefId, Jenis = input.Jenis,
        MetodeBaru = input.Jenis == "METODE" ? input.MetodeBaru!.Trim() : null,
        PenjaminBaru = input.Jenis == "BATAL" && !string.IsNullOrWhiteSpace(input.PenjaminBaru) && input.PenjaminBaru.Trim() != t.Penjamin
            ? input.PenjaminBaru.Trim() : null,
        Alasan = input.Alasan.Trim(), Nomor = t.Nomor, NamaPasien = t.NamaPasien, Penjamin = t.Penjamin, MetodeSebelum = t.Metode,
        NilaiDibayar = t.Dibayar, DiajukanOleh = NamaSaya, DiajukanOlehId = User.GetUserId(),
    };

    // POST /api/koreksi-bayar  -> KASIR mengajukan permintaan koreksi (tidak mengubah apa pun)
    [HttpPost]
    [Authorize(Roles = Roles.Kasir)]
    public async Task<ActionResult<KoreksiDto>> Ajukan(AjukanKoreksiRequest input)
    {
        var t = await CariAsync(input.Konteks, input.RefId);
        if (t is null) return BadRequest("Pembayaran tidak ditemukan atau belum lunas.");
        if (t.AdaPengajuan) return Conflict("Pembayaran ini sudah punya pengajuan koreksi yang menunggu kepala klinik.");
        if (Periksa(input, t) is { } galat) return BadRequest(galat);
        if (await SplitAsync(input, t) is { } galatSplit) return BadRequest(galatSplit);
        var k = Baru(input, t);
        db.KoreksiPembayaran.Add(k);
        await db.SaveChangesAsync();
        return await KeDtoAsync(k);
    }

    // POST /api/koreksi-bayar/langsung  -> KEPALA KLINIK mengedit transaksi tersimpan (edit = approval), tercatat di audit log
    [HttpPost("langsung")]
    [Authorize(Roles = Roles.KepalaKlinik)]
    public async Task<ActionResult<KoreksiDto>> EditLangsung(AjukanKoreksiRequest input)
    {
        var t = await CariAsync(input.Konteks, input.RefId);
        if (t is null) return BadRequest("Pembayaran tidak ditemukan atau belum lunas.");
        if (Periksa(input, t) is { } galat) return BadRequest(galat);
        if (await SplitAsync(input, t) is { } galatSplit) return BadRequest(galatSplit);
        var k = Baru(input, t);
        db.KoreksiPembayaran.Add(k);

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.SaveChangesAsync();
        await JalankanAsync(k);
        // Permintaan kasir yang menunggu untuk transaksi yang sama ikut selesai (sudah ditangani langsung).
        await db.KoreksiPembayaran.Where(x => x.FacilityId == FacilityId && x.Konteks == k.Konteks && x.RefId == k.RefId
                && x.Status == StatusKoreksi.Menunggu && x.Id != k.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, StatusKoreksi.Ditolak).SetProperty(x => x.DiputuskanOleh, NamaSaya)
                .SetProperty(x => x.DiputuskanPada, DateTime.Now).SetProperty(x => x.CatatanKeputusan, $"Sudah dikoreksi langsung oleh kepala klinik (koreksi #{k.Id})."));
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return await KeDtoAsync(k);
    }

    // POST /api/koreksi-bayar/5/setujui  -> KEPALA KLINIK menyetujui permintaan kasir; koreksi langsung dijalankan dan diaudit
    [HttpPost("{id:int}/setujui")]
    [Authorize(Roles = Roles.KepalaKlinik)]
    public async Task<ActionResult<KoreksiDto>> Setujui(int id, KeputusanRequest input)
    {
        var k = await db.KoreksiPembayaran.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Pengajuan tidak ditemukan.");
        if (k.Status != StatusKoreksi.Menunggu) return Conflict("Pengajuan ini sudah diputuskan.");
        if (await CariAsync(k.Konteks, k.RefId) is null) return Conflict("Pembayaran ini sudah tidak tercatat lunas (mungkin sudah dikoreksi). Tolak pengajuan ini.");

        await using var tx = await db.Database.BeginTransactionAsync();
        k.CatatanKeputusan = string.IsNullOrWhiteSpace(input.Catatan) ? null : input.Catatan.Trim();
        await JalankanAsync(k);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return await KeDtoAsync(k);
    }

    // POST /api/koreksi-bayar/5/tolak  -> KEPALA KLINIK menolak permintaan kasir (wajib alasan)
    [HttpPost("{id:int}/tolak")]
    [Authorize(Roles = Roles.KepalaKlinik)]
    public async Task<ActionResult<KoreksiDto>> Tolak(int id, KeputusanRequest input)
    {
        if (string.IsNullOrWhiteSpace(input.Catatan)) return BadRequest("Tulis alasan penolakan untuk kasir.");
        var k = await db.KoreksiPembayaran.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Pengajuan tidak ditemukan.");
        if (k.Status != StatusKoreksi.Menunggu) return Conflict("Pengajuan ini sudah diputuskan.");
        k.Status = StatusKoreksi.Ditolak;
        k.DiputuskanOleh = NamaSaya;
        k.DiputuskanPada = DateTime.Now;
        k.CatatanKeputusan = input.Catatan.Trim();
        await db.SaveChangesAsync();
        return await KeDtoAsync(k);
    }

    /// <summary>Jalankan koreksi, tandai disetujui oleh kepala klinik ini, dan tulis audit log per kolom yang berubah.</summary>
    private async Task JalankanAsync(KoreksiPembayaran k)
    {
        var perubahan = k.Jenis == "METODE" ? await GantiMetodeAsync(k) : await BatalkanAsync(k);
        k.Status = StatusKoreksi.Disetujui;
        k.DiputuskanOleh = NamaSaya;
        k.DiputuskanPada = DateTime.Now;
        var objek = $"{NamaKonteks[k.Konteks]} {k.Nomor}";
        foreach (var (kolom, lama, baru) in perubahan)
        {
            var a = new AuditLog
            {
                FacilityId = FacilityId, OlehUserId = User.GetUserId(), OlehNama = NamaSaya, Modul = "Kasir", Objek = objek,
                Konteks = k.Konteks, RefId = k.RefId, Kolom = kolom, NilaiLama = lama, NilaiBaru = baru, Alasan = k.Alasan, KoreksiId = k.Id,
            };
            db.AuditLog.Add(a);
            Services.Audit.KirimKePusat(db, a);
        }
    }

    private async Task<List<(string Kolom, string? Lama, string? Baru)>> GantiMetodeAsync(KoreksiPembayaran k)
    {
        // Pembayaran satu metode yang punya baris pembayaran: baris itu ikut berganti metode (split ditolak saat pengajuan).
        var kodeBaru = PembayaranSplit.Kode(k.MetodeBaru) ?? k.MetodeBaru!;
        await db.BarisPembayaran.Where(b => b.FacilityId == FacilityId && b.Konteks == k.Konteks && b.RefId == k.RefId && !b.Batal)
            .ExecuteUpdateAsync(x => x.SetProperty(b => b.Metode, kodeBaru));
        switch (k.Konteks)
        {
            case "RJ":
                var p = await db.Pembayaran.FirstAsync(x => x.KunjunganId == k.RefId);
                var lamaRj = p.MetodeBayar;
                p.MetodeBayar = k.MetodeBaru!;
                await db.SaveChangesAsync();
                await pelayanan.SimpanDetailAsync(k.RefId, new JsonObject { ["metode"] = k.MetodeBaru }, User.GetUserId(), dariServer: true);
                return [("Metode bayar", lamaRj, k.MetodeBaru)];
            case "IGD":
                var i = await db.KunjunganIgd.FirstAsync(x => x.Id == k.RefId);
                var lamaIgd = i.MetodeBayar;
                i.MetodeBayar = k.MetodeBaru;
                return [("Metode bayar", lamaIgd, k.MetodeBaru)];
            default:
                var r = await db.RawatInap.FirstAsync(x => x.Id == k.RefId);
                var lamaRi = r.MetodeBayar;
                r.MetodeBayar = k.MetodeBaru;
                return [("Metode bayar", lamaRi, k.MetodeBaru)];
        }
    }

    /// <summary>Batalkan pembayaran: uang dikembalikan, tagihan kembali menunggu bayar. Data layanan (obat, tindakan) tetap.</summary>
    private async Task<List<(string Kolom, string? Lama, string? Baru)>> BatalkanAsync(KoreksiPembayaran k)
    {
        var ubah = new List<(string, string?, string?)>();
        string? poli = null, dokter = null;
        DateOnly? tanggal = null;
        switch (k.Konteks)
        {
            case "RJ":
                var kunjungan = await db.Kunjungan.Include(x => x.Poli).Include(x => x.Dokter).FirstAsync(x => x.Id == k.RefId);
                var p = await db.Pembayaran.FirstAsync(x => x.KunjunganId == k.RefId);
                ubah.Add(("Status pembayaran", "Lunas", "Dibatalkan (menunggu bayar ulang)"));
                ubah.Add(("Dibayar pasien", Rupiah(p.DibayarPasien), Rupiah(0)));
                ubah.Add(("Metode bayar", p.MetodeBayar, null));
                await db.PembayaranItem.Where(x => x.PembayaranId == p.Id).ExecuteDeleteAsync();
                db.Pembayaran.Remove(p);
                // Tindakan dari pemeriksaan dokter yang tercatat saat bayar ikut batal (jasa medisnya dikoreksi), dibuat ulang saat bayar ulang.
                await tindakan.BatalkanOtomatisRawatJalanAsync(FacilityId, k.RefId, kunjungan.NomorAntrean, k.Alasan, User);
                if (k.PenjaminBaru is not null) { ubah.Add(("Penjamin", kunjungan.Penjamin, k.PenjaminBaru)); kunjungan.Penjamin = k.PenjaminBaru; }
                // Kunjungan yang sudah selesai kembali ke kasir untuk dibayar ulang.
                if (kunjungan.Status == StatusKunjungan.Completed)
                {
                    kunjungan.Status = StatusKunjungan.Billing;
                    db.KunjunganRiwayat.Add(new KunjunganRiwayat { KunjunganId = kunjungan.Id, Status = StatusKunjungan.Billing, OlehUserId = User.GetUserId() });
                }
                await db.SaveChangesAsync();
                await pelayanan.SimpanDetailAsync(k.RefId, new JsonObject { ["dibayar"] = false, ["metode"] = null, ["total"] = null },
                    User.GetUserId(), dariServer: true);
                (poli, dokter, tanggal) = (kunjungan.Poli?.Nama, kunjungan.Dokter?.Nama, kunjungan.Tanggal);
                break;
            case "IGD":
                var i = await db.KunjunganIgd.FirstAsync(x => x.Id == k.RefId);
                ubah.Add(("Status pembayaran", "Lunas", "Dibatalkan (menunggu bayar ulang)"));
                ubah.Add(("Dibayar pasien", Rupiah(i.DibayarPasien), Rupiah(0)));
                ubah.Add(("Metode bayar", i.MetodeBayar, null));
                i.Status = StatusIgd.MenungguBayar;
                i.DibayarPasien = 0; i.DitanggungPenjamin = 0; i.MetodeBayar = null; i.DibayarPada = null; i.BiayaObat = 0; i.BiayaTindakan = 0; i.BiayaLab = 0; i.ShiftId = null;
                if (k.PenjaminBaru is not null) { ubah.Add(("Penjamin", i.Penjamin, k.PenjaminBaru)); i.Penjamin = k.PenjaminBaru; }
                (poli, tanggal) = ("IGD", i.Tanggal);
                break;
            default:
                var r = await db.RawatInap.FirstAsync(x => x.Id == k.RefId);
                ubah.Add(("Status pembayaran", "Lunas", "Dibatalkan (menunggu bayar ulang)"));
                ubah.Add(("Dibayar pasien", Rupiah(r.DibayarPasien), Rupiah(0)));
                ubah.Add(("Metode bayar", r.MetodeBayar, null));
                r.Status = StatusInap.MenungguBayar;
                r.DibayarPasien = 0; r.DitanggungPenjamin = 0; r.MetodeBayar = null; r.DibayarPada = null; r.ShiftId = null;
                if (k.PenjaminBaru is not null) { ubah.Add(("Penjamin", r.Penjamin, k.PenjaminBaru)); r.Penjamin = k.PenjaminBaru; }
                tanggal = DateOnly.FromDateTime(DateTime.Now);
                break;
        }
        // Semua baris pembayaran (split payment) tagihan ini ikut batal dan pembatalannya dikirim ke cloud.
        await PembayaranSplit.BatalkanAsync(db, FacilityId, k.Konteks, k.RefId, k.Alasan);
        // Uang yang sudah dilaporkan ke cloud ditarik kembali (nilai negatif = koreksi pendapatan).
        if (k.NilaiDibayar > 0)
            Outlet.Kiriman.Catat(db, "Koreksi Pembayaran", $"Batal bayar {k.Nomor} oleh {NamaSaya}: {k.Alasan}", -k.NilaiDibayar,
                new(k.Penjamin, poli, dokter, null, tanggal));
        return ubah;
    }
}
