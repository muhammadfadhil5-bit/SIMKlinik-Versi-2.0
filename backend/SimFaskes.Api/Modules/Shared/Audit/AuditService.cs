using System.Security.Claims;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>
/// Pencatat audit log untuk aksi admin penting (akun, jadwal dokter, master layanan, profil, printer, backup)
/// memakai tabel audit_log yang sama dengan koreksi kasir. Baris tidak pernah diubah atau dihapus.
/// </summary>
public static class Audit
{
    /// <summary>Tambah satu baris audit (belum disimpan; ikut SaveChanges pemanggil).</summary>
    public static void Catat(AppDbContext db, ClaimsPrincipal oleh, string modul, string objek, string kolom,
        string? lama, string? baru, string? alasan = null, string konteks = "", int refId = 0)
    {
        var a = new AuditLog
        {
            FacilityId = oleh.GetFacilityId(), OlehUserId = oleh.GetUserId(), OlehNama = oleh.FindFirstValue(AppClaims.Name) ?? "",
            Modul = modul, Objek = Potong(objek, 100), Kolom = Potong(kolom, 50), NilaiLama = PotongNull(lama), NilaiBaru = PotongNull(baru),
            Alasan = string.IsNullOrWhiteSpace(alasan) ? "-" : Potong(alasan.Trim(), 300), Konteks = Potong(konteks, 5), RefId = refId,
        };
        db.AuditLog.Add(a);
        KirimKePusat(db, a);
    }

    /// <summary>Audit untuk aksi yang datang dari pusat lewat sinkron (tanpa pengguna login di cabang).</summary>
    public static void CatatSistem(AppDbContext db, int facilityId, string olehNama, string modul, string objek, string kolom,
        string? lama, string? baru, string? alasan = null)
    {
        var a = new AuditLog
        {
            FacilityId = facilityId, OlehUserId = "pusat", OlehNama = Potong(olehNama, 150),
            Modul = modul, Objek = Potong(objek, 100), Kolom = Potong(kolom, 50), NilaiLama = PotongNull(lama), NilaiBaru = PotongNull(baru),
            Alasan = string.IsNullOrWhiteSpace(alasan) ? "-" : Potong(alasan.Trim(), 300),
        };
        db.AuditLog.Add(a);
        KirimKePusat(db, a);
    }

    /// <summary>Salinan audit log dikirim ke pusat lewat antrean kiriman (ikut SaveChanges yang sama; terkirim saat online).</summary>
    public static void KirimKePusat(AppDbContext db, AuditLog a) =>
        Outlet.Kiriman.CatatData(db, Outlet.Kiriman.AuditLog, $"Audit {a.Modul}: {a.Objek} · {a.Kolom}", new
        {
            waktu = a.Waktu.ToString("yyyy-MM-dd HH:mm:ss"), oleh = a.OlehNama, modul = a.Modul, objek = a.Objek, kolom = a.Kolom,
            lama = a.NilaiLama, baru = a.NilaiBaru, alasan = a.Alasan,
        });

    private static string Potong(string s, int n) => s.Length > n ? s[..n] : s;
    private static string? PotongNull(string? s) => s is null ? null : Potong(s, 200);
}
