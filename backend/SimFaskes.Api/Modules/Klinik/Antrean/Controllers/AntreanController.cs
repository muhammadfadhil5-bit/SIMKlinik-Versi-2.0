using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

// Semua data di sini tampil tanpa login, jadi hanya berisi nomor antrean.
// Nama pasien dan data medis tidak boleh ditambahkan ke jawaban endpoint ini.
// Jumlah  : banyaknya nomor antrean yang diambil hari ini, misalnya 5.
// SudahSampai : nomor terakhir yang sudah dipanggil (triage atau sesudahnya), misalnya A-003.
public record PapanPoli(
    int PoliId, string Nama, string? SedangDilayani, int Menunggu, List<string> Berikutnya,
    int Jumlah, string? SudahSampai, int Selesai);

public record RiwayatTiket(string Status, string Jam);

public record StatusTiket(
    string Tiket, DateOnly Tanggal, int PoliId, string NamaPoli, string Status, int Didepan, string? JamJanji, List<RiwayatTiket> Riwayat,
    string? KodeBooking = null, bool BelumKonfirmasi = false);

// Satu karakter di peta alur pelayanan 3D. Sengaja TANPA nomor tiket, nama, atau data medis.
// Kunci : pengenal acak yang tetap selama server menyala, supaya karakter bisa diikuti antar-pembaruan.
// Milik : true hanya untuk tiket yang diketik sendiri oleh pengunjung (?tiket=), supaya bisa disorot.
public record PasienPeta(string Kunci, string Status, int PoliId, bool Milik);
public record PoliPeta(int Id, string Nama);
public record PetaAntrean(List<PasienPeta> Pasien, List<PoliPeta> Poli);

[ApiController]
[Route("api/antrean")]
[AllowAnonymous]
public class AntreanController(AppDbContext db) : ControllerBase
{
    private static readonly string[] StatusMenunggu = [StatusKunjungan.Registered, StatusKunjungan.Waiting];
    private static readonly string[] StatusDilayani = [StatusKunjungan.Triage, StatusKunjungan.InConsultation];
    // Status yang menandakan nomor itu tidak (atau belum) dipanggil masuk.
    private static readonly string[] BelumDipanggil =
        [StatusKunjungan.Registered, StatusKunjungan.Waiting, StatusKunjungan.Cancelled, StatusKunjungan.NoShow];

    // Status yang tampil di peta: pasien yang sedang berada di klinik.
    // REGISTERED (janji online yang belum datang), CANCELLED, NO_SHOW, dan COMPLETED tidak ditampilkan.
    private static readonly string[] DiKlinik =
    [
        StatusKunjungan.Waiting, StatusKunjungan.Triage, StatusKunjungan.InConsultation,
        StatusKunjungan.SupportingService, StatusKunjungan.Billing,
    ];

    // Kunci rahasia acak per proses server. Kunci karakter tidak bisa ditebak balik menjadi Id kunjungan.
    private static readonly byte[] RahasiaKunci = RandomNumberGenerator.GetBytes(32);

    private static string KunciDari(int id) =>
        Convert.ToHexString(HMACSHA256.HashData(RahasiaKunci, Encoding.UTF8.GetBytes(id.ToString())))[..12].ToLowerInvariant();

    // GET /api/antrean/peta?fasilitas=KLINIK01&tiket=A-012  -> posisi pasien hari ini untuk peta alur 3D
    [HttpGet("peta")]
    public async Task<ActionResult<PetaAntrean>> Peta([FromQuery] string? fasilitas, [FromQuery] string? tiket)
    {
        var facilityId = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (facilityId is null) return NotFound("Cabang tidak ditemukan.");

        var hariIni = KunjunganService.HariIni;
        var milik = tiket?.Trim().ToUpperInvariant();
        var poli = await db.Poli.AsNoTracking()
            .Where(p => p.FacilityId == facilityId && p.Aktif)
            .OrderBy(p => p.Prefix)
            .Select(p => new PoliPeta(p.Id, p.Nama))
            .ToListAsync();
        var pasien = await db.Kunjungan.AsNoTracking()
            .Where(k => k.FacilityId == facilityId && k.Tanggal == hariIni && DiKlinik.Contains(k.Status) && !(k.KodeBooking != null && k.NomorUrut == 0))
            .OrderBy(k => k.NomorUrut)
            .Select(k => new { k.Id, k.Status, k.PoliId, k.NomorAntrean })
            .ToListAsync();

        return new PetaAntrean(
            pasien.Select(k => new PasienPeta(KunciDari(k.Id), k.Status, k.PoliId, milik != null && k.NomorAntrean == milik)).ToList(),
            poli);
    }

