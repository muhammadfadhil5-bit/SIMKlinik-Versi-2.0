using SimFaskes.Api.Auth;

namespace SimFaskes.Api.Data;

public static class StatusKunjungan
{
    public const string Registered = "REGISTERED";
    public const string Waiting = "WAITING";
    public const string Triage = "TRIAGE";
    public const string InConsultation = "IN_CONSULTATION";
    public const string SupportingService = "SUPPORTING_SERVICE";
    public const string Billing = "BILLING";
    public const string Completed = "COMPLETED";
    public const string Cancelled = "CANCELLED";
    public const string NoShow = "NO_SHOW";

    // Aturan perpindahan: (status asal, status tujuan) -> role yang boleh melakukannya.
    private static readonly Dictionary<(string Dari, string Ke), string[]> Aturan = new()
    {
        [(Registered, Waiting)] = [Roles.Pendaftaran, Roles.KepalaKlinik, Roles.Perawat],
        [(Registered, Cancelled)] = [Roles.Pendaftaran, Roles.KepalaKlinik, Roles.Perawat],
        // Reservasi online yang tidak datang (belum pernah dapat nomor antrean).
        [(Registered, NoShow)] = [Roles.Pendaftaran, Roles.KepalaKlinik, Roles.Perawat],
        [(Waiting, Triage)] = [Roles.Pendaftaran, Roles.KepalaKlinik, Roles.Perawat],
        [(Waiting, NoShow)] = [Roles.Pendaftaran, Roles.KepalaKlinik, Roles.Perawat],
        // Kepala klinik: tugas administratif penuh, tugas klinis hanya lihat. Triage (tanda vital, kirim ke dokter) = tugas klinis.
        [(Triage, InConsultation)] = [Roles.Perawat],
        [(InConsultation, SupportingService)] = [Roles.Dokter],
        [(InConsultation, Billing)] = [Roles.Dokter],
        [(SupportingService, InConsultation)] = [Roles.Laboratorium, Roles.KepalaKlinik],
        [(Billing, Completed)] = [Roles.Kasir, Roles.Farmasi, Roles.KepalaKlinik],
        // Kasir mengembalikan resep ke dokter (obat tidak tersedia & tidak ada pengganti setara) — hanya sebelum dibayar (dicek di endpoint).
        [(Billing, InConsultation)] = [Roles.Kasir, Roles.KepalaKlinik],
    };

    public static string[]? RoleYangBoleh(string dari, string ke) =>
        Aturan.TryGetValue((dari, ke), out var roles) ? roles : null;
}
