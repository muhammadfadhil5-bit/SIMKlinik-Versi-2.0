using System.Security.Claims;

namespace SimFaskes.Api.Auth;

// Nama-nama data yang ditaruh di dalam token, plus helper buat bacanya di controller.
public static class AppClaims
{
    public const string UserId = "sub";
    public const string UserName = "username";
    public const string Name = "name";
    public const string Role = "role";
    public const string FacilityId = "facility_id";
    /// <summary>Ada (nilai "1") = akun masih memakai password awal; hanya boleh memanggil /api/auth/* sampai password diganti.</summary>
    public const string WajibGantiPassword = "wajib_ganti_password";

    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(UserId) ?? throw new InvalidOperationException("Token tanpa user id.");

    public static int GetFacilityId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(FacilityId) ?? throw new InvalidOperationException("Token tanpa facility_id."));
}
