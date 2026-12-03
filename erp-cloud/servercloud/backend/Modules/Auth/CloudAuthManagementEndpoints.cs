using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ServerCloud.Api.Infrastructure.Persistence;
using ServerCloud.Api.Infrastructure.Security;

namespace ServerCloud.Api.Modules.Auth;

/// <summary>Manajemen akun sendiri, TOTP, dan sesi untuk runtime C# Cloud ERP.</summary>
public static class CloudAuthManagementEndpoints
{
    public static IEndpointRouteBuilder MapCloudAuthManagement(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/me", (HttpContext c) => c.Items["CloudUser"] is JsonObject u ? Results.Ok(Safe(u)) : Results.Unauthorized());
        app.MapPost("/api/auth/change-password", async (JsonObject body,HttpContext c,CloudStateStore store)=>{if(c.Items["CloudUser"] is not JsonObject current)return Results.Unauthorized();var old=Text(body,"oldPassword")??"";var next=Text(body,"newPassword")??"";if(!CloudPasswordService.Verify(old,current["passwordHash"]?.GetValue<string>()))return Results.BadRequest(new{message="Password lama salah."});if(next.Length<8||!next.Any(char.IsLetter)||!next.Any(char.IsDigit))return Results.BadRequest(new{message="Password baru minimal 8 karakter, berisi huruf dan angka."});await store.WriteAsync(s=>{var user=Find(s,current["id"]?.GetValue<string>());if(user is not null){user["passwordHash"]=CloudPasswordService.Hash(next);user["passwordResetRequired"]=false;}return 0;});return Results.Ok(new{success=true});});
        app.MapPost("/api/auth/2fa/setup", async (HttpContext c,CloudStateStore store)=>{var deny=CloudAuthorization.Require(c,"PS");if(deny is not null)return deny;if(c.Items["CloudUser"] is not JsonObject current)return Results.Unauthorized();var setup=await store.WriteAsync(s=>{var user=Find(s,current["id"]?.GetValue<string>());if(user is null)return null;var secret=Text(user,"twoFaPendingSecret")??CloudTotpService.GenerateSecret();user["twoFaPendingSecret"]=secret;var email=Text(user,"email")??"user";return new{secret,otpauthUri=$"otpauth://totp/ERPKlinikCloud:{Uri.EscapeDataString(email)}?secret={secret}&issuer=ERPKlinikCloud",currentDemoCode=CloudTotpService.Code(secret)};});return setup is null?Results.NotFound(new{message="User tidak ditemukan"}):Results.Ok(setup);});
        app.MapPost("/api/auth/2fa/verify", async (JsonObject body,HttpContext c,CloudStateStore store)=>{var deny=CloudAuthorization.Require(c,"PS");if(deny is not null)return deny;if(c.Items["CloudUser"] is not JsonObject current)return Results.Unauthorized();var ok=await store.WriteAsync(s=>{var user=Find(s,current["id"]?.GetValue<string>());var secret=Text(user,"twoFaPendingSecret");if(user is null||string.IsNullOrWhiteSpace(secret)||!CloudTotpService.Verify(secret,Text(body,"code")))return false;user["twoFaSecret"]=secret;user.Remove("twoFaPendingSecret");user["twoFaEnabled"]=true;return true;});return ok?Results.Ok(new{success=true,twoFaEnabled=true}):Results.BadRequest(new{message="Setup 2FA belum dimulai atau kode OTP 6 digit tidak cocok"});});
        app.MapPost("/api/auth/2fa/disable", async (HttpContext c,CloudStateStore store)=>{var deny=CloudAuthorization.Require(c,"PS");if(deny is not null)return deny;if(c.Items["CloudUser"] is not JsonObject current)return Results.Unauthorized();await store.WriteAsync(s=>{var user=Find(s,current["id"]?.GetValue<string>());if(user is not null){user["twoFaEnabled"]=false;user.Remove("twoFaSecret");user.Remove("twoFaPendingSecret");}return 0;});return Results.Ok(new{success=true,twoFaEnabled=false});});
        app.MapGet("/api/auth/sessions", async (HttpContext c,CloudStateStore store)=>{var deny=CloudAuthorization.Require(c,"PS");return deny??Results.Ok(await store.ReadAsync(s=>Items(s,"activeSessions").ToArray()));});
        app.MapDelete("/api/auth/sessions/{sessionId}", async (string sessionId,HttpContext c,CloudStateStore store)=>{var deny=CloudAuthorization.Require(c,"PS","edit");if(deny is not null)return deny;await store.WriteAsync(s=>{var sessions=Items(s,"activeSessions");var found=sessions.Select(x=>x?.AsObject()).FirstOrDefault(x=>Text(x,"sessionId")==sessionId);if(found is not null)sessions.Remove(found);return 0;});return Results.Ok(new{success=true});});
        return app;
    }
    private static JsonArray Items(JsonObject state,string name)=>state[name] as JsonArray??(state[name]=new JsonArray()).AsArray();
    private static JsonObject? Find(JsonObject state,string? id)=>Items(state,"users").Select(x=>x?.AsObject()).FirstOrDefault(x=>Text(x,"id")==id);
    private static string? Text(JsonObject? item,string key)=>item?[key]?.GetValue<string>();
    private static JsonObject Safe(JsonObject user){var value=user.DeepClone().AsObject();foreach(var key in new[]{"passwordHash","password","twoFaSecret","twoFaPendingSecret","cabangPasswordReset"})value.Remove(key);return value;}
}

public static class CloudTotpService
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    public static string GenerateSecret() { var bytes=RandomNumberGenerator.GetBytes(20);var bits=0;var value=0;var result=new StringBuilder();foreach(var b in bytes){value=(value<<8)|b;bits+=8;while(bits>=5){result.Append(Alphabet[(value>>(bits-5))&31]);bits-=5;}}if(bits>0)result.Append(Alphabet[(value<<(5-bits))&31]);return result.ToString(); }
    public static string Code(string secret,long offset=0){var counter=DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30+offset;var bytes=Decode(secret);var message=BitConverter.GetBytes(counter);if(BitConverter.IsLittleEndian)Array.Reverse(message);using var hmac=new HMACSHA1(bytes);var hash=hmac.ComputeHash(message);var at=hash[^1]&0x0f;var value=((hash[at]&0x7f)<<24)|((hash[at+1]&0xff)<<16)|((hash[at+2]&0xff)<<8)|(hash[at+3]&0xff);return (value%1_000_000).ToString("D6");}
    public static bool Verify(string? secret,string? code)=>!string.IsNullOrWhiteSpace(secret)&&!string.IsNullOrWhiteSpace(code)&&new[]{-1L,0,1}.Any(offset=>CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Code(secret,offset)),Encoding.UTF8.GetBytes(code.Trim())));
    private static byte[] Decode(string secret){var value=0;var bits=0;var bytes=new List<byte>();foreach(var ch in secret.Trim().ToUpperInvariant()){var index=Alphabet.IndexOf(ch);if(index<0)continue;value=(value<<5)|index;bits+=5;if(bits>=8){bytes.Add((byte)(value>>(bits-8)));bits-=8;}}return bytes.ToArray();}
}
