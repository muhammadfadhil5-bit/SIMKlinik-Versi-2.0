using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;

namespace SimFaskes.Api.Data;

// Dijalankan sekali tiap aplikasi start (hanya di Development).
// Bikin 9 role dan 1 akun test per role kalau belum ada. Aman dijalankan berulang.
public static class DbSeeder
{
    // username -> (nama lengkap, role)
    private static readonly (string UserName, string Nama, string Role)[] TestUsers =
    [
        ("admin",        "Admin Klinik",         Roles.Admin),
        ("owner",        "Owner Klinik",         Roles.Owner),
        ("kepalaklinik", "Kepala Klinik",        Roles.KepalaKlinik),
        ("pendaftaran",  "Petugas Pendaftaran",  Roles.Pendaftaran),
        ("perawat",      "Perawat",              Roles.Perawat),
        ("dokter",       "dr. Dokter Umum",      Roles.Dokter),
        ("farmasi",      "Petugas Farmasi",      Roles.Farmasi),
        ("lab",          "Petugas Laboratorium", Roles.Laboratorium),
        ("kasir",        "Kasir",                Roles.Kasir),
    ];

    // Pasien contoh agar halaman pendaftaran langsung bisa dicoba.
    private static async Task SeedPasienAsync(AppDbContext db)
    {
        // Pasien contoh milik Klinik Utama (Id 1): hanya di server gabungan atau server lokal Klinik Utama.
        if (!Outlet.OutletAktif.Seed(DemoSeeder.KodeKlinikUtama)) return;
        if (await db.Pasien.AnyAsync()) return;

        (string Nama, string Nik, string Lahir, string Hp, string? Alergi)[] contoh =
        [
            ("Budi Santoso", "3174011203850002", "1985-03-12", "081234500121", "Penisilin"),
            ("Siti Aminah", "3174015507900004", "1990-07-15", "081234500122", null),
            ("Rizky Hidayat", "3174012209980001", "1998-09-22", "081234500123", null),
            ("Dewi Lestari", "3174016104920003", "1992-04-21", "081234500124", "Seafood"),
            ("Agus Setiawan", "3174010101760005", "1976-01-01", "081234500125", null),
            ("Nadia Putri", "3174014812010006", "2001-12-08", "081234500126", null),
        ];

        var nomor = 1;
        foreach (var p in contoh)
        {
            db.Pasien.Add(new Pasien
            {
                FacilityId = 1,
                NoRm = $"RM-{nomor++:D6}",
                Nama = p.Nama,
                Nik = p.Nik,
                TanggalLahir = DateOnly.Parse(p.Lahir),
                NoHp = p.Hp,
                Alergi = p.Alergi,
            });
        }
        await db.SaveChangesAsync();
    }

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await SeedPasienAsync(db);

        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        // Password akun test diambil dari appsettings.Development.json -> "Seed:DefaultPassword"
        var password = config["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DefaultPassword kosong, akun test tidak dibuat.");
            return;
        }

        // Di server lokal, akun petugas milik outlet ini. Owner ada di cloud ERP, jadi tidak dibuat di outlet.
        // Outlet apotek hanya mendapat admin cabang (akun "apotek" dibuat ApotekSeeder).
        var facilityAkun = 1;
        if (Outlet.OutletAktif.Opsi.Kode == DemoSeeder.KodeKlinikPratama) facilityAkun = await DemoSeeder.SiapkanKlinikPratamaAsync(db);
        else if (Outlet.OutletAktif.Apotek) facilityAkun = await ApotekSeeder.SiapkanCabangAsync(db);
        var akun = TestUsers.Where(u => Outlet.OutletAktif.Gabungan
            || (Outlet.OutletAktif.Apotek ? u.Role == Roles.Admin : u.Role != Roles.Owner));

        foreach (var (userName, nama, role) in akun)
        {
            if (await userManager.FindByNameAsync(userName) is not null) continue;

            var user = new AppUser { UserName = userName, NamaLengkap = nama, FacilityId = facilityAkun };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Gagal bikin user {User}: {Errors}", userName,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                continue;
            }
            await userManager.AddToRoleAsync(user, role);
        }

        // Cabang apotek, daftar obat contoh, dan akun petugas apotek (lihat ApotekSeeder.cs).
        if (Outlet.OutletAktif.Seed(ApotekSeeder.KodeApotek))
            await ApotekSeeder.SeedAsync(db, userManager, password, logger);

        // Kamar rawat inap Klinik Utama (master data, bukan data demo).
        await MasterPelayananSeeder.SeedKamarAsync(db);
        // Tarif contoh (sama dengan Master Tarif pusat) + penautan tindakan & kamar ke kode tarif pusat.
        await Services.TarifPusatLokal.SeedAsync(db);

        // Data simulasi untuk demo (lihat DemoSeeder.cs). Bisa dimatikan lewat "Seed:DemoKunjungan".
        // Master obat dan lab klinik dibuat di dalam DemoSeeder setelah Klinik Pratama ada.
        if (config.GetValue("Seed:DemoKunjungan", true))
        {
            if (Outlet.OutletAktif.Apotek) await RiwayatDemoSeeder.SeedAsync(db, logger); // hanya pesanan apotek lampau
            else await DemoSeeder.SeedAsync(db, userManager, logger);
        }
    }
}
