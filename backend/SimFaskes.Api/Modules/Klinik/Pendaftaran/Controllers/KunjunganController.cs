using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record KunjunganRequest(
    int PasienId, int PoliId, int DokterId,
    [Required(ErrorMessage = "Penjamin wajib dipilih.")] [StringLength(50)] string Penjamin,
    [StringLength(500)] string? Keluhan,
    // Opsional: rujukan masuk & nomor SEP (simulasi).
    [StringLength(150)] string? AsalRujukan = null,
    [StringLength(40)] string? NoRujukan = null,
    [StringLength(30)] string? NoSep = null);

public record BookingRequest(
    [Required] [StringLength(150, MinimumLength = 3, ErrorMessage = "Nama minimal 3 huruf.")] string Nama,
    [Required] [RegularExpression(@"^\d{16}$", ErrorMessage = "NIK harus 16 digit angka.")] string Nik,
    DateOnly TanggalLahir,
    [Required] [RegularExpression(@"^\d{10,13}$", ErrorMessage = "Nomor HP harus 10 sampai 13 digit.")] string NoHp,
    int PoliId, int DokterId,
    [Required] [StringLength(50)] string Penjamin,
    [StringLength(500)] string? Keluhan,
    DateOnly TanggalJanji,
    [Required] [StringLength(5)] string JamJanji,
    [StringLength(50)] string? Metode);

public record UbahStatusRequest([Required] string Status);

public record RiwayatDto(string Status, string Jam);

public record KunjunganDto(
    int Id, string Tiket, DateOnly Tanggal, int PasienId, string Nama, string Rm, string Alergi,
    int PoliId, int DokterId, string Penjamin, string Status, string Jam, string Keluhan,
    string? JamJanji, string? Metode, List<RiwayatDto> Riwayat,
    string? AsalRujukan = null, string? NoRujukan = null, string? NoSep = null, DateOnly? TglLahir = null,
    string? KodeBooking = null, bool BelumKonfirmasi = false);

/// <summary>Hasil booking online. Tiket berisi kode booking (BK-xxxxx); nomor antrean diberikan saat pasien konfirmasi datang.</summary>
public record TiketDto(string Tiket, DateOnly Tanggal, string? JamJanji, string? Metode, bool Reservasi = true);
/// <summary>Isi tiket antrean yang dicetak di loket (kertas printer thermal).</summary>
public record TiketCetakDto(string Tiket, string KodeFasilitas, string NamaFasilitas, string? AlamatFasilitas, DateOnly Tanggal, DateTime Waktu,
    string NamaPasien, string Rm, string Poli, string? Dokter, string Penjamin, int Didepan, string? KodeBooking, string? JamJanji, string? PortalUrl);

