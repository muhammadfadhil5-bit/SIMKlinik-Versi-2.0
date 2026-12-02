using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

/// <summary>
/// Shift kasir (klinik & apotek): buka dengan modal awal, tutup dengan uang fisik; ringkasan per metode bayar dan selisih kas.
/// Pembayaran rawat jalan, IGD, rawat inap, serta penjualan & retur apotek hanya bisa dicatat dalam shift yang terbuka (dicek di server).
/// Selisih kas wajib dijelaskan dan masuk audit log.
/// </summary>
[ApiController]
[Route("api/shift")]
[Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik},{Roles.Apotek}")]
public class ShiftController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    internal static ShiftDto KeDto(ShiftKasir s, List<RincianMetode>? rincian = null) => new(s.Id, s.UserNama, s.DibukaPada, s.ModalAwal, s.DitutupPada, s.UangFisik,
        s.TotalTunai, s.TotalQris, s.TotalDebit, s.ReturTunai, s.KasSeharusnya, s.Selisih, s.JumlahTransaksi, s.Catatan, s.Terbuka, rincian);

    internal static async Task<(decimal Tunai, decimal Qris, decimal Debit, int Jumlah, decimal ReturTunai)> HitungAsync(AppDbContext db, int shiftId)
    {
        var r = await ShiftKasirService.RincianAsync(db, shiftId);
        decimal J(Func<string, bool> f) => r.Where(x => f(x.Metode)).Sum(x => x.Diterima);
        return (J(ShiftKasirService.Tunai), J(m => m.Contains("QRIS", StringComparison.OrdinalIgnoreCase)),
            J(m => !ShiftKasirService.Tunai(m) && !m.Contains("QRIS", StringComparison.OrdinalIgnoreCase)), r.Sum(x => x.Transaksi),
            r.Where(x => ShiftKasirService.Tunai(x.Metode)).Sum(x => x.Dikembalikan));
    }

    private async Task<ShiftDto> RingkasAsync(ShiftKasir s)
    {
        var rincian = await ShiftKasirService.RincianTampilAsync(db, s);
        if (!s.Terbuka) return KeDto(s, rincian);
        var (tunai, qris, debit, jumlah, returTunai) = await HitungAsync(db, s.Id);
        return new ShiftDto(s.Id, s.UserNama, s.DibukaPada, s.ModalAwal, null, null, tunai, qris, debit, returTunai,
            ShiftKasirService.KasSeharusnya(s, rincian), 0, jumlah, s.Catatan, true, rincian);
    }

    // GET /api/shift  -> shift saya yang terbuka (null bila belum buka), dengan ringkasan berjalan
    [HttpGet]
    public async Task<ActionResult<ShiftDto?>> Saya()
    {
        var s = await ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId());
        return s is null ? Ok(null) : await RingkasAsync(s);
    }

    // POST /api/shift/buka  -> buka shift dengan modal awal (uang di laci)
    [HttpPost("buka")]
    public async Task<ActionResult<ShiftDto>> Buka(BukaShiftRequest input)
    {
        if (await ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId()) is not null) return Conflict("Anda masih punya shift yang terbuka. Tutup dulu.");
        var s = new ShiftKasir { FacilityId = FacilityId, UserId = User.GetUserId(), UserNama = User.FindFirstValue(AppClaims.Name) ?? "", ModalAwal = input.ModalAwal };
        db.ShiftKasir.Add(s);
        await db.SaveChangesAsync();
        return KeDto(s, []);
    }

    // POST /api/shift/tutup  -> tutup dengan uang fisik; selisih wajib dijelaskan & dicatat di audit log
    [HttpPost("tutup")]
    public async Task<ActionResult<ShiftDto>> Tutup(TutupShiftRequest input)
    {
        var s = await ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId());
        if (s is null) return Conflict("Tidak ada shift yang terbuka.");
        if (await ShiftKasirService.TutupAsync(db, s, input.UangFisik, input.Catatan) is { } galat) return BadRequest(galat);
        if (s.Selisih != 0)
            Audit.Catat(db, User, "Shift Kasir", $"Shift #{s.Id} {s.UserNama}", "Selisih kas", $"Seharusnya Rp{s.KasSeharusnya:N0}",
                $"Fisik Rp{input.UangFisik:N0} (selisih Rp{s.Selisih:N0})", s.Catatan);
        await db.SaveChangesAsync();
        return KeDto(s, await ShiftKasirService.RincianTampilAsync(db, s));
    }

    // GET /api/shift/riwayat?tanggal=2026-11-30  -> shift satu hari (kasir: miliknya; Kepala Klinik: semua kasir cabang)
    [HttpGet("riwayat")]
    public async Task<List<ShiftDto>> Riwayat([FromQuery] DateOnly? tanggal)
    {
        var hari = (tanggal ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(TimeOnly.MinValue);
        var semua = User.IsInRole(Roles.KepalaKlinik);
        var daftar = await db.ShiftKasir.AsNoTracking()
            .Where(s => s.FacilityId == FacilityId && s.DibukaPada >= hari && s.DibukaPada < hari.AddDays(1) && (semua || s.UserId == User.GetUserId()))
            .OrderByDescending(s => s.Id).ToListAsync();
        var hasil = new List<ShiftDto>();
        foreach (var s in daftar) hasil.Add(await RingkasAsync(s));
        return hasil;
    }
}
