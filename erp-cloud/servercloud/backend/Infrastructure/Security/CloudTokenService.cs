using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServerCloud.Api.Infrastructure.Security;

/// <summary>JWT HS256 kompatibel dengan token Node lama agar frontend tidak perlu diubah saat cutover.</summary>
public sealed class CloudTokenService(IConfiguration configuration)
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(configuration["Security:JwtSecret"]
        ?? Environment.GetEnvironmentVariable("ERP_JWT_SECRET")
        ?? "erpklinik-cloud-vps-hmac-2026-secret-key");

    public string Create(string userId, string email, string name, string role, string cloudRole)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var header = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new { sub = userId, email, name, role, cloudRole, iat = now, exp = now + 86400 }));
        var signed = $"{header}.{payload}";
        using var hmac = new HMACSHA256(_key);
        return $"{signed}.{Base64Url(hmac.ComputeHash(Encoding.UTF8.GetBytes(signed)))}";
    }

    public JsonObject? Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var part = token.Split('.'); if (part.Length != 3) return null;
        using var hmac = new HMACSHA256(_key);
        var expected = Base64Url(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{part[0]}.{part[1]}")));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(part[2]))) return null;
        try
        {
            var bytes = Convert.FromBase64String(part[1].Replace('-', '+').Replace('_', '/') + new string('=', (4 - part[1].Length % 4) % 4));
            var payload = JsonNode.Parse(bytes)?.AsObject();
            return payload?["exp"]?.GetValue<long>() > DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? payload : null;
        }
        catch { return null; }
    }

    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
