using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

// Laporan gabungan untuk owner: semua klinik dan apotek dalam satu jawaban.
// Hanya berisi angka ringkasan, tanpa nama, NIK, atau data medis pasien.

public record JumlahNama(string Nama, int Jumlah);
public record NilaiNama(string Nama, int Jumlah, decimal Nilai);
public record PoliRingkas(string Nama, int Kunjungan, decimal Pendapatan);
public record RincianPendapatan(decimal Konsultasi, decimal Lab, decimal Obat);
public record WaktuLayanan(double? RataTungguMenit, double? RataLayananMenit, int Sampel);
public record KlinikRingkas(
    int Kunjungan, int Selesai, int Batal, int MenungguSekarang, int DilayaniSekarang,
    decimal Pendapatan, decimal NilaiBpjs, RincianPendapatan Rincian, List<NilaiNama> MetodeBayar,
    List<JumlahNama> Penjamin, List<PoliRingkas> Poli, WaktuLayanan Waktu,
    /// <summary>Kedatangan pasien per hari (0 = Minggu) x jam (07.00 sampai 20.00).</summary>
    int[][] JamSibuk);
public record ApotekRingkas(
    int Pesanan, int Selesai, int DitolakBatal, decimal Pendapatan, int PerluDiproses, int StokMenipis,
    List<JumlahNama> ObatTerlaris);
public record Sebelumnya(decimal Pendapatan, int Kunjungan, int PesananSelesai);
public record CabangRingkas(
    int Id, string Kode, string Nama, string Jenis, bool Online, string Sinkron, DateTime? AktivitasTerakhir,
    KlinikRingkas? Klinik, ApotekRingkas? Apotek, Sebelumnya Sebelumnya);
public record HarianCabang(string Kode, int Kunjungan, int Pesanan, decimal Pendapatan);
public record Harian(DateOnly Tanggal, List<HarianCabang> Cabang);
/// <summary>Tingkat: "kritis" (perlu tindakan segera) atau "peringatan".</summary>
public record Peringatan(string Tingkat, string Kode, string Pesan);
public record RingkasanOwner(
    DateOnly Dari, DateOnly Sampai, DateTime DibuatPada, List<CabangRingkas> Cabang, List<Harian> Harian, List<Peringatan> Peringatan);

[ApiController]
[Route("api/owner")]
[Authorize(Roles = Roles.Owner)]
public class OwnerController(AppDbContext db) : ControllerBase
{
    public const int JamBuka = 7, JamTutup = 20;
    /// <summary>Batas stok yang dianggap menipis (sama dengan halaman petugas).</summary>
    public const int BatasStokApotek = 20, BatasStokKlinik = 50;

    private static readonly string[] Dilayani =
        [StatusKunjungan.Triage, StatusKunjungan.InConsultation, StatusKunjungan.SupportingService, StatusKunjungan.Billing];
    private static readonly string[] Batal = [StatusKunjungan.Cancelled, StatusKunjungan.NoShow];
    private static readonly string[] PesananAktif =
        [StatusPesanan.MenungguResep, StatusPesanan.Baru, StatusPesanan.Diproses, StatusPesanan.SiapDiambil, StatusPesanan.Dikirim];

