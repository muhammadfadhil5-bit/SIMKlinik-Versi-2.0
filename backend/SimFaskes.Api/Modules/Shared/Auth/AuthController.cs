using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record LoginRequest(string UserName, string Password);

public record UserInfo(string Id, string UserName, string NamaLengkap, int FacilityId, IList<string> Roles, bool WajibGantiPassword = false);

public record LoginResponse(string Token, DateTime ExpiresAt, UserInfo User);

public record GantiPasswordRequest(
    [Required] string PasswordLama,
    [Required] [StringLength(100, MinimumLength = 8, ErrorMessage = "Password baru minimal 8 karakter.")] string PasswordBaru);

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> users, TokenService tokens) : ControllerBase
{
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
