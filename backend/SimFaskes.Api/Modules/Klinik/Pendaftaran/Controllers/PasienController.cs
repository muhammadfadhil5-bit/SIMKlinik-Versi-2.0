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

    [StringLength(200)] string? Alergi = null,

    // Data tambahan, semuanya opsional (sementara, menunggu keputusan klinik kolom mana yang wajib).
    [RegularExpression("^[LP]$", ErrorMessage = "Jenis kelamin L atau P.")] string? JenisKelamin = null,
    [StringLength(300)] string? Alamat = null,
    [RegularExpression(@"^\d{13}$", ErrorMessage = "Nomor kartu BPJS harus 13 digit.")] string? NoBpjs = null,
    [StringLength(150)] string? KontakKeluargaNama = null,
    [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP keluarga harus 10 sampai 13 digit.")] string? KontakKeluargaHp = null,
    [StringLength(20)] string? IhsNumber = null);

public record PasienDto(int Id, string Rm, string Nama, string Nik, DateOnly TglLahir, string Hp, string Alergi,
    string? JenisKelamin = null, string? Alamat = null, string? NoBpjs = null,
    string? KontakKeluargaNama = null, string? KontakKeluargaHp = null, string? IhsNumber = null, bool BelumLengkap = false)
{
    public static PasienDto Dari(Pasien p) => new(p.Id, p.NoRm, p.Nama, p.Nik ?? "", p.TanggalLahir, p.NoHp, p.Alergi ?? "-",
        p.JenisKelamin, p.Alamat, p.NoBpjs, p.KontakKeluargaNama, p.KontakKeluargaHp, p.IhsNumber, p.DataBelumLengkap);
}

public record GabungRequest(int KeId);
/// <summary>Pasien hasil gabungan, jumlah catatan riwayat yang dipindah, dan nomor RM darurat yang sudah tidak dipakai.</summary>
public record GabungHasil(PasienDto Pasien, int RiwayatDipindah, string RmLama);