    /// <summary>
    /// Ringkasan semua cabang untuk <paramref name="hari"/> hari terakhir (termasuk hari ini), dibandingkan
    /// dengan periode yang sama panjang tepat sebelumnya.
    /// Pendapatan klinik = uang yang dibayar pasien di kasir. Pendapatan apotek = pesanan online yang selesai.
    /// </summary>
    [HttpGet("ringkasan")]
    public async Task<RingkasanOwner> Ringkasan([FromQuery] int hari = 7)
    {
        hari = Math.Clamp(hari, 1, 90);
        var sampai = KunjunganService.HariIni;
        var dari = sampai.AddDays(-(hari - 1));
        var dariLalu = dari.AddDays(-hari);

        var cabang = await db.Facility.AsNoTracking()
            .Where(f => f.Aktif && (Outlet.OutletAktif.Gabungan || f.Kode == Outlet.OutletAktif.Opsi.Kode)).OrderBy(f => f.Id).ToListAsync();
        var idKlinik = (await db.Poli.Select(p => p.FacilityId).Distinct().ToListAsync()).ToHashSet();
        var idApotek = (await db.ObatApotek.Select(o => o.FacilityId).Distinct().ToListAsync()).ToHashSet();

        // ---- Klinik: kunjungan, pembayaran, dan riwayat status (dua periode sekaligus) ----
        var kunjungan = await db.Kunjungan.AsNoTracking()
            .Where(k => k.Tanggal >= dariLalu && k.Tanggal <= sampai)
            .Select(k => new { k.Id, k.FacilityId, k.Tanggal, k.Status, k.Penjamin, NamaPoli = k.Poli!.Nama })
            .ToListAsync();
        var bayar = await db.Pembayaran.AsNoTracking()
            .Where(p => p.Tanggal >= dariLalu && p.Tanggal <= sampai)
            .Select(p => new { p.KunjunganId, p.FacilityId, p.Tanggal, p.Penjamin, p.MetodeBayar, p.Konsultasi, p.Lab, p.Obat, p.TotalLayanan, p.DibayarPasien })
            .ToListAsync();
        var bayarPerKunjungan = bayar.ToDictionary(p => p.KunjunganId);
        var idKunjunganKini = kunjungan.Where(k => k.Tanggal >= dari).Select(k => k.Id).ToList();
        var riwayat = (await db.KunjunganRiwayat.AsNoTracking()
                .Where(r => idKunjunganKini.Contains(r.KunjunganId))
                .Select(r => new { r.KunjunganId, r.Status, r.Waktu }).ToListAsync())
            .GroupBy(r => r.KunjunganId).ToDictionary(g => g.Key, g => g.ToList());
        var aktivitasKlinik = await db.KunjunganRiwayat.AsNoTracking()
            .GroupBy(r => r.Kunjungan!.FacilityId)
            .Select(g => new { FacilityId = g.Key, Terakhir = g.Max(r => r.Waktu) })
            .ToDictionaryAsync(x => x.FacilityId, x => x.Terakhir);

        // ---- Apotek ----
        var mulaiLalu = dariLalu.ToDateTime(TimeOnly.MinValue);
        var mulai = dari.ToDateTime(TimeOnly.MinValue);
        var akhir = sampai.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var pesanan = await db.PesananApotek.AsNoTracking()
            .Where(p => p.DibuatPada >= mulaiLalu && p.DibuatPada < akhir)
            .Select(p => new { p.Id, p.FacilityId, Tanggal = p.DibuatPada.Date, p.Status, p.Total })
            .ToListAsync();
        var idSelesai = pesanan.Where(p => p.Status == StatusPesanan.Selesai && p.Tanggal >= mulai).Select(p => p.Id).ToList();
        var itemTerjual = await db.PesananApotekItem.AsNoTracking()
            .Where(i => idSelesai.Contains(i.PesananId))
            .Select(i => new { i.Pesanan!.FacilityId, i.NamaObat, i.Jumlah })
            .ToListAsync();
        var pesananAktif = await db.PesananApotek.AsNoTracking()
            .Where(p => PesananAktif.Contains(p.Status))
            .Select(p => new { p.FacilityId, p.Status, p.DibuatPada })
            .ToListAsync();
        var obatApotek = await db.ObatApotek.AsNoTracking().Where(o => o.Aktif)
            .Select(o => new { o.FacilityId, o.Nama, o.Stok }).ToListAsync();
        var obatKlinik = await db.ObatKlinik.AsNoTracking().Where(o => o.Aktif)
            .Select(o => new { o.FacilityId, o.Nama, o.Stok, o.Kedaluwarsa }).ToListAsync();
        var aktivitasApotek = await db.PesananApotekRiwayat.AsNoTracking()
            .GroupBy(r => r.Pesanan!.FacilityId)
            .Select(g => new { FacilityId = g.Key, Terakhir = g.Max(r => r.Waktu) })
            .ToDictionaryAsync(x => x.FacilityId, x => x.Terakhir);

        var peringatan = new List<Peringatan>();
        var bulanIni = DateTime.Today.ToString("yyyy-MM");
        var tigaBulan = DateTime.Today.AddMonths(3).ToString("yyyy-MM");

        var hasil = cabang.Select(f =>
        {
            KlinikRingkas? k = null;
            ApotekRingkas? a = null;
            var lalu = new Sebelumnya(0, 0, 0);
            if (idKlinik.Contains(f.Id))
            {
                var milik = kunjungan.Where(x => x.FacilityId == f.Id && x.Tanggal >= dari).ToList();
                var bayarKini = bayar.Where(p => p.FacilityId == f.Id && p.Tanggal >= dari).ToList();
                var hariIni = milik.Where(x => x.Tanggal == sampai).ToList();

                // Waktu tunggu = datang (WAITING) sampai dipanggil perawat (TRIAGE).
                // Lama layanan = datang sampai selesai (COMPLETED).
                double? Menit(int id, string dariStatus, string keStatus)
                {
                    if (!riwayat.TryGetValue(id, out var r)) return null;
                    var t1 = r.Where(x => x.Status == dariStatus).Select(x => (DateTime?)x.Waktu).Min();
                    var t2 = r.Where(x => x.Status == keStatus).Select(x => (DateTime?)x.Waktu).Min();
                    return t1 is null || t2 is null || t2 < t1 ? null : (t2.Value - t1.Value).TotalMinutes;
                }
                var tunggu = milik.Select(x => Menit(x.Id, StatusKunjungan.Waiting, StatusKunjungan.Triage)).OfType<double>().ToList();
                var layanan = milik.Select(x => Menit(x.Id, StatusKunjungan.Waiting, StatusKunjungan.Completed)).OfType<double>().ToList();

                var jamSibuk = Enumerable.Range(0, 7).Select(_ => new int[JamTutup - JamBuka + 1]).ToArray();
                foreach (var x in milik)
                {
                    if (!riwayat.TryGetValue(x.Id, out var r)) continue;
                    var datang = r.Where(z => z.Status == StatusKunjungan.Waiting).Select(z => (DateTime?)z.Waktu).Min();
                    if (datang is { } w && w.Hour >= JamBuka && w.Hour <= JamTutup) jamSibuk[(int)w.DayOfWeek][w.Hour - JamBuka]++;
                }

                k = new KlinikRingkas(
                    milik.Count,
                    milik.Count(x => x.Status == StatusKunjungan.Completed),
                    milik.Count(x => Batal.Contains(x.Status)),
                    hariIni.Count(x => x.Status == StatusKunjungan.Waiting),
                    hariIni.Count(x => Dilayani.Contains(x.Status)),
                    bayarKini.Sum(p => p.DibayarPasien),
                    bayarKini.Where(p => p.Penjamin == PelayananService.PenjaminBpjs).Sum(p => p.TotalLayanan),
                    new RincianPendapatan(
                        bayarKini.Where(p => p.DibayarPasien > 0).Sum(p => p.Konsultasi),
                        bayarKini.Where(p => p.DibayarPasien > 0).Sum(p => p.Lab),
                        bayarKini.Where(p => p.DibayarPasien > 0).Sum(p => p.Obat)),
                    bayarKini.GroupBy(p => p.MetodeBayar).Select(g => new NilaiNama(g.Key, g.Count(), g.Sum(p => p.DibayarPasien)))
                        .OrderByDescending(x => x.Jumlah).ToList(),
                    milik.GroupBy(x => x.Penjamin).Select(g => new JumlahNama(g.Key, g.Count())).OrderByDescending(x => x.Jumlah).ToList(),
                    milik.GroupBy(x => x.NamaPoli)
                        .Select(g => new PoliRingkas(g.Key, g.Count(), g.Sum(x => bayarPerKunjungan.TryGetValue(x.Id, out var p) ? p.DibayarPasien : 0)))
                        .OrderByDescending(x => x.Kunjungan).ToList(),
                    new WaktuLayanan(tunggu.Count > 0 ? Math.Round(tunggu.Average(), 1) : null,
                        layanan.Count > 0 ? Math.Round(layanan.Average(), 1) : null, tunggu.Count),
                    jamSibuk);

                lalu = new Sebelumnya(
                    bayar.Where(p => p.FacilityId == f.Id && p.Tanggal < dari).Sum(p => p.DibayarPasien),
                    kunjungan.Count(x => x.FacilityId == f.Id && x.Tanggal < dari), 0);

                // ---- Peringatan klinik ----
                if (k.MenungguSekarang >= 10)
                    peringatan.Add(new("peringatan", f.Kode, $"{k.MenungguSekarang} pasien sedang menunggu dipanggil."));
                foreach (var o in obatKlinik.Where(o => o.FacilityId == f.Id))
                {
                    if (o.Stok == 0) peringatan.Add(new("kritis", f.Kode, $"Stok farmasi {o.Nama} habis."));
                    else if (o.Stok < BatasStokKlinik) peringatan.Add(new("peringatan", f.Kode, $"Stok farmasi {o.Nama} tinggal {o.Stok}."));
                    if (o.Kedaluwarsa is { } exp && string.CompareOrdinal(exp, bulanIni) < 0)
                        peringatan.Add(new("kritis", f.Kode, $"{o.Nama} sudah kedaluwarsa ({exp})."));
                    else if (o.Kedaluwarsa is { } exp2 && string.CompareOrdinal(exp2, tigaBulan) <= 0)
                        peringatan.Add(new("peringatan", f.Kode, $"{o.Nama} kedaluwarsa {exp2}."));
                }
            }
            if (idApotek.Contains(f.Id))
            {
                var milik = pesanan.Where(x => x.FacilityId == f.Id && x.Tanggal >= mulai).ToList();
                var stok = obatApotek.Where(o => o.FacilityId == f.Id).ToList();
                var aktif = pesananAktif.Where(p => p.FacilityId == f.Id).ToList();
                a = new ApotekRingkas(
                    milik.Count,
                    milik.Count(x => x.Status == StatusPesanan.Selesai),
                    milik.Count(x => StatusPesanan.KembalikanStok.Contains(x.Status)),
                    milik.Where(x => x.Status == StatusPesanan.Selesai).Sum(x => x.Total),
                    aktif.Count,
                    stok.Count(o => o.Stok < BatasStokApotek),
                    itemTerjual.Where(x => x.FacilityId == f.Id)
                        .GroupBy(x => x.NamaObat).Select(g => new JumlahNama(g.Key, g.Sum(x => x.Jumlah)))
                        .OrderByDescending(x => x.Jumlah).Take(5).ToList());
                var milikLalu = pesanan.Where(x => x.FacilityId == f.Id && x.Tanggal < mulai && x.Status == StatusPesanan.Selesai).ToList();
                lalu = lalu with { Pendapatan = lalu.Pendapatan + milikLalu.Sum(x => x.Total), PesananSelesai = milikLalu.Count };

                // ---- Peringatan apotek ----
                foreach (var o in stok.Where(o => o.Stok < BatasStokApotek))
                    peringatan.Add(new(o.Stok == 0 ? "kritis" : "peringatan", f.Kode,
                        o.Stok == 0 ? $"Stok {o.Nama} habis." : $"Stok {o.Nama} tinggal {o.Stok}."));
                var resepLama = aktif.Count(p => p.Status == StatusPesanan.MenungguResep && p.DibuatPada < DateTime.Now.AddMinutes(-30));
                if (resepLama > 0)
                    peringatan.Add(new("peringatan", f.Kode, $"{resepLama} pesanan menunggu pemeriksaan resep lebih dari 30 menit."));
            }
            var terakhir = new[] { aktivitasKlinik.GetValueOrDefault(f.Id), aktivitasApotek.GetValueOrDefault(f.Id) }
                .Where(t => t != default).DefaultIfEmpty().Max();
            // Saat ini semua cabang memakai satu server, jadi selalu terhubung. Status offline dan sinkronisasi
            // dari server lokal cabang akan diisi saat fitur sinkronisasi dibuat (Rencana Pengerjaan fase 4).
            return new CabangRingkas(f.Id, f.Kode, f.Nama, a is not null && k is null ? "apotek" : "klinik",
                true, "langsung", terakhir == default ? null : terakhir, k, a, lalu);
        }).ToList();

        var harian = Enumerable.Range(0, hari).Select(i =>
        {
            var tgl = dari.AddDays(i);
            var waktu = tgl.ToDateTime(TimeOnly.MinValue);
            return new Harian(tgl, hasil.Select(c => new HarianCabang(
                c.Kode,
                kunjungan.Count(x => x.FacilityId == c.Id && x.Tanggal == tgl),
                pesanan.Count(x => x.FacilityId == c.Id && x.Tanggal == waktu),
                bayar.Where(p => p.FacilityId == c.Id && p.Tanggal == tgl).Sum(p => p.DibayarPasien)
                + pesanan.Where(x => x.FacilityId == c.Id && x.Tanggal == waktu && x.Status == StatusPesanan.Selesai).Sum(x => x.Total)
            )).ToList());
        }).ToList();

        return new RingkasanOwner(dari, sampai, DateTime.Now, hasil, harian,
            peringatan.OrderBy(p => p.Tingkat == "kritis" ? 0 : 1).ToList());
    }

