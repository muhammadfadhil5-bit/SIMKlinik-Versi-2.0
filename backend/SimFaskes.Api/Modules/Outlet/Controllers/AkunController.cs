using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record AkunDto(string Id, string Nama, string UserName, List<string> Peran, bool Aktif, bool DariHr, bool WajibGantiPassword,
    bool Terkunci, string? DiresetOleh, DateTime? DiresetPada, bool BolehReset, bool BolehUbah, bool PunyaPassword = true);
public record HasilReset(string Nama, string UserName, string PasswordSementara);
public record AkunBaruRequest(
    [Required(ErrorMessage = "Isi username."), RegularExpression(@"^[a-zA-Z0-9._@-]{3,50}$", ErrorMessage = "Username 3-50 huruf/angka (boleh . _ - @).")] string UserName,
    [Required(ErrorMessage = "Isi nama lengkap."), StringLength(150, MinimumLength = 3)] string Nama,
    [Required] List<string> Peran);
public record UbahPeranRequest([Required] List<string> Peran);
public record UbahAktifRequest(bool Aktif);

/// <summary>
/// Akun pegawai cabang, dikelola ADMIN CABANG (bukan kepala klinik). Dua sumber akun:
/// - Akun dari HR pusat (ErpUserId terisi): peran & status diatur HR di cloud ERP; admin cabang hanya bisa reset password.
/// - Akun lokal (dibuat admin cabang): admin cabang bisa menambah, mengatur peran, menonaktifkan, dan reset password.
/// Admin cabang tidak bisa memberi/mengubah peran Admin, tidak bisa mereset akun Admin (diatur SuperAdmin pusat), dan
/// hanya melihat akun cabangnya sendiri. Semua aksi tercatat di audit log.
/// </summary>
[ApiController]
[Route("api/akun")]
[Authorize(Roles = Roles.Admin)]
public class AkunController(AppDbContext db, UserManager<AppUser> users) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    /// <summary>Peran yang boleh diberikan admin cabang ke akun lokal (Admin dan Owner hanya dari pusat).</summary>
    private static string[] PeranBoleh => OutletAktif.Apotek
        ? [Roles.Apotek]
        : OutletAktif.Gabungan
            ? [Roles.Pendaftaran, Roles.Perawat, Roles.Dokter, Roles.Farmasi, Roles.Laboratorium, Roles.Kasir, Roles.Apotek]
            : [Roles.Pendaftaran, Roles.Perawat, Roles.Dokter, Roles.Farmasi, Roles.Laboratorium, Roles.Kasir];
    /// <summary>
    /// Peran yang tidak diatur admin cabang: Admin & Owner, dan Kepala Klinik (bisa menyetujui koreksi/pembatalan pembayaran,
    /// jadi ditentukan Super Admin pusat; password-nya juga direset Super Admin lewat "Reset PW cabang").
    /// </summary>
    private static readonly string[] PeranPusat = [Roles.Admin, Roles.Owner, Roles.KepalaKlinik];

    private bool BolehReset(AppUser u, IList<string> peran) => u.Id != User.GetUserId() && u.Aktif && !peran.Any(PeranPusat.Contains);
    private bool BolehUbah(AppUser u, IList<string> peran) => u.ErpUserId is null && u.Id != User.GetUserId() && !peran.Any(PeranPusat.Contains);

    private async Task<AppUser?> AkunCabangAsync(string id) => await users.Users.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);

    // GET /api/akun  -> semua akun pegawai cabang ini
    [HttpGet]
    public async Task<List<AkunDto>> Daftar()
    {
        var daftar = await users.Users.AsNoTracking().Where(u => u.FacilityId == FacilityId).OrderBy(u => u.NamaLengkap).ToListAsync();
        var peranPer = await db.UserRoles.Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name }).ToListAsync();
        var sekarang = DateTimeOffset.UtcNow;
        return daftar.Select(u =>
        {
            var peran = peranPer.Where(x => x.UserId == u.Id).Select(x => x.Name!).ToList();
            return new AkunDto(u.Id, u.NamaLengkap, u.UserName ?? "", peran, u.Aktif, u.ErpUserId != null, u.WajibGantiPassword,
                u.LockoutEnd > sekarang, u.PasswordDiresetOleh, u.PasswordDiresetPada, BolehReset(u, peran), BolehUbah(u, peran), u.PasswordHash != null);
        }).ToList();
    }

    // GET /api/akun/peran  -> peran yang boleh diberikan admin cabang
    [HttpGet("peran")]
    public string[] PeranTersedia() => PeranBoleh;

    private string? PeriksaPeran(List<string> peran)
    {
        if (peran.Count == 0) return "Pilih minimal satu peran.";
        var salah = peran.Where(p => !PeranBoleh.Contains(p)).ToList();
        return salah.Count > 0 ? $"Peran tidak boleh diberikan admin cabang: {string.Join(", ", salah)}." : null;
    }

    // POST /api/akun  -> tambah akun lokal; password sementara wajib diganti saat login pertama
    [HttpPost]
    public async Task<ActionResult<HasilReset>> Tambah(AkunBaruRequest input)
    {
        var peran = input.Peran.Distinct().ToList();
        if (PeriksaPeran(peran) is { } galat) return BadRequest(galat);
        if (await users.FindByNameAsync(input.UserName.Trim()) is not null) return Conflict("Username sudah dipakai.");

        var sementara = BuatPasswordSementara();
        var u = new AppUser { UserName = input.UserName.Trim(), NamaLengkap = input.Nama.Trim(), FacilityId = FacilityId, WajibGantiPassword = true };
        var hasil = await users.CreateAsync(u, sementara);
        if (!hasil.Succeeded) return BadRequest(string.Join(" ", hasil.Errors.Select(e => e.Description)));
        await users.AddToRolesAsync(u, peran);
        Audit.Catat(db, User, "Akun", $"Akun {u.UserName}", "Akun baru", null, $"{u.NamaLengkap} ({string.Join(", ", peran)})", "Akun lokal ditambah admin cabang");
        await db.SaveChangesAsync();
        return new HasilReset(u.NamaLengkap, u.UserName!, sementara);
    }

    // PUT /api/akun/{id}/peran  -> atur peran akun lokal
    [HttpPut("{id}/peran")]
    public async Task<IActionResult> UbahPeran(string id, UbahPeranRequest input)
    {
        var u = await AkunCabangAsync(id);
        if (u is null) return NotFound("Akun tidak ditemukan.");
        var lama = await users.GetRolesAsync(u);
        if (!BolehUbah(u, lama)) return StatusCode(403, u.ErpUserId is not null ? "Akun dari HR pusat: peran diatur HR di pusat." : "Akun ini tidak bisa diubah admin cabang.");
        var baru = input.Peran.Distinct().ToList();
        if (PeriksaPeran(baru) is { } galat) return BadRequest(galat);
        await users.RemoveFromRolesAsync(u, lama);
        await users.AddToRolesAsync(u, baru);
        Audit.Catat(db, User, "Akun", $"Akun {u.UserName}", "Peran", string.Join(", ", lama), string.Join(", ", baru));
        await db.SaveChangesAsync();
        return NoContent();
    }

    // POST /api/akun/{id}/aktif  -> aktifkan / nonaktifkan akun lokal
    [HttpPost("{id}/aktif")]
    public async Task<IActionResult> UbahAktif(string id, UbahAktifRequest input)
    {
        var u = await AkunCabangAsync(id);
        if (u is null) return NotFound("Akun tidak ditemukan.");
        if (!BolehUbah(u, await users.GetRolesAsync(u))) return StatusCode(403, u.ErpUserId is not null ? "Akun dari HR pusat: status diatur HR di pusat." : "Akun ini tidak bisa diubah admin cabang.");
        if (u.Aktif == input.Aktif) return NoContent();
        u.Aktif = input.Aktif;
        await users.UpdateAsync(u);
        Audit.Catat(db, User, "Akun", $"Akun {u.UserName}", "Status", input.Aktif ? "Nonaktif" : "Aktif", input.Aktif ? "Aktif" : "Nonaktif");
        await db.SaveChangesAsync();
        return NoContent();
    }

    // POST /api/akun/{id}/reset-password  -> password sementara (ditampilkan sekali), wajib diganti saat login berikutnya
    [HttpPost("{id}/reset-password")]
    public async Task<ActionResult<HasilReset>> ResetPassword(string id)
    {
        var u = await AkunCabangAsync(id);
        if (u is null) return NotFound("Akun tidak ditemukan.");
        if (u.Id == User.GetUserId()) return BadRequest("Untuk akun sendiri, pakai menu Ganti password.");
        if (!u.Aktif) return Conflict("Akun ini nonaktif.");
        if (!BolehReset(u, await users.GetRolesAsync(u))) return StatusCode(403, "Password Admin cabang dan Kepala Klinik hanya bisa direset Super Admin pusat.");

        var sementara = BuatPasswordSementara();
        await users.RemovePasswordAsync(u);
        var hasil = await users.AddPasswordAsync(u, sementara);
        if (!hasil.Succeeded) return BadRequest(string.Join(" ", hasil.Errors.Select(e => e.Description)));
        u.WajibGantiPassword = true;
        u.PasswordDiresetOleh = User.FindFirstValue(AppClaims.Name) ?? "";
        u.PasswordDiresetPada = DateTime.Now;
        await users.UpdateAsync(u);
        // Buka kunci bila akun terkunci karena terlalu sering salah password.
        await users.SetLockoutEndDateAsync(u, null);
        await users.ResetAccessFailedCountAsync(u);
        Audit.Catat(db, User, "Akun", $"Akun {u.UserName}", "Password", "(lama)", "Password sementara (wajib ganti)", "Reset password oleh admin cabang");
        await db.SaveChangesAsync();
        return new HasilReset(u.NamaLengkap, u.UserName ?? "", sementara);
    }

    /// <summary>9 karakter: 3 huruf besar, 3 huruf kecil, 3 angka, diacak. Tanpa huruf yang mirip angka (O/0, I/l/1).</summary>
    internal static string BuatPasswordSementara()
    {
        const string besar = "ABCDEFGHJKMNPQRSTUVWXYZ", kecil = "abcdefghjkmnpqrstuvwxyz", angka = "23456789";
        var isi = new List<char>();
        foreach (var kumpulan in new[] { besar, kecil, angka })
            for (var i = 0; i < 3; i++) isi.Add(kumpulan[RandomNumberGenerator.GetInt32(kumpulan.Length)]);
        return new string([.. isi.OrderBy(_ => RandomNumberGenerator.GetInt32(1000))]);
    }
}
