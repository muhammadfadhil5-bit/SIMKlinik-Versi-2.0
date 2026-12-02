namespace SimFaskes.Api.Auth;

// Peran petugas di server cabang. Dipakai di [Authorize(Roles = ...)], jadi tulis lewat konstanta biar nggak typo.
// Satu akun boleh punya beberapa peran; haknya digabung (union).
// SuperAdmin TIDAK ada di server cabang: SuperAdmin hanya satu di seluruh sistem dan bekerja di pusat (cloud ERP).
public static class Roles
{
    /// <summary>Admin cabang (satu per cabang): kelola akun staf, master layanan, jadwal dokter, profil, printer, backup cabangnya.</summary>
    public const string Admin = "Admin";
    public const string Owner = "Owner";
    public const string KepalaKlinik = "KepalaKlinik";
    public const string Pendaftaran = "Pendaftaran";
    public const string Perawat = "Perawat";
    public const string Dokter = "Dokter";
    public const string Farmasi = "Farmasi";
    public const string Laboratorium = "Laboratorium";
    public const string Kasir = "Kasir";
    // Petugas apotek (unit usaha terpisah dari farmasi klinik): memproses pesanan obat online.
    public const string Apotek = "Apotek";

    public static readonly string[] All =
    [
        Admin, Owner, KepalaKlinik, Pendaftaran, Perawat,
        Dokter, Farmasi, Laboratorium, Kasir, Apotek,
    ];
}
