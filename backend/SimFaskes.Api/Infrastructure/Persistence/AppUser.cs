using Microsoft.AspNetCore.Identity;

namespace SimFaskes.Api.Data;

// Akun petugas. Username, password (di-hash), email, dll udah disediain IdentityUser.
// Di sini cuma nambah nama lengkap dan fasilitas tempat dia kerja.
public class AppUser : IdentityUser
{
    public string NamaLengkap { get; set; } = "";
    public int FacilityId { get; set; }
    public Facility? Facility { get; set; }
    public bool Aktif { get; set; } = true;

    /// <summary>Id akun di cloud ERP (dibuat HR). Kosong = akun lokal (akun test / dibuat di server ini).</summary>
    public string? ErpUserId { get; set; }
    /// <summary>true = masih memakai password awal; harus ganti password sebelum bisa bekerja.</summary>
    public bool WajibGantiPassword { get; set; }

    /// <summary>Jejak reset password terakhir oleh Admin cabang / SuperAdmin pusat (siapa dan kapan).</summary>
    public string? PasswordDiresetOleh { get; set; }
    public DateTime? PasswordDiresetPada { get; set; }
    /// <summary>Id perintah reset password dari SuperAdmin pusat yang sudah diterapkan (agar tidak diterapkan dua kali).</summary>
    public string? ResetPusatTerakhir { get; set; }
}
