using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Controllers;

public record RingkasanPenjualan(int JumlahTransaksi, int TransaksiOnline, decimal Bruto, decimal Diskon, decimal BiayaRacik, decimal Penjualan, decimal Retur, decimal Netto);
public record PenjualanHarian(DateOnly Tanggal, int Transaksi, decimal Penjualan, decimal Retur, decimal Netto);
public record PenjualanObat(string Obat, int Terjual, int Diretur, decimal Nilai);
public record PenjualanMetode(string Metode, int Transaksi, decimal Penjualan, decimal Retur, decimal Netto);
public record LaporanPenjualan(DateOnly Dari, DateOnly Sampai, RingkasanPenjualan Ringkasan, List<PenjualanHarian> PerHari, List<PenjualanObat> PerObat,
    List<PenjualanMetode> PerMetode, List<ShiftDto> Shift);

/// <summary>
/// Laporan apotek per periode (rentang tanggal): ringkasan, per hari, per obat, per metode bayar, dan riwayat shift.
/// Sumber: penjualan kasir, pesanan online yang selesai, dan retur penjualan (mengurangi). Bisa diekspor ke Excel.
/// Admin cabang ikut bisa melihat (hanya baca).
/// </summary>
[ApiController]
[Route("api/apotek/laporan")]
[Authorize(Roles = $"{Roles.Apotek},{Roles.Admin}")]
public class ApotekLaporanController(AppDbContext db) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    private async Task<(LaporanPenjualan? Laporan, string? Galat)> SusunAsync(DateOnly? dariQ, DateOnly? sampaiQ)
    {
        var sampai = sampaiQ ?? DateOnly.FromDateTime(DateTime.Now);
        var dari = dariQ ?? sampai.AddDays(-6);
        if (dari > sampai) return (null, "Tanggal awal setelah tanggal akhir.");
        if (sampai.DayNumber - dari.DayNumber > 366) return (null, "Rentang maksimal 1 tahun.");
        DateTime awal = dari.ToDateTime(TimeOnly.MinValue), akhir = sampai.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var jual = await db.PenjualanApotek.AsNoTracking().Include(p => p.Item)
            .Where(p => p.FacilityId == FacilityId && p.Waktu >= awal && p.Waktu < akhir).ToListAsync();
        var online = await db.PesananApotek.AsNoTracking().Include(p => p.Item)
            .Where(p => p.FacilityId == FacilityId && p.Status == StatusPesanan.Selesai && p.DibuatPada >= awal && p.DibuatPada < akhir).ToListAsync();
        var retur = await db.ReturPenjualan.AsNoTracking().Include(r => r.Item)
            .Where(r => r.FacilityId == FacilityId && r.Waktu >= awal && r.Waktu < akhir).ToListAsync();
        var shift = await db.ShiftKasir.AsNoTracking().Where(s => s.FacilityId == FacilityId && s.DibukaPada >= awal && s.DibukaPada < akhir)
            .OrderByDescending(s => s.Id).ToListAsync();

        var penjualan = jual.Sum(p => p.Total) + online.Sum(p => p.Total);
        var totalRetur = retur.Sum(r => r.TotalRefund);
        var ringkas = new RingkasanPenjualan(jual.Count, online.Count, jual.Sum(p => p.Subtotal > 0 ? p.Subtotal : p.Total) + online.Sum(p => p.Subtotal),
            jual.Sum(p => p.Diskon), jual.Sum(p => p.BiayaRacik), penjualan, totalRetur, penjualan - totalRetur);

        var perHari = Enumerable.Range(0, sampai.DayNumber - dari.DayNumber + 1).Select(n => dari.AddDays(n)).Select(t =>
        {
            DateTime a = t.ToDateTime(TimeOnly.MinValue), b = a.AddDays(1);
            var pj = jual.Where(p => p.Waktu >= a && p.Waktu < b).Sum(p => p.Total) + online.Where(p => p.DibuatPada >= a && p.DibuatPada < b).Sum(p => p.Total);
            var rt = retur.Where(r => r.Waktu >= a && r.Waktu < b).Sum(r => r.TotalRefund);
            return new PenjualanHarian(t, jual.Count(p => p.Waktu >= a && p.Waktu < b) + online.Count(p => p.DibuatPada >= a && p.DibuatPada < b), pj, rt, pj - rt);
        }).ToList();

        var baris = jual.SelectMany(p => p.Item.Select(i => (i.NamaObat, i.Jumlah, Nilai: i.Harga * i.Jumlah)))
            .Concat(online.SelectMany(p => p.Item.Select(i => (i.NamaObat, i.Jumlah, Nilai: i.Harga * i.Jumlah)))).ToList();
        var diretur = retur.SelectMany(r => r.Item).GroupBy(i => i.NamaObat).ToDictionary(g => g.Key, g => g.Sum(i => i.Jumlah));
        var perObat = baris.GroupBy(b => b.NamaObat).Select(g => new PenjualanObat(g.Key, g.Sum(x => x.Jumlah), diretur.GetValueOrDefault(g.Key), g.Sum(x => x.Nilai)))
            .OrderByDescending(o => o.Nilai).ToList();

        // Penjualan split (mis. TUNAI+QRIS) dipecah per baris pembayaran supaya tiap metode tercatat sesuai nominalnya.
        var idSplit = jual.Where(p => p.MetodeBayar.Contains('+')).Select(p => p.Id).ToList();
        var barisSplit = await db.BarisPembayaran.AsNoTracking().Where(b => b.FacilityId == FacilityId && b.Konteks == "APT" && idSplit.Contains(b.RefId) && !b.Batal)
            .Select(b => new { b.Metode, b.Nominal }).ToListAsync();
        var metode = jual.Where(p => !p.MetodeBayar.Contains('+')).Select(p => (Metode: p.MetodeBayar, p.Total))
            .Concat(barisSplit.Select(b => (Metode: b.Metode, Total: b.Nominal)))
            .Concat(online.Select(p => (Metode: $"Online · {p.MetodeBayar}", p.Total))).ToList();
        var perMetode = metode.GroupBy(m => m.Metode).Select(g =>
        {
            var rt = retur.Where(r => r.MetodeBayar == g.Key).Sum(r => r.TotalRefund);
            return new PenjualanMetode(g.Key, g.Count(), g.Sum(x => x.Total), rt, g.Sum(x => x.Total) - rt);
        }).OrderByDescending(m => m.Penjualan).ToList();

        return (new LaporanPenjualan(dari, sampai, ringkas, perHari, perObat, perMetode, shift.Select(s => ApotekKasirController.KeDto(s)).ToList()), null);
    }

    // GET /api/apotek/laporan/penjualan?dari=2026-11-01&sampai=2026-11-30
    [HttpGet("penjualan")]
    public async Task<ActionResult<LaporanPenjualan>> Penjualan([FromQuery] DateOnly? dari, [FromQuery] DateOnly? sampai)
    {
        var (lap, galat) = await SusunAsync(dari, sampai);
        return lap is null ? BadRequest(galat) : lap;
    }

    // GET /api/apotek/laporan/penjualan/excel?dari=...&sampai=...  -> file .xlsx (ringkasan, per hari, per obat, per metode, shift)
    [HttpGet("penjualan/excel")]
    public async Task<IActionResult> Excel([FromQuery] DateOnly? dari, [FromQuery] DateOnly? sampai)
    {
        var (lap, galat) = await SusunAsync(dari, sampai);
        if (lap is null) return BadRequest(galat);
        var nama = await db.Facility.Where(f => f.Id == FacilityId).Select(f => f.Nama).FirstAsync();
        using var wb = new XLWorkbook();

        var r = wb.AddWorksheet("Ringkasan");
        r.Cell(1, 1).Value = $"Laporan Penjualan {nama}"; r.Cell(1, 1).Style.Font.Bold = true;
        r.Cell(2, 1).Value = $"Periode {lap.Dari:dd-MM-yyyy} s.d. {lap.Sampai:dd-MM-yyyy}";
        var isi = new (string, object)[]
        {
            ("Transaksi kasir", lap.Ringkasan.JumlahTransaksi), ("Pesanan online selesai", lap.Ringkasan.TransaksiOnline), ("Bruto", lap.Ringkasan.Bruto),
            ("Diskon promo", lap.Ringkasan.Diskon), ("Jasa racik", lap.Ringkasan.BiayaRacik), ("Penjualan", lap.Ringkasan.Penjualan),
            ("Retur", lap.Ringkasan.Retur), ("Netto", lap.Ringkasan.Netto),
        };
        for (var i = 0; i < isi.Length; i++) { r.Cell(4 + i, 1).Value = isi[i].Item1; r.Cell(4 + i, 2).Value = XLCellValue.FromObject(isi[i].Item2); }

        void Tabel<T>(string judul, string[] kolom, IEnumerable<T> data, Func<T, object[]> baris)
        {
            var ws = wb.AddWorksheet(judul);
            for (var c = 0; c < kolom.Length; c++) { ws.Cell(1, c + 1).Value = kolom[c]; ws.Cell(1, c + 1).Style.Font.Bold = true; }
            var n = 2;
            foreach (var d in data) { var v = baris(d); for (var c = 0; c < v.Length; c++) ws.Cell(n, c + 1).Value = XLCellValue.FromObject(v[c]); n++; }
            ws.Columns().AdjustToContents();
        }
        Tabel("Per hari", ["Tanggal", "Transaksi", "Penjualan", "Retur", "Netto"], lap.PerHari, x => [x.Tanggal.ToString("yyyy-MM-dd"), x.Transaksi, x.Penjualan, x.Retur, x.Netto]);
        Tabel("Per obat", ["Obat", "Terjual", "Diretur", "Nilai"], lap.PerObat, x => [x.Obat, x.Terjual, x.Diretur, x.Nilai]);
        Tabel("Per metode bayar", ["Metode", "Transaksi", "Penjualan", "Retur", "Netto"], lap.PerMetode, x => [x.Metode, x.Transaksi, x.Penjualan, x.Retur, x.Netto]);
        Tabel("Shift", ["Kasir", "Dibuka", "Ditutup", "Modal", "Tunai", "QRIS", "Debit", "Retur tunai", "Kas seharusnya", "Uang fisik", "Selisih", "Catatan"], lap.Shift,
            x => [x.UserNama, x.DibukaPada.ToString("yyyy-MM-dd HH:mm"), x.DitutupPada?.ToString("yyyy-MM-dd HH:mm") ?? "masih buka", x.ModalAwal, x.TotalTunai, x.TotalQris,
                x.TotalDebit, x.ReturTunai, x.KasSeharusnya, x.UangFisik ?? 0m, x.Selisih, x.Catatan ?? ""]);
        r.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"penjualan-apotek_{lap.Dari:yyyyMMdd}-{lap.Sampai:yyyyMMdd}.xlsx");
    }
}