[ApiController]
[Route("api/pasien")]
// Perawat ikut boleh mencari (dipakai halaman IGD); menambah dan mengubah tetap khusus Pendaftaran.
[Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik},{Roles.Perawat}")]
public class PasienController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    // GET /api/pasien?cari=budi  -> cari berdasarkan nama, NIK, nomor RM, atau tanggal lahir
    // GET /api/pasien?belumLengkap=true -> pasien darurat IGD yang datanya belum dilengkapi
    [HttpGet]
    public async Task<List<PasienDto>> Cari([FromQuery] string? cari, [FromQuery] bool belumLengkap = false)
    {
        // Pasien yang sudah digabung tidak tampil lagi; riwayatnya sudah pindah ke pasien tujuan.
        var q = db.Pasien.AsNoTracking().Where(p => p.FacilityId == FacilityId && p.DigabungKePasienId == null);
        if (belumLengkap) q = q.Where(p => p.DataBelumLengkap);

        var hasil = new List<Pasien>();
        if (!string.IsNullOrWhiteSpace(cari))
        {
            var kata = cari.Trim();
            var tanggal = DateOnly.TryParse(kata, out var t) ? t : (DateOnly?)null;
            q = q.Where(p => p.Nama.Contains(kata) || (p.Nik != null && p.Nik.Contains(kata)) || p.NoRm.Contains(kata)
                || (tanggal != null && p.TanggalLahir == tanggal));

            // Nomor RM lama (mis. dari gelang IGD) milik pasien yang sudah digabung -> tampilkan pasien tujuannya.
            var tujuanId = await db.Pasien.AsNoTracking()
                .Where(p => p.FacilityId == FacilityId && p.NoRm == kata && p.DigabungKePasienId != null)
                .Select(p => p.DigabungKePasienId).FirstOrDefaultAsync();
            if (tujuanId is int idTujuan && !belumLengkap)
                hasil.AddRange(await db.Pasien.AsNoTracking().Where(p => p.Id == idTujuan).ToListAsync());
        }

        hasil.AddRange(await q.OrderBy(p => p.Nama).Take(20).ToListAsync());
        return hasil.DistinctBy(p => p.Id).Select(PasienDto.Dari).ToList();
    }

    // POST /api/pasien/21/gabung {"keId": 5}
    // Pasien darurat IGD (data belum lengkap) ternyata pasien lama: seluruh riwayatnya (kunjungan poli, IGD, rawat inap,
    // informed consent) dipindah ke pasien lama, lalu pasien darurat ditandai "digabung". Tidak bisa dibatalkan lewat aplikasi.
    [HttpPost("{id:int}/gabung")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<GabungHasil>> Gabung(int id, GabungRequest input)
    {
        var sumber = await db.Pasien.FirstOrDefaultAsync(p => p.Id == id && p.FacilityId == FacilityId && p.DigabungKePasienId == null);
        if (sumber is null) return NotFound("Pasien yang akan digabung tidak ditemukan.");
        // Dibatasi ke pasien darurat supaya dua rekam medis lengkap tidak tergabung karena salah klik.
        if (!sumber.DataBelumLengkap) return BadRequest("Hanya pasien darurat IGD (data belum lengkap) yang bisa digabung ke pasien lama.");
        if (input.KeId == id) return BadRequest("Pilih pasien lama yang berbeda.");
        var tujuan = await db.Pasien.FirstOrDefaultAsync(p => p.Id == input.KeId && p.FacilityId == FacilityId && p.DigabungKePasienId == null);
        if (tujuan is null) return NotFound("Pasien lama tidak ditemukan.");
        if (tujuan.DataBelumLengkap) return BadRequest("Pasien tujuan juga belum lengkap datanya. Pilih pasien lama yang sudah lengkap.");

        // Satu pasien tidak boleh tercatat dirawat di dua bed sekaligus.
        var sumberDirawat = await db.RawatInap.AnyAsync(r => r.PasienId == sumber.Id && r.Status == StatusInap.Dirawat);
        var tujuanDirawat = await db.RawatInap.AnyAsync(r => r.PasienId == tujuan.Id && r.Status == StatusInap.Dirawat);
        if (sumberDirawat && tujuanDirawat)
            return Conflict($"{sumber.Nama} dan {tujuan.Nama} sama-sama sedang dirawat inap. Pulangkan salah satu dulu.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var pindah = await db.Kunjungan.Where(x => x.PasienId == sumber.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasienId, tujuan.Id))
            + await db.KunjunganIgd.Where(x => x.PasienId == sumber.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasienId, tujuan.Id))
            + await db.RawatInap.Where(x => x.PasienId == sumber.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasienId, tujuan.Id))
            + await db.InformedConsent.Where(x => x.PasienId == sumber.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.PasienId, tujuan.Id));

        // Data pasien lama dianggap benar; dari pasien darurat hanya diambil yang belum ada di pasien lama.
        tujuan.Alergi = GabungTeks(tujuan.Alergi, sumber.Alergi);
        tujuan.JenisKelamin ??= sumber.JenisKelamin;
        tujuan.KontakKeluargaNama ??= sumber.KontakKeluargaNama;
        tujuan.KontakKeluargaHp ??= sumber.KontakKeluargaHp;

        sumber.DigabungKePasienId = tujuan.Id;
        sumber.DigabungPada = DateTime.Now;
        sumber.DataBelumLengkap = false;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new GabungHasil(PasienDto.Dari(tujuan), pindah, sumber.NoRm);
    }

    /// <summary>Gabungkan dua catatan alergi tanpa duplikat, mis. "Amoksisilin" + "Seafood" -> "Amoksisilin, Seafood".</summary>
    static string? GabungTeks(string? a, string? b)
    {
        var bagian = new[] { a, b }.Where(s => !string.IsNullOrWhiteSpace(s) && s.Trim() != "-")
            .SelectMany(s => s!.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var teks = string.Join(", ", bagian);
        return teks.Length == 0 ? null : teks.Length > 200 ? teks[..200] : teks;
    }

    // POST /api/pasien  -> daftar pasien baru dengan nomor RM otomatis
    [HttpPost]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<PasienDto>> Create(PasienRequest input)
    {
        var kembar = await db.Pasien.AsNoTracking()
            .FirstOrDefaultAsync(p => p.FacilityId == FacilityId && p.Nik == input.Nik);
        if (kembar is not null) return Conflict($"NIK sudah terdaftar atas nama {kembar.Nama} ({kembar.NoRm}).");

        var pasien = await BuatPasienAsync(db, FacilityId, input);
        return PasienDto.Dari(pasien);
    }

    // PUT /api/pasien/5  -> ubah data pasien (salah ketik nama, ganti nomor HP, lengkapi data tambahan).
    // Nomor RM tidak bisa diubah. Alergi diisi dari triase, jadi kalau tidak dikirim, nilai lama dipertahankan.
    // Data pasien tidak dikirim ke cloud (privasi), jadi tidak ada antrean sinkron di sini.
    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<PasienDto>> Ubah(int id, PasienRequest input)
    {
        var pasien = await db.Pasien.FirstOrDefaultAsync(p => p.Id == id && p.FacilityId == FacilityId);
        if (pasien is null) return NotFound("Pasien tidak ditemukan.");

        var kembar = await db.Pasien.AsNoTracking()
            .FirstOrDefaultAsync(p => p.FacilityId == FacilityId && p.Nik == input.Nik && p.Id != id);
        if (kembar is not null) return Conflict($"NIK sudah terdaftar atas nama {kembar.Nama} ({kembar.NoRm}).");

        pasien.Nama = input.Nama.Trim();
        pasien.Nik = input.Nik;
        pasien.TanggalLahir = input.TanggalLahir;
        pasien.NoHp = input.NoHp;
        if (input.Alergi is not null) pasien.Alergi = Bersih(input.Alergi);
        pasien.JenisKelamin = Bersih(input.JenisKelamin);
        pasien.Alamat = Bersih(input.Alamat);
        pasien.NoBpjs = Bersih(input.NoBpjs);
        pasien.KontakKeluargaNama = Bersih(input.KontakKeluargaNama);
        pasien.KontakKeluargaHp = Bersih(input.KontakKeluargaHp);
        pasien.IhsNumber = Bersih(input.IhsNumber);
        // Form ubah mewajibkan NIK, HP, dan tanggal lahir asli, jadi setelah disimpan data pasien darurat dianggap lengkap.
        pasien.DataBelumLengkap = false;
        await db.SaveChangesAsync();
        return PasienDto.Dari(pasien);
    }

    static string? Bersih(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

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
            Alergi = Bersih(input.Alergi),
            JenisKelamin = Bersih(input.JenisKelamin),
            Alamat = Bersih(input.Alamat),
            NoBpjs = Bersih(input.NoBpjs),
            KontakKeluargaNama = Bersih(input.KontakKeluargaNama),
            KontakKeluargaHp = Bersih(input.KontakKeluargaHp),
            IhsNumber = Bersih(input.IhsNumber),
        };
        db.Pasien.Add(pasien);
        await db.SaveChangesAsync();
        pasien.NoRm = $"RM-{pasien.Id:D6}";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return pasien;
    }
}
