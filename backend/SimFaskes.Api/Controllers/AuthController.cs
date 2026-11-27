using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record LoginRequest(string UserName, string Password);

public record UserInfo(string Id, string UserName, string NamaLengkap, int FacilityId, IList<string> Roles);

public record LoginResponse(string Token, DateTime ExpiresAt, UserInfo User);

[ApiController]
[Route("api/auth")]
public class AuthController(UserManager<AppUser> users, TokenService tokens) : ControllerBase
{
    // POST /api/auth/login  -> tukar username + password jadi token
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var user = await users.FindByNameAsync(req.UserName);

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
        var roles = await users.GetRolesAsync(user);
        var (token, expiresAt) = tokens.Create(user, roles);

        return new LoginResponse(token, expiresAt,
            new UserInfo(user.Id, user.UserName!, user.NamaLengkap, user.FacilityId, roles));
    }

    // GET /api/auth/me  -> info user yang lagi login (butuh token)
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserInfo>> Me()
    {
        var user = await users.FindByIdAsync(User.GetUserId());
        if (user is null || !user.Aktif) return Unauthorized();

        var roles = await users.GetRolesAsync(user);
        return new UserInfo(user.Id, user.UserName!, user.NamaLengkap, user.FacilityId, roles);
    }
}
