using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Auth;

// Bikin token JWT setelah login berhasil. Token ini dikirim frontend di header
// "Authorization: Bearer <token>" tiap manggil API.
public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _opt = options.Value;

    public (string Token, DateTime ExpiresAt) Create(AppUser user, IList<string> roles)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_opt.ExpiresMinutes);

        var claims = new List<Claim>
        {
            new(AppClaims.UserId, user.Id),
            new(AppClaims.UserName, user.UserName ?? ""),
            new(AppClaims.Name, user.NamaLengkap),
            new(AppClaims.FacilityId, user.FacilityId.ToString()),
        };
        claims.AddRange(roles.Select(r => new Claim(AppClaims.Role, r)));
        if (user.WajibGantiPassword) claims.Add(new(AppClaims.WajibGantiPassword, "1"));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key));
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _opt.Issuer,
            Audience = _opt.Audience,
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        });

        return (token, expiresAt);
    }
}
