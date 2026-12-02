using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record RingkasanLaporan(int KunjunganRawatJalan, int Selesai, int Batal, int TidakDatang, int Online, int Loket, int PasienBaru,
    int Igd, int RawatInapMasuk);
public record PendapatanLaporan(decimal Konsultasi, decimal Tindakan, decimal Lab, decimal Obat, decimal RawatJalan,
    decimal Igd, decimal RawatInap, decimal TotalLayanan, decimal UangDiterima, decimal DitanggungBpjs);
public record HarianLaporan(DateOnly Tanggal, int Kunjungan, int Igd, decimal UangDiterima);
public record JumlahLabel(string Label, int Jumlah);
public record DiagnosisLaporan(string Kode, int Jumlah);
public record DokterLaporan(string Dokter, string Poli, int Pasien, int Selesai, decimal NilaiLayanan, double? RataMenitTunggu, double? RataMenitPeriksa);
public record PoliLaporan(string Poli, int Kunjungan, int Selesai, decimal NilaiLayanan);
public record BpjsLaporan(int KunjunganRawatJalan, int Igd, int RawatInap, decimal NilaiLayanan, int RujukanKeluar);
/// <summary>Satu baris laporan penyakit (format LB1 sederhana): kasus per kelompok umur dan jenis kelamin.</summary>
public record PenyakitLaporan(string Kode, Dictionary<string, int> Laki, Dictionary<string, int> Perempuan, int Total);
public record LaporanKlinik(DateOnly Dari, DateOnly Sampai, RingkasanLaporan Ringkasan, PendapatanLaporan Pendapatan, List<HarianLaporan> Harian,
    List<JumlahLabel> PerPenjamin, List<DiagnosisLaporan> Diagnosis, List<DokterLaporan> PerDokter, List<PoliLaporan> PerPoli,
    BpjsLaporan Bpjs, List<string> KelompokUmur, List<PenyakitLaporan> Penyakit);

