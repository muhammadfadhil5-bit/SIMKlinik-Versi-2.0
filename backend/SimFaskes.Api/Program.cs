using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Pada Windows, host .NET dapat menambahkan Windows Event Log secara otomatis.
// Akun pengembang biasa tidak selalu boleh menulis sumber ".NET Runtime"; kegagalan
// provider itu sebelumnya memutus seluruh koneksi HTTP. Server lokal cukup mencatat
// ke console (yang disimpan launcher pada .erp-run/logs), sehingga tidak bergantung
// pada hak administrator Windows.
if (builder.Environment.IsDevelopment())
{
    builder.Logging.ClearProviders();
    builder.Logging.AddSimpleConsole(options =>
    {
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
    });
}

// Key Data Protection disimpan dekat runtime aplikasi, bukan di profil Windows global.
// Server outlet dijalankan dari beberapa jendela/proses; key DPAPI profil yang berbeda
// dapat membuat seluruh request terputus. Database klinik tidak ikut terpengaruh.
var dataProtectionPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtection-Keys");
Directory.CreateDirectory(dataProtectionPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath))
    .SetApplicationName("SimFaskes");

// ---------- Mode outlet (server lokal ERP) ----------
// Kosong = mode gabungan seperti semula. Diisi lewat variabel lingkungan Outlet__Kode, dst. (lihat jalankan-erp.ps1).
var opsiOutlet = builder.Configuration.GetSection("Outlet").Get<OutletOptions>() ?? new OutletOptions();
OutletAktif.Opsi = opsiOutlet;
builder.Services.Configure<OutletOptions>(builder.Configuration.GetSection("Outlet"));
builder.Services.AddSingleton<StatusSinkron>();
builder.Services.AddHttpClient("cloud", c =>
{
    c.Timeout = TimeSpan.FromSeconds(10);
    // Token sinkron cabang (dibuat Super Admin di cloud). Kosong = cabang belum diberi token (masa transisi).
    if (!string.IsNullOrWhiteSpace(opsiOutlet.SyncToken)) c.DefaultRequestHeaders.Add("X-Outlet-Token", opsiOutlet.SyncToken);
});
builder.Services.AddHttpClient("portal", c => c.Timeout = TimeSpan.FromSeconds(20));
// Bridging SATUSEHAT (Kemenkes): kredensial dari variabel lingkungan SatuSehat__* (diisi jalankan-erp.ps1 dari satusehat.json lokal).
builder.Services.Configure<SatuSehatOptions>(builder.Configuration.GetSection("SatuSehat"));
builder.Services.AddHttpClient("satusehat", c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<SatuSehatClient>();
// Sinkron dua arah: lokal → pusat (antrean kiriman), pusat → lokal (tarik data master: polling + pemberitahuan WebSocket).
builder.Services.AddSingleton<SinkronCloudService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SinkronCloudService>());
builder.Services.AddSingleton<SinkronMasterService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<SinkronMasterService>());
builder.Services.AddHostedService<SinkronRealtimeService>();
builder.Services.AddHostedService<SipnapOtomatisService>(); // apotek: SIPNAP bulan lalu dikirim otomatis ke pusat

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
builder.Services.AddScoped<InvoiceTagihanService>();
builder.Services.AddScoped<RawatInapService>();
builder.Services.AddScoped<TindakanService>();

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    if (!OutletAktif.Portal)
    {
        // Semua database lokal, termasuk mode gabungan, dibuat dan diperbarui otomatis.
        // Portal pusat tidak memiliki database outlet sendiri.
        using var scope = app.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
    if (!OutletAktif.Portal) await DbSeeder.SeedAsync(app.Services, app.Configuration); // role + akun test
    if (!OutletAktif.Portal)
    {
        // Stok contoh yang baru dibuat seeder belum punya batch: jadikan batch "stok awal" (sekali, hanya obat tanpa batch).
        using var scope = app.Services.CreateScope();
        // Zat aktif / kekuatan / bentuk sediaan obat yang masih kosong diurai dari nama (dasar substitusi obat setara di kasir).
        try { await ObatSetara.IsiKosongAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>()); }
        catch (Exception e) { app.Logger.LogWarning(e, "Mengisi zat aktif/kekuatan obat gagal"); }
        try { await StokBatchService.IsiStokAwalAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>()); }
        catch (Exception e) { app.Logger.LogWarning(e, "Batch stok awal belum bisa dibuat (migrasi belum dijalankan?)"); }
    }
}

app.UseHttpsRedirection();

if (OutletAktif.Portal) app.Use(PortalPusat.TeruskanAsync); // /api diteruskan ke server outlet

app.UseAuthentication(); // baca token -> siapa user-nya
// Akun yang masih memakai password awal (akun dari HR cloud) hanya boleh ke /api/auth/* sampai password diganti.
app.Use(async (ctx, next) =>
{
    if (ctx.User.HasClaim(AppClaims.WajibGantiPassword, "1")
        && ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/api/auth"))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsync("Ganti password awal dulu sebelum mulai bekerja.");
        return;
    }
    await next();
});
app.UseAuthorization();  // cek boleh akses atau nggak

app.MapControllers();

// Server outlet juga menyajikan web (hasil build Angular), jadi http://localhost:5181 langsung membuka aplikasinya.
if (!string.IsNullOrWhiteSpace(opsiOutlet.WebRoot) && Directory.Exists(opsiOutlet.WebRoot))
{
    var web = new PhysicalFileProvider(Path.GetFullPath(opsiOutlet.WebRoot));
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = web });
    // Model 3D (.glb) belum dikenal ASP.NET secara bawaan, jadi tipenya didaftarkan supaya tidak dijawab 404.
    var tipe = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
    tipe.Mappings[".glb"] = "model/gltf-binary";
    tipe.Mappings[".gltf"] = "model/gltf+json";
    app.UseStaticFiles(new StaticFileOptions { FileProvider = web, ContentTypeProvider = tipe });
    app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = web });
}

app.Run();
