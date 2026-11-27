namespace SimFaskes.Api.Auth;

// Diisi dari bagian "Jwt" di appsettings.
public class JwtOptions
{
    public string Issuer { get; set; } = "SimFaskes";
    public string Audience { get; set; } = "SimFaskes";
    public string Key { get; set; } = "";       // rahasia buat tanda tangan token, minimal 32 karakter
    public int ExpiresMinutes { get; set; } = 480; // 8 jam = 1 shift
}
