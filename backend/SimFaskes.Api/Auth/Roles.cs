namespace SimFaskes.Api.Auth;

// 9 role staf untuk minggu ini (lihat rancangan bagian 8).
// Dipakai di [Authorize(Roles = ...)], jadi tulis lewat konstanta biar nggak typo.
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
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
        SuperAdmin, Owner, KepalaKlinik, Pendaftaran, Perawat,
        Dokter, Farmasi, Laboratorium, Kasir, Apotek,
    ];
}
