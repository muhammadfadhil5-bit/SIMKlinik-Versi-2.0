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
}
