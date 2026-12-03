using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;


[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> users, TokenService tokens, IConfiguration config, IHostEnvironment environment) : ControllerBase
{
    private static readonly (string UserName, string Nama, string Role)[] AkunSeed =
    [
        ("admin", "Admin Cabang", Roles.Admin),
        ("pendaftaran", "Petugas Pendaftaran", Roles.Pendaftaran),
        ("dokter", "Dokter", Roles.Dokter),
        ("perawat", "Perawat", Roles.Perawat),
        ("farmasi", "Petugas Farmasi", Roles.Farmasi),
        ("kasir", "Kasir", Roles.Kasir),
        ("kepala", "Kepala Klinik", Roles.KepalaKlinik),
        ("apotek", "Petugas Apotek", Roles.Apotek),
    ];

    // GET /api/auth/akun-uji -> hanya server Development; membantu demo tanpa menyimpan password di bundle Angular.
    [HttpGet("akun-uji")]
    [AllowAnonymous]
    public async Task<ActionResult<List<AkunUjiLoginDto>>> AkunUji()
    {
        if (!environment.IsDevelopment()) return NotFound();
        var password = config["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password)) return NotFound();

        var hasil = new List<AkunUjiLoginDto>();
        foreach (var akun in AkunSeed)
        {
            var user = await users.FindByNameAsync(akun.UserName);
            if (user is not null && user.Aktif && await users.CheckPasswordAsync(user, password))
                hasil.Add(new AkunUjiLoginDto(akun.Role, akun.UserName, akun.Nama, password));
        }
        return Ok(hasil);
    }

    // POST /api/auth/login  -> tukar username (atau email) + password jadi token
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        // Akun dari HR (cloud) memakai email sebagai username, jadi "Email atau Username" sama-sama dicari lewat username.
        var user = await users.FindByNameAsync(req.UserName.Trim());

        // Pesan error sengaja disamain, biar orang nggak bisa nebak username mana yang ada.
        if (user is null || !user.Aktif)
            return Unauthorized("Username atau password salah.");

        if (await users.IsLockedOutAsync(user))
            return Unauthorized("Akun dikunci sementara karena terlalu banyak percobaan gagal.");

        if (!await users.CheckPasswordAsync(user, req.Password))
        {
            await users.AccessFailedAsync(user); // hitung percobaan gagal -> lockout
            return Unauthorized("Username atau password salah.");
        }

        await users.ResetAccessFailedCountAsync(user);
        return await BuatJawabanAsync(user);
    }

    // GET /api/auth/me  -> info user yang lagi login (butuh token)
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserInfo>> Me()
    {
        var user = await users.FindByIdAsync(User.GetUserId());
        if (user is null || !user.Aktif) return Unauthorized();

        var roles = await users.GetRolesAsync(user);
        return new UserInfo(user.Id, user.UserName!, user.NamaLengkap, user.FacilityId, roles, user.WajibGantiPassword);
    }

    // POST /api/auth/ganti-password  -> ganti password sendiri. Wajib untuk akun dari HR yang masih memakai password awal.
    // Mengembalikan token baru (token lama masih menandai "wajib ganti password").
    [HttpPost("ganti-password")]
    [Authorize]
    public async Task<ActionResult<LoginResponse>> GantiPassword(GantiPasswordRequest req)
    {
        var user = await users.FindByIdAsync(User.GetUserId());
        if (user is null || !user.Aktif) return Unauthorized();
        if (req.PasswordBaru == req.PasswordLama) return BadRequest("Password baru harus berbeda dari password lama.");

        var hasil = await users.ChangePasswordAsync(user, req.PasswordLama, req.PasswordBaru);
        if (!hasil.Succeeded)
        {
            var salahLama = hasil.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch));
            return BadRequest(salahLama ? "Password lama salah." : string.Join(" ", hasil.Errors.Select(e => e.Description)));
        }

        user.WajibGantiPassword = false;
        await users.UpdateAsync(user);
        return await BuatJawabanAsync(user);
    }

    private async Task<LoginResponse> BuatJawabanAsync(AppUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var (token, expiresAt) = tokens.Create(user, roles);
        return new LoginResponse(token, expiresAt,
            new UserInfo(user.Id, user.UserName!, user.NamaLengkap, user.FacilityId, roles, user.WajibGantiPassword));
    }
}
