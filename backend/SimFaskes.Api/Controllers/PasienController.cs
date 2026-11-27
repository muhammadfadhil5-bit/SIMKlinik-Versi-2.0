using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record PasienRequest(
    [Required(ErrorMessage = "Nama wajib diisi.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Nama minimal 3 huruf.")]
    string Nama,

    [Required(ErrorMessage = "NIK wajib diisi.")]
    [RegularExpression(@"^\d{16}$", ErrorMessage = "NIK harus 16 digit angka.")]
    string Nik,

    DateOnly TanggalLahir,

    [Required(ErrorMessage = "Nomor HP wajib diisi.")]
    [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP harus 10 sampai 13 digit.")]
    string NoHp,

    [StringLength(200)] string? Alergi = null);

public record PasienDto(int Id, string Rm, string Nama, string Nik, DateOnly TglLahir, string Hp, string Alergi);

[ApiController]
[Route("api/pasien")]
[Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
public class PasienController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    // GET /api/pasien?cari=budi  -> cari berdasarkan nama, NIK, nomor RM, atau tanggal lahir
    [HttpGet]
    public async Task<List<PasienDto>> Cari([FromQuery] string? cari)
    {
        var q = db.Pasien.AsNoTracking().Where(p => p.FacilityId == FacilityId);

        if (!string.IsNullOrWhiteSpace(cari))
        {
            var kata = cari.Trim();
            var tanggal = DateOnly.TryParse(kata, out var t) ? t : (DateOnly?)null;
            q = q.Where(p => p.Nama.Contains(kata) || p.Nik.Contains(kata) || p.NoRm.Contains(kata)
                || (tanggal != null && p.TanggalLahir == tanggal));
        }

        return await q.OrderBy(p => p.Nama).Take(20)
            .Select(p => new PasienDto(p.Id, p.NoRm, p.Nama, p.Nik, p.TanggalLahir, p.NoHp, p.Alergi ?? "-"))
            .ToListAsync();
    }

    // POST /api/pasien  -> daftar pasien baru dengan nomor RM otomatis
    [HttpPost]
    [Authorize(Roles = Roles.Pendaftaran)]
    public async Task<ActionResult<PasienDto>> Create(PasienRequest input)
    {
        var kembar = await db.Pasien.AsNoTracking()
            .FirstOrDefaultAsync(p => p.FacilityId == FacilityId && p.Nik == input.Nik);
        if (kembar is not null) return Conflict($"NIK sudah terdaftar atas nama {kembar.Nama} ({kembar.NoRm}).");

        var pasien = await BuatPasienAsync(db, FacilityId, input);
        return new PasienDto(pasien.Id, pasien.NoRm, pasien.Nama, pasien.Nik, pasien.TanggalLahir, pasien.NoHp, pasien.Alergi ?? "-");
    }

    // Nomor RM diambil dari Id agar tidak mungkin kembar saat pendaftaran bersamaan.
    internal static async Task<Pasien> BuatPasienAsync(AppDbContext db, int facilityId, PasienRequest input)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var pasien = new Pasien
        {
            FacilityId = facilityId,
            NoRm = "TMP-" + Guid.NewGuid().ToString("N")[..12],
            Nama = input.Nama.Trim(),
            Nik = input.Nik,
            TanggalLahir = input.TanggalLahir,
            NoHp = input.NoHp,
            Alergi = string.IsNullOrWhiteSpace(input.Alergi) ? null : input.Alergi.Trim(),
        };
        db.Pasien.Add(pasien);
        await db.SaveChangesAsync();
        pasien.NoRm = $"RM-{pasien.Id:D6}";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return pasien;
    }
}
