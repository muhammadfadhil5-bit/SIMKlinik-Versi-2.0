using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Database ----------
// Sambungin AppDbContext ke MariaDB pakai connection string "Default" dari appsettings.json.
// Versi server ditulis manual (bukan AutoDetect) supaya bikin migration nggak wajib DB nyala.
var connectionString = builder.Configuration.GetConnectionString("Default");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, new MariaDbServerVersion(new Version(12, 3, 4))));

// ---------- Akun & role (ASP.NET Core Identity) ----------
builder.Services
    .AddIdentityCore<AppUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;              // 5x salah password...
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5); // ...dikunci 5 menit
        o.User.RequireUniqueEmail = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();

// ---------- Login pakai token JWT ----------
var jwtSection = builder.Configuration.GetSection("Jwt");
builder.Services.Configure<JwtOptions>(jwtSection);
var jwt = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key belum diisi atau kurang dari 32 karakter (cek appsettings).");

builder.Services.AddScoped<TokenService>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // pakai nama claim apa adanya ("role", "name", ...)
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = AppClaims.UserName,
            RoleClaimType = AppClaims.Role,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddScoped<KunjunganService>();
builder.Services.Configure<OngkirOptions>(builder.Configuration.GetSection("Apotek:Ongkir"));
builder.Services.AddScoped<ApotekService>();
builder.Services.AddScoped<PelayananService>();

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    await DbSeeder.SeedAsync(app.Services, app.Configuration); // role + akun test
}

app.UseHttpsRedirection();

app.UseAuthentication(); // baca token -> siapa user-nya
app.UseAuthorization();  // cek boleh akses atau nggak

app.MapControllers();

app.Run();