/// <summary>
/// Laporan kepala klinik per periode: kunjungan, pendapatan, diagnosis terbanyak, kinerja dokter dan poli,
/// rekap BPJS, dan laporan penyakit format sederhana untuk dinas kesehatan. Hanya data klinik ini (server lokal).
/// </summary>
[ApiController]
[Route("api/laporan")]
[Authorize(Roles = $"{Roles.KepalaKlinik},{Roles.Admin}")]
public partial class LaporanController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private static readonly string[] KelompokUmur = ["<1", "1-4", "5-14", "15-44", "45-64", "65+"];

    [GeneratedRegex(@"^[A-Z]\d{2}(\.\d{1,2})?")]
    private static partial Regex PolaIcd();

    /// <summary>Kode ICD-10 dari isian diagnosis, mis. "J06.9 · ISPA" -> "J06.9". Teks bebas tanpa kode -> null.</summary>
    private static string? KodeIcd(string? teks) =>
        string.IsNullOrWhiteSpace(teks) ? null : PolaIcd().Match(teks.Trim().ToUpperInvariant()) is { Success: true } m ? m.Value : null;

    private static string Kelompok(DateOnly lahir, DateOnly pada)
    {
        var umur = pada.Year - lahir.Year - (pada < lahir.AddYears(pada.Year - lahir.Year) ? 1 : 0);
        return umur < 1 ? "<1" : umur <= 4 ? "1-4" : umur <= 14 ? "5-14" : umur <= 44 ? "15-44" : umur <= 64 ? "45-64" : "65+";
    }

    // GET /api/laporan/klinik?dari=2026-11-01&sampai=2026-11-30
    [HttpGet("klinik")]
    public async Task<ActionResult<LaporanKlinik>> Klinik([FromQuery] DateOnly? dari, [FromQuery] DateOnly? sampai)
    {
        var akhir = sampai ?? KunjunganService.HariIni;
        var awal = dari ?? new DateOnly(akhir.Year, akhir.Month, 1);
        if (awal > akhir) return BadRequest("Tanggal awal harus sebelum tanggal akhir.");
        if (akhir.DayNumber - awal.DayNumber > 366) return BadRequest("Periode laporan maksimal satu tahun.");
        var mulai = awal.ToDateTime(TimeOnly.MinValue);
        var selesai = akhir.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // ---- Rawat jalan ----
        var kunjungan = await db.Kunjungan.AsNoTracking().Include(k => k.Pasien).Include(k => k.Poli).Include(k => k.Dokter).Include(k => k.Riwayat)
            .Where(k => k.FacilityId == FacilityId && k.Tanggal >= awal && k.Tanggal <= akhir).ToListAsync();
        var idKunjungan = kunjungan.Select(k => k.Id).ToList();
        var bayar = await db.Pembayaran.AsNoTracking().Where(p => p.FacilityId == FacilityId && p.Tanggal >= awal && p.Tanggal <= akhir).ToListAsync();
        var bayarPer = bayar.ToDictionary(p => p.KunjunganId);
        var detail = (await db.KunjunganDetail.AsNoTracking().Where(d => idKunjungan.Contains(d.KunjunganId)).Select(d => new { d.KunjunganId, d.Data }).ToListAsync())
            .ToDictionary(d => d.KunjunganId, d => JsonNode.Parse(d.Data) as JsonObject ?? new JsonObject());
        // Booking online yang tidak datang tidak dihitung sebagai kunjungan.
        var hadir = kunjungan.Where(k => !(k.KodeBooking != null && k.NomorUrut == 0)).ToList();

        // ---- IGD dan rawat inap ----
        var igd = await db.KunjunganIgd.AsNoTracking().Include(i => i.Pasien)
            .Where(i => i.FacilityId == FacilityId && i.Tanggal >= awal && i.Tanggal <= akhir).ToListAsync();
        var igdLunas = await db.KunjunganIgd.AsNoTracking()
            .Where(i => i.FacilityId == FacilityId && i.Status == StatusIgd.Selesai && i.DibayarPada >= mulai && i.DibayarPada < selesai)
            .Select(i => new { i.Biaya, i.BiayaObat, i.DibayarPasien, i.Penjamin, Tanggal = DateOnly.FromDateTime(i.DibayarPada!.Value) }).ToListAsync();
        var riMasuk = await db.RawatInap.AsNoTracking().Where(r => r.FacilityId == FacilityId && r.Masuk >= mulai && r.Masuk < selesai)
            .Select(r => new { r.Penjamin }).ToListAsync();
        var riLunas = await db.RawatInap.AsNoTracking()
            .Where(r => r.FacilityId == FacilityId && r.Status == StatusInap.Pulang && r.Keluar >= mulai && r.Keluar < selesai)
            .Select(r => new { r.Total, r.DibayarPasien, r.Penjamin, Tanggal = DateOnly.FromDateTime(r.Keluar!.Value) }).ToListAsync();

        var pasienBaru = await db.Pasien.CountAsync(p => p.FacilityId == FacilityId && p.DigabungKePasienId == null && p.DibuatPada >= mulai && p.DibuatPada < selesai);
        var ringkasan = new RingkasanLaporan(hadir.Count,
            hadir.Count(k => k.Status == StatusKunjungan.Completed), hadir.Count(k => k.Status == StatusKunjungan.Cancelled),
            hadir.Count(k => k.Status == StatusKunjungan.NoShow), hadir.Count(k => k.JamJanji != null), hadir.Count(k => k.JamJanji == null),
            pasienBaru, igd.Count, riMasuk.Count);

        const string bpjs = PelayananService.PenjaminBpjs;
        decimal rjTotal = bayar.Sum(p => p.TotalLayanan), igdTotal = igdLunas.Sum(i => i.Biaya + i.BiayaObat), riTotal = riLunas.Sum(r => r.Total);
        var uang = bayar.Sum(p => p.DibayarPasien) + igdLunas.Sum(i => i.DibayarPasien) + riLunas.Sum(r => r.DibayarPasien);
        var pendapatan = new PendapatanLaporan(bayar.Sum(p => p.Konsultasi), bayar.Sum(p => p.Tindakan), bayar.Sum(p => p.Lab), bayar.Sum(p => p.Obat),
            rjTotal, igdTotal, riTotal, rjTotal + igdTotal + riTotal, uang,
            bayar.Where(p => p.Penjamin == bpjs).Sum(p => p.TotalLayanan) + igdLunas.Where(i => i.Penjamin == bpjs).Sum(i => i.Biaya + i.BiayaObat)
                + riLunas.Where(r => r.Penjamin == bpjs).Sum(r => r.Total));

        var harian = Enumerable.Range(0, akhir.DayNumber - awal.DayNumber + 1).Select(n => awal.AddDays(n)).Select(t => new HarianLaporan(t,
            hadir.Count(k => k.Tanggal == t), igd.Count(i => i.Tanggal == t),
            bayar.Where(p => p.Tanggal == t).Sum(p => p.DibayarPasien) + igdLunas.Where(i => i.Tanggal == t).Sum(i => i.DibayarPasien)
                + riLunas.Where(r => r.Tanggal == t).Sum(r => r.DibayarPasien))).ToList();

        var perPenjamin = hadir.GroupBy(k => k.Penjamin).Select(g => new JumlahLabel(g.Key, g.Count())).OrderByDescending(x => x.Jumlah).ToList();

        // ---- Diagnosis: diagnosis utama rawat jalan + diagnosis kerja IGD ----
        var kasus = new List<(string Kode, Pasien? Pasien, DateOnly Tanggal)>();
        foreach (var k in hadir)
            if (detail.TryGetValue(k.Id, out var d) && KodeIcd(d["diagnosis"]?.ToString()) is { } kode) kasus.Add((kode, k.Pasien, k.Tanggal));
        foreach (var i in igd)
            if (KodeIcd(i.DiagnosisKerja) is { } kode) kasus.Add((kode, i.Pasien, i.Tanggal));
        var diagnosis = kasus.GroupBy(x => x.Kode).Select(g => new DiagnosisLaporan(g.Key, g.Count())).OrderByDescending(x => x.Jumlah).Take(10).ToList();

        // Laporan penyakit (LB1 sederhana): kasus per kode, jenis kelamin, kelompok umur.
        var penyakit = kasus.GroupBy(x => x.Kode).Select(g =>
        {
            Dictionary<string, int> Hitung(string jk) => KelompokUmur.ToDictionary(ku => ku,
                ku => g.Count(x => x.Pasien?.JenisKelamin == jk && x.Pasien is { } p && Kelompok(p.TanggalLahir, x.Tanggal) == ku));
            return new PenyakitLaporan(g.Key, Hitung("L"), Hitung("P"), g.Count());
        }).OrderByDescending(x => x.Total).ToList();

        // ---- Kinerja dokter dan poli ----
        static DateTime? Saat(Kunjungan k, string status) => k.Riwayat.Where(r => r.Status == status).Select(r => (DateTime?)r.Waktu).Min();
        static double? RataMenit(IEnumerable<(DateTime? A, DateTime? B)> pasangan)
        {
            var menit = pasangan.Where(p => p.A != null && p.B != null && p.B > p.A).Select(p => (p.B!.Value - p.A!.Value).TotalMinutes).ToList();
            return menit.Count == 0 ? null : Math.Round(menit.Average(), 1);
        }
        decimal Nilai(IEnumerable<Kunjungan> ks) => ks.Sum(k => bayarPer.TryGetValue(k.Id, out var p) ? p.TotalLayanan : 0);
        var perDokter = hadir.GroupBy(k => k.DokterId).Select(g => new DokterLaporan(g.First().Dokter?.Nama ?? "-", g.First().Poli?.Nama ?? "-",
                g.Count(), g.Count(k => k.Status == StatusKunjungan.Completed), Nilai(g),
                // Tunggu: dari hadir (menunggu) sampai mulai diperiksa dokter. Periksa: dari mulai diperiksa sampai ke kasir.
                RataMenit(g.Select(k => (Saat(k, StatusKunjungan.Waiting), Saat(k, StatusKunjungan.InConsultation)))),
                RataMenit(g.Select(k => (Saat(k, StatusKunjungan.InConsultation), Saat(k, StatusKunjungan.Billing))))))
            .OrderByDescending(x => x.Pasien).ToList();
        var perPoli = hadir.GroupBy(k => k.PoliId).Select(g => new PoliLaporan(g.First().Poli?.Nama ?? "-", g.Count(),
            g.Count(k => k.Status == StatusKunjungan.Completed), Nilai(g))).OrderByDescending(x => x.Kunjungan).ToList();

        // ---- BPJS ----
        // Rujukan keluar: alur baru (tabel rujukan, yang tidak dibatalkan) + surat rujukan lama di detail kunjungan.
        var idHadir = hadir.Select(k => k.Id).ToList();
        var kunjunganDirujuk = (await db.Rujukan.Where(r => idHadir.Contains(r.KunjunganId) && r.Status != StatusRujukan.Dibatalkan).Select(r => r.KunjunganId).ToListAsync()).ToHashSet();
        var rujukan = hadir.Count(k => k.Penjamin == bpjs && (kunjunganDirujuk.Contains(k.Id) || detail.TryGetValue(k.Id, out var d) && d["surat"]?["rujukan"] is JsonObject));
        var rekapBpjs = new BpjsLaporan(hadir.Count(k => k.Penjamin == bpjs), igd.Count(i => i.Penjamin == bpjs), riMasuk.Count(r => r.Penjamin == bpjs),
            pendapatan.DitanggungBpjs, rujukan);

        return new LaporanKlinik(awal, akhir, ringkasan, pendapatan, harian, perPenjamin, diagnosis, perDokter, perPoli, rekapBpjs,
            [.. KelompokUmur], penyakit);
    }
}