    // GET /api/antrean/papan?fasilitas=KLINIK02  -> ringkasan antrean hari ini per poli di satu cabang
    [HttpGet("papan")]
    public async Task<ActionResult<List<PapanPoli>>> Papan([FromQuery] string? fasilitas)
    {
        var facilityId = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (facilityId is null) return NotFound("Cabang tidak ditemukan.");

        var hariIni = KunjunganService.HariIni;
        var polis = await db.Poli.AsNoTracking()
            .Where(p => p.FacilityId == facilityId && p.Aktif)
            .OrderBy(p => p.Prefix)
            .ToListAsync();
        var kunjungan = await db.Kunjungan.AsNoTracking()
            // Reservasi online yang belum konfirmasi datang belum punya nomor, jadi tidak ikut di papan antrean.
            .Where(k => k.FacilityId == facilityId && k.Tanggal == hariIni && !(k.KodeBooking != null && k.NomorUrut == 0))
            .OrderBy(k => k.NomorUrut)
            .Select(k => new { k.PoliId, k.NomorAntrean, k.Status })
            .ToListAsync();

        return polis.Select(p =>
        {
            var milik = kunjungan.Where(k => k.PoliId == p.Id).ToList();
            var sedangDilayani = milik.LastOrDefault(k => StatusDilayani.Contains(k.Status))?.NomorAntrean;
            return new PapanPoli(p.Id, p.Nama,
                sedangDilayani,
                milik.Count(k => StatusMenunggu.Contains(k.Status)),
                milik.Where(k => k.Status == StatusKunjungan.Waiting).Take(4).Select(k => k.NomorAntrean).ToList(),
                milik.Count,
                // Yang sedang dilayani; kalau sedang kosong, nomor terakhir yang sudah dipanggil.
                sedangDilayani ?? milik.LastOrDefault(k => !BelumDipanggil.Contains(k.Status))?.NomorAntrean,
                milik.Count(k => k.Status == StatusKunjungan.Completed));
        }).ToList();
    }

    // GET /api/antrean/tiket/A-001?tanggal=2026-11-19&fasilitas=KLINIK02  -> posisi satu tiket
    // Tanpa tanggal: tiket hari ini, atau janji terdekat setelah hari ini. Tanpa fasilitas: klinik utama.
    [HttpGet("tiket/{nomor}")]
    public async Task<ActionResult<StatusTiket>> Tiket(string nomor, [FromQuery] DateOnly? tanggal, [FromQuery] string? fasilitas)
    {
        var facilityId = await FasilitasPublik.CariIdAsync(db, fasilitas);
        if (facilityId is null) return NotFound("Cabang tidak ditemukan.");

        var hariIni = KunjunganService.HariIni;
        var kode = nomor.Trim().ToUpperInvariant();

        var q = db.Kunjungan.AsNoTracking().Include(k => k.Poli).Include(k => k.Riwayat)
            .Where(k => k.FacilityId == facilityId && (k.NomorAntrean == kode || k.KodeBooking == kode));  // kode booking tetap bisa dilacak setelah dapat nomor
        q = tanggal is null ? q.Where(k => k.Tanggal >= hariIni) : q.Where(k => k.Tanggal == tanggal);

        var k = await q.OrderBy(x => x.Tanggal).FirstOrDefaultAsync();
        if (k is null) return NotFound("Tiket tidak ditemukan.");

        var didepan = StatusMenunggu.Contains(k.Status) && !k.ReservasiBelumDatang
            ? await db.Kunjungan.CountAsync(x => x.FacilityId == k.FacilityId && x.PoliId == k.PoliId && x.Tanggal == k.Tanggal
                && x.NomorUrut > 0 && x.NomorUrut < k.NomorUrut && StatusMenunggu.Contains(x.Status))
            : 0;

        return new StatusTiket(k.NomorAntrean, k.Tanggal, k.PoliId, k.Poli!.Nama, k.Status, didepan, k.JamJanji,
            k.Riwayat.OrderBy(r => r.Id).Select(r => new RiwayatTiket(r.Status, r.Waktu.ToString("HH.mm"))).ToList(),
            k.KodeBooking, k.ReservasiBelumDatang);
    }
}
