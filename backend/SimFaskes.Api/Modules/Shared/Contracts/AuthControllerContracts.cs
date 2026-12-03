using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record LoginRequest(string UserName, string Password);

public record UserInfo(string Id, string UserName, string NamaLengkap, int FacilityId, IList<string> Roles, bool WajibGantiPassword = false);

public record LoginResponse(string Token, DateTime ExpiresAt, UserInfo User);

/// <summary>Akun hasil seed untuk mempercepat pengujian lokal. Endpoint-nya hanya tersedia pada Development.</summary>
public record AkunUjiLoginDto(
    string Role,
    [property: JsonPropertyName("username")] string UserName,
    string Nama,
    string Password);

public record GantiPasswordRequest(
    [Required] string PasswordLama,
    [Required] [StringLength(100, MinimumLength = 8, ErrorMessage = "Password baru minimal 8 karakter.")] string PasswordBaru);
