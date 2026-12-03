using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;

namespace ServerCloud.Api.Infrastructure.Security;

/// <summary>Verifier format password Node: scrypt:&lt;salt-hex&gt;:&lt;derived-key-hex&gt;.</summary>
public static class CloudPasswordService
{
    /// <summary>Membuat hash kompatibel dengan password Node lama agar reset akun tetap dapat login lewat API C#.</summary>
    public static string Hash(string password)
    {
        var saltText = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var derived = SCrypt.Generate(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(saltText), 16384, 8, 1, 32);
        return $"scrypt:{saltText}:{Convert.ToHexString(derived).ToLowerInvariant()}";
    }

    public static bool Verify(string password, string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;
        if (!stored.StartsWith("scrypt:", StringComparison.Ordinal))
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(stored));

        var parts = stored.Split(':');
        if (parts.Length != 3) return false;
        try
        {
            // Node menyimpan salt sebagai teks hex, lalu mengirim STRING itu ke crypto.scryptSync.
            // Jadi yang dipakai algoritma adalah byte UTF-8 dari teks hex, bukan hasil Convert.FromHexString.
            var salt = Encoding.UTF8.GetBytes(parts[1]);
            var expected = Convert.FromHexString(parts[2]);
            // Parameter default crypto.scryptSync Node.js: N=16384, r=8, p=1, panjang=32.
            var actual = SCrypt.Generate(Encoding.UTF8.GetBytes(password), salt, 16384, 8, 1, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
        catch (CryptographicException) { return false; }
    }
}
