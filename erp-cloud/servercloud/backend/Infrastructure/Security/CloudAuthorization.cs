using System.Text.Json.Nodes;

namespace ServerCloud.Api.Infrastructure.Security;

/// <summary>Evaluasi matriks role-permission yang sama dengan state ERP Node.</summary>
public static class CloudAuthorization
{
    public static IResult? Require(HttpContext context, string module, string action = "view")
    {
        if (context.Items["CloudUser"] is not JsonObject user)
            return Results.Json(new { message = "Sesi login tidak valid atau kedaluwarsa. Silakan login kembali." }, statusCode: 401);
        var role = user["role"]?.GetValue<string>() ?? "";
        if (role.Contains("Super Admin", StringComparison.OrdinalIgnoreCase) || role.Contains("Owner", StringComparison.OrdinalIgnoreCase) || role.Contains("Direktur", StringComparison.OrdinalIgnoreCase)) return null;
        if (context.Items["CloudState"] is not JsonObject state)
            return Results.Json(new { message = "State otorisasi belum tersedia." }, statusCode: 500);
        var effectiveRole = MapRole(role);
        var definition = (state["rolePermissions"] as JsonArray)?.Select(x => x?.AsObject()).FirstOrDefault(x => string.Equals(x?["role"]?.GetValue<string>(), effectiveRole, StringComparison.OrdinalIgnoreCase) || string.Equals(x?["role"]?.GetValue<string>(), role, StringComparison.OrdinalIgnoreCase));
        var allowed = definition?["matrix"]?[module]?[action]?.GetValue<bool>() == true;
        return allowed ? null : Results.Json(new { message = $"Akses ditolak: Role {role} tidak memiliki izin {action} pada modul {module}" }, statusCode: 403);
    }

    public static string MapRole(string role) => role.Contains("HR", StringComparison.OrdinalIgnoreCase) ? "Manajer HR & SDM"
        : role.Contains("Keuangan", StringComparison.OrdinalIgnoreCase) || role.Contains("Akunting", StringComparison.OrdinalIgnoreCase) ? "Manajer Keuangan & Akunting"
        : role.Contains("Purchasing", StringComparison.OrdinalIgnoreCase) || role.Contains("Logistik", StringComparison.OrdinalIgnoreCase) ? "Manajer Purchasing & Logistik"
        : role;
}