[ApiController]
[Route("api/kunjungan")]
[Authorize]
public class KunjunganController(AppDbContext db, KunjunganService layanan, IOptions<OutletOptions> opsiOutlet) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    private static readonly string[] PeranPelayanan =
        [Roles.KepalaKlinik, Roles.Pendaftaran, Roles.Perawat, Roles.Dokter, Roles.Laboratorium, Roles.Farmasi, Roles.Kasir];

    // GET /api/kunjungan?tanggal=2026-11-19  -> daftar kunjungan pada tanggal tersebut
    [HttpGet]
    public async Task<List<KunjunganDto>> GetAll([FromQuery] DateOnly? tanggal)
    {
        var hari = tanggal ?? KunjunganService.HariIni;
        await layanan.HanguskanReservasiLewatAsync(FacilityId);
        // Owner dan Admin cabang hanya melihat data agregat, tanpa identitas pasien.
        var tanpaIdentitas = !User.Claims.Any(c => c.Type == AppClaims.Role && PeranPelayanan.Contains(c.Value));

        var daftar = await db.Kunjungan.AsNoTracking()
            .Include(k => k.Pasien)
            .Include(k => k.Riwayat)
            .Where(k => k.FacilityId == FacilityId && k.Tanggal == hari)
            .OrderBy(k => k.PoliId).ThenBy(k => k.NomorUrut)
            .ToListAsync();

        return daftar.Select(k => KeDto(k, tanpaIdentitas)).ToList();
    }

    // POST /api/kunjungan  -> petugas mendaftarkan kunjungan hari ini
    [HttpPost]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<KunjunganDto>> Create(KunjunganRequest input)
    {
        var pasien = await db.Pasien.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.PasienId && p.FacilityId == FacilityId);
        if (pasien is null) return BadRequest("Pasien tidak ditemukan.");

        try
        {
            var k = await layanan.BuatAsync(new DataKunjunganBaru(FacilityId, pasien.Id, input.PoliId, input.DokterId,
                input.Penjamin, input.Keluhan, KunjunganService.HariIni, null, null, User.GetUserId(),
                input.AsalRujukan, input.NoRujukan, input.NoSep));
            k.Pasien = pasien;
            return StatusCode(201, KeDto(k, false));
        }
        catch (AturanException e)
        {
            return StatusCode(e.KodeHttp, e.Message);
        }
    }

    // POST /api/kunjungan/booking?fasilitas=KLINIK02  -> pasien membuat janji dari portal, tanpa login
    // Tanpa ?fasilitas= janji dibuat di Klinik Utama.
    [HttpPost("booking")]
    [AllowAnonymous]
    public async Task<ActionResult<TiketDto>> Booking(BookingRequest input, [FromQuery] string? fasilitas)
    {
        var cabang = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (cabang is not int facilityId) return NotFound("Cabang tidak ditemukan.");

        var pasien = await db.Pasien.FirstOrDefaultAsync(p => p.FacilityId == facilityId && p.Nik == input.Nik);
        if (pasien is not null && (pasien.TanggalLahir != input.TanggalLahir
            || !string.Equals(pasien.Nama.Trim(), input.Nama.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return Conflict("Data tidak cocok dengan NIK yang terdaftar. Silakan hubungi klinik.");
        }

        pasien ??= await PasienController.BuatPasienAsync(db, facilityId,
            new PasienRequest(input.Nama, input.Nik, input.TanggalLahir, input.NoHp));

        try
        {
            var k = await layanan.BuatAsync(new DataKunjunganBaru(facilityId, pasien.Id, input.PoliId, input.DokterId,
                input.Penjamin, input.Keluhan, input.TanggalJanji, input.JamJanji, input.Metode, null));
            return StatusCode(201, new TiketDto(k.NomorAntrean, k.Tanggal, k.JamJanji, k.MetodeBayar));
        }
        catch (AturanException e)
        {
            return StatusCode(e.KodeHttp, e.Message);
        }
    }

    // GET /api/kunjungan/12/tiket  -> data untuk mencetak tiket antrean di loket
    [HttpGet("{id:int}/tiket")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<TiketCetakDto>> TiketCetak(int id)
    {
        var k = await db.Kunjungan.AsNoTracking().Include(x => x.Pasien).Include(x => x.Poli).Include(x => x.Dokter)
            .Include(x => x.Facility).Include(x => x.Riwayat)
            .FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Kunjungan tidak ditemukan.");
        if (k.ReservasiBelumDatang) return Conflict("Pasien booking online ini belum konfirmasi datang, jadi belum punya nomor antrean.");

        // Jumlah pasien yang masih menunggu di depan nomor ini (sama dengan halaman cek antrean).
        string[] menunggu = [StatusKunjungan.Registered, StatusKunjungan.Waiting];
        var didepan = menunggu.Contains(k.Status)
            ? await db.Kunjungan.CountAsync(x => x.FacilityId == k.FacilityId && x.PoliId == k.PoliId && x.Tanggal == k.Tanggal
                && x.NomorUrut > 0 && x.NomorUrut < k.NomorUrut && menunggu.Contains(x.Status))
            : 0;
        // Booking online: waktu di tiket = saat konfirmasi datang, bukan saat booking.
        var waktu = k.KodeBooking is null ? k.DibuatPada
            : k.Riwayat.Where(r => r.Status == StatusKunjungan.Waiting).Select(r => (DateTime?)r.Waktu).Min() ?? k.DibuatPada;

        // Nama outlet sama dengan yang tampil di aplikasi (mis. "Klinik Utama"); mode gabungan memakai nama di database.
        var namaFasilitas = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? k.Facility?.Nama ?? "";
        return new TiketCetakDto(k.NomorAntrean, k.Facility?.Kode ?? "", namaFasilitas, k.Facility?.Alamat, k.Tanggal, waktu,
            k.Pasien?.Nama ?? "", k.Pasien?.NoRm ?? "", k.Poli?.Nama ?? "", k.Dokter?.Nama, k.Penjamin, didepan, k.KodeBooking, k.JamJanji,
            opsiOutlet.Value.PortalUrl);
    }

    // POST /api/kunjungan/1/status  -> pindah status sesuai aturan dan role
    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> UbahStatus(int id, UbahStatusRequest input)
    {
        var roles = User.Claims.Where(c => c.Type == AppClaims.Role).Select(c => c.Value);
        try
        {
            await layanan.PindahStatusAsync(FacilityId, id, input.Status, roles, User.GetUserId());
            return NoContent();
        }
        catch (AturanException e)
        {
            return StatusCode(e.KodeHttp, e.Message);
        }
    }

    private static KunjunganDto KeDto(Kunjungan k, bool tanpaIdentitas) => new(
        k.Id, k.NomorAntrean, k.Tanggal, k.PasienId,
        tanpaIdentitas ? "" : k.Pasien?.Nama ?? "",
        tanpaIdentitas ? "" : k.Pasien?.NoRm ?? "",
        tanpaIdentitas ? "" : k.Pasien?.Alergi ?? "-",
        k.PoliId, k.DokterId, k.Penjamin, k.Status, k.DibuatPada.ToString("HH.mm"),
        tanpaIdentitas ? "" : k.Keluhan ?? "",
        k.JamJanji, k.MetodeBayar,
        k.Riwayat.OrderBy(r => r.Id).Select(r => new RiwayatDto(r.Status, r.Waktu.ToString("HH.mm"))).ToList(),
        k.AsalRujukan, k.NoRujukan, k.NoSep, tanpaIdentitas ? null : k.Pasien?.TanggalLahir,
        k.KodeBooking, k.ReservasiBelumDatang);
}