    /// <summary>
    /// Laporan Excel (.xlsx) untuk rentang yang sama: ringkasan per cabang, harian, pembayaran klinik per kunjungan,
    /// dan pesanan apotek. Tanpa nama, NIK, atau nomor HP pasien/pembeli.
    /// </summary>
    [HttpGet("ekspor")]
    public async Task<IActionResult> Ekspor([FromQuery] int hari = 7)
    {
        var r = await Ringkasan(hari);
        var nama = r.Cabang.ToDictionary(c => c.Id, c => c.Nama);
        var kode = r.Cabang.ToDictionary(c => c.Kode, c => c.Nama);
        using var wb = new XLWorkbook();
        const string Rupiah = "\"Rp\"#,##0";

        static void Kepala(IXLWorksheet ws, params string[] judul)
        {
            for (var i = 0; i < judul.Length; i++) ws.Cell(1, i + 1).Value = judul[i];
            var baris = ws.Row(1);
            baris.Style.Font.Bold = true;
            baris.Style.Fill.BackgroundColor = XLColor.FromHtml("#E4E9F0");
            ws.SheetView.FreezeRows(1);
        }

        // ---- Ringkasan ----
        var ws = wb.Worksheets.Add("Ringkasan");
        ws.Cell(1, 1).Value = $"Laporan SimFaskes {r.Dari:dd-MM-yyyy} s.d. {r.Sampai:dd-MM-yyyy}";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"Dibuat {r.DibuatPada:dd-MM-yyyy HH:mm}";
        var judul = new[] { "Cabang", "Jenis", "Kunjungan / Pesanan", "Selesai", "Pendapatan", "Periode sebelumnya", "Konsultasi", "Lab", "Obat", "Nilai layanan BPJS", "Rata-rata tunggu (menit)" };
        for (var i = 0; i < judul.Length; i++) ws.Cell(4, i + 1).Value = judul[i];
        ws.Row(4).Style.Font.Bold = true;
        ws.Row(4).Style.Fill.BackgroundColor = XLColor.FromHtml("#E4E9F0");
        var b = 5;
        foreach (var c in r.Cabang)
        {
            ws.Cell(b, 1).Value = c.Nama;
            ws.Cell(b, 2).Value = c.Jenis;
            ws.Cell(b, 3).Value = c.Klinik?.Kunjungan ?? c.Apotek?.Pesanan ?? 0;
            ws.Cell(b, 4).Value = c.Klinik?.Selesai ?? c.Apotek?.Selesai ?? 0;
            ws.Cell(b, 5).Value = c.Klinik?.Pendapatan ?? c.Apotek?.Pendapatan ?? 0;
            ws.Cell(b, 6).Value = c.Sebelumnya.Pendapatan;
            ws.Cell(b, 7).Value = c.Klinik?.Rincian.Konsultasi ?? 0;
            ws.Cell(b, 8).Value = c.Klinik?.Rincian.Lab ?? 0;
            ws.Cell(b, 9).Value = c.Klinik?.Rincian.Obat ?? 0;
            ws.Cell(b, 10).Value = c.Klinik?.NilaiBpjs ?? 0;
            if (c.Klinik?.Waktu.RataTungguMenit is double t) ws.Cell(b, 11).Value = t;
            b++;
        }
        ws.Cell(b, 1).Value = "Total";
        ws.Cell(b, 5).FormulaA1 = $"SUM(E5:E{b - 1})";
        ws.Cell(b, 6).FormulaA1 = $"SUM(F5:F{b - 1})";
        ws.Row(b).Style.Font.Bold = true;
        ws.Range(5, 5, b, 10).Style.NumberFormat.Format = Rupiah;
        ws.Cell(b + 2, 1).Value = "Pendapatan klinik = uang yang dibayar pasien di kasir. Pendapatan apotek = pesanan online yang selesai.";
        ws.Columns().AdjustToContents();

        // ---- Harian ----
        ws = wb.Worksheets.Add("Harian");
        Kepala(ws, ["Tanggal", .. r.Cabang.SelectMany(c => new[] { $"{c.Nama} - transaksi", $"{c.Nama} - pendapatan" })]);
        b = 2;
        foreach (var h in r.Harian)
        {
            ws.Cell(b, 1).Value = h.Tanggal.ToDateTime(TimeOnly.MinValue);
            ws.Cell(b, 1).Style.DateFormat.Format = "dd-mm-yyyy";
            var kol = 2;
            foreach (var c in h.Cabang)
            {
                ws.Cell(b, kol++).Value = c.Kunjungan + c.Pesanan;
                ws.Cell(b, kol).Value = c.Pendapatan;
                ws.Cell(b, kol++).Style.NumberFormat.Format = Rupiah;
            }
            b++;
        }
        ws.Columns().AdjustToContents();

        // ---- Pembayaran klinik ----
        ws = wb.Worksheets.Add("Pembayaran klinik");
        Kepala(ws, "Tanggal", "Cabang", "Tiket", "Poli", "Penjamin", "Metode bayar", "Konsultasi", "Lab", "Obat", "Total layanan", "Dibayar pasien");
        var daftarBayar = await db.Pembayaran.AsNoTracking()
            .Where(p => p.Tanggal >= r.Dari && p.Tanggal <= r.Sampai)
            .OrderBy(p => p.Tanggal).ThenBy(p => p.FacilityId).ThenBy(p => p.Kunjungan!.NomorAntrean)
            .Select(p => new { p.Tanggal, p.FacilityId, p.Kunjungan!.NomorAntrean, Poli = p.Kunjungan.Poli!.Nama, p.Penjamin, p.MetodeBayar,
                p.Konsultasi, p.Lab, p.Obat, p.TotalLayanan, p.DibayarPasien })
            .ToListAsync();
        b = 2;
        foreach (var p in daftarBayar)
        {
            ws.Cell(b, 1).Value = p.Tanggal.ToDateTime(TimeOnly.MinValue);
            ws.Cell(b, 1).Style.DateFormat.Format = "dd-mm-yyyy";
            ws.Cell(b, 2).Value = nama.GetValueOrDefault(p.FacilityId, "");
            ws.Cell(b, 3).Value = p.NomorAntrean;
            ws.Cell(b, 4).Value = p.Poli;
            ws.Cell(b, 5).Value = p.Penjamin;
            ws.Cell(b, 6).Value = p.MetodeBayar;
            ws.Cell(b, 7).Value = p.Konsultasi;
            ws.Cell(b, 8).Value = p.Lab;
            ws.Cell(b, 9).Value = p.Obat;
            ws.Cell(b, 10).Value = p.TotalLayanan;
            ws.Cell(b, 11).Value = p.DibayarPasien;
            b++;
        }
        if (b > 2) ws.Range(2, 7, b - 1, 11).Style.NumberFormat.Format = Rupiah;
        ws.Columns().AdjustToContents();

        // ---- Pesanan apotek ----
        ws = wb.Worksheets.Add("Pesanan apotek");
        Kepala(ws, "Tanggal", "Cabang", "Kode pesanan", "Cara terima", "Cara bayar", "Status", "Total");
        var mulai = r.Dari.ToDateTime(TimeOnly.MinValue);
        var akhir = r.Sampai.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var daftarPesanan = await db.PesananApotek.AsNoTracking()
            .Where(p => p.DibuatPada >= mulai && p.DibuatPada < akhir).OrderBy(p => p.DibuatPada)
            .Select(p => new { p.DibuatPada, p.FacilityId, p.Kode, p.Metode, p.MetodeBayar, p.Status, p.Total }).ToListAsync();
        b = 2;
        foreach (var p in daftarPesanan)
        {
            ws.Cell(b, 1).Value = p.DibuatPada;
            ws.Cell(b, 1).Style.DateFormat.Format = "dd-mm-yyyy hh:mm";
            ws.Cell(b, 2).Value = nama.GetValueOrDefault(p.FacilityId, "");
            ws.Cell(b, 3).Value = p.Kode;
            ws.Cell(b, 4).Value = p.Metode == MetodePesanan.Antar ? "Dijemput ojol" : "Ambil sendiri";
            ws.Cell(b, 5).Value = p.MetodeBayar;
            ws.Cell(b, 6).Value = p.Status;
            ws.Cell(b, 7).Value = p.Total;
            ws.Cell(b, 7).Style.NumberFormat.Format = Rupiah;
            b++;
        }
        ws.Columns().AdjustToContents();

        using var aliran = new MemoryStream();
        wb.SaveAs(aliran);
        var berkas = $"Laporan-SimFaskes-{r.Dari:yyyyMMdd}-{r.Sampai:yyyyMMdd}.xlsx";
        return File(aliran.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", berkas);
    }
}
