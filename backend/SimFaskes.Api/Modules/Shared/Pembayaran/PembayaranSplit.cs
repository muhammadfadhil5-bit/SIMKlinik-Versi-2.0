using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

/// <summary>Satu baris input pembayaran dari kasir: metode, jumlah (untuk tunai = uang yang diserahkan), nomor referensi (wajib non-tunai).</summary>
public record BarisBayarInput(string Metode, decimal Jumlah, string? NoReferensi);

/// <summary>Metode bayar dari master: kode (disimpan) dan label (tampil).</summary>
public record MetodeBayarDto(string Kode, string Label, bool Tunai);

/// <summary>Hasil validasi split payment: baris yang disimpan, kembalian (hanya dari tunai), dan label metode gabungan.</summary>
public record HasilSplit(List<BarisPembayaran> Baris, decimal Kembalian, decimal UangDiterima, string Label);

/// <summary>
/// Split payment kasir klinik & apotek. Aturan (ditegakkan di server):
/// - Total semua baris harus melunasi tagihan; kurang → ditolak (tidak bisa disimpan sebagai lunas).
/// - Nominal non-tunai tidak boleh melebihi sisa tagihan (non-tunai tidak boleh "kembalian").
/// - Kembalian hanya dari bagian tunai: tunai yang diserahkan − sisa setelah non-tunai.
/// - Nomor referensi wajib untuk non-tunai.
/// </summary>
public static class PembayaranSplit
{
    public const string Tunai = "TUNAI";
    public const string JenisKiriman = "Rincian Pembayaran";
    public const string JenisKirimanBatal = "Rincian Pembayaran Batal";

    /// <summary>Master metode bayar cabang (sama untuk kasir klinik & apotek).</summary>
    public static readonly MetodeBayarDto[] Master =
    [
        new(Tunai, "Tunai", true), new("QRIS", "QRIS", false), new("DEBIT", "Kartu debit", false),
        new("KREDIT", "Kartu kredit", false), new("TRANSFER", "Transfer bank / VA", false),
    ];

    public static string Label(string kode) => Master.FirstOrDefault(m => m.Kode == kode)?.Label ?? kode;

    /// <summary>Kode metode dari teks lama/bebas ("Tunai", "QRIS (simulasi)", "Debit", "Transfer"); null bila tidak dikenal.</summary>
    public static string? Kode(string? teks)
    {
        var t = (teks ?? "").Trim().ToUpperInvariant();
        if (t.Length == 0) return null;
        if (Master.Any(m => m.Kode == t)) return t;
        if (t.StartsWith("TUNAI")) return Tunai;
        if (t.Contains("QRIS")) return "QRIS";
        if (t.Contains("KREDIT")) return "KREDIT";
        if (t.Contains("DEBIT") || t.Contains("EDC")) return "DEBIT";
        if (t.Contains("TRANSFER") || t.Contains("VA") || t.Contains("VIRTUAL")) return "TRANSFER";
        return null;
    }

    /// <summary>Validasi & hitung baris split untuk tagihan sebesar total. Melempar AturanException(400) bila tidak memenuhi aturan.</summary>
    public static HasilSplit Hitung(decimal total, IReadOnlyList<BarisBayarInput> input)
    {
        if (total <= 0) return new HasilSplit([], 0, 0, "-");
        if (input.Count == 0) throw new AturanException(400, "Isi minimal satu baris pembayaran.");
        if (input.Count > 10) throw new AturanException(400, "Maksimal 10 baris pembayaran.");
        var baris = new List<(string Kode, decimal Jumlah, string? Ref)>();
        foreach (var b in input)
        {
            var kode = Kode(b.Metode) ?? throw new AturanException(400, $"Metode bayar '{b.Metode}' tidak ada di master metode bayar.");
            if (b.Jumlah <= 0) throw new AturanException(400, "Nominal tiap baris pembayaran harus lebih dari 0.");
            if (decimal.Round(b.Jumlah, 2) != b.Jumlah) throw new AturanException(400, "Nominal maksimal 2 angka desimal.");
            if (kode != Tunai && string.IsNullOrWhiteSpace(b.NoReferensi)) throw new AturanException(400, $"Nomor referensi wajib untuk pembayaran {Label(kode)}.");
            baris.Add((kode, b.Jumlah, string.IsNullOrWhiteSpace(b.NoReferensi) ? null : b.NoReferensi.Trim()));
        }
        // Non-tunai dulu: masing-masing tidak boleh melebihi sisa tagihan.
        var sisa = total;
        var hasil = new List<BarisPembayaran>();
        foreach (var b in baris.Where(b => b.Kode != Tunai))
        {
            if (b.Jumlah > sisa) throw new AturanException(400, $"Nominal {Label(b.Kode)} Rp{b.Jumlah:N0} melebihi sisa tagihan Rp{sisa:N0}. Non-tunai tidak boleh ada kembalian.");
            sisa -= b.Jumlah;
            hasil.Add(new BarisPembayaran { Metode = b.Kode, Nominal = b.Jumlah, Diterima = b.Jumlah, NoReferensi = b.Ref });
        }
        // Tunai melunasi sisa; kelebihannya menjadi kembalian.
        var tunai = baris.Where(b => b.Kode == Tunai).ToList();
        var uangTunai = tunai.Sum(b => b.Jumlah);
        if (uangTunai < sisa) throw new AturanException(400, $"Pembayaran kurang Rp{sisa - uangTunai:N0} dari total tagihan Rp{total:N0}. Tagihan belum lunas.");
        if (tunai.Count > 0 && sisa == 0 && uangTunai > 0)
            throw new AturanException(400, "Tagihan sudah lunas oleh pembayaran non-tunai. Hapus baris tunai.");
        var kembalian = uangTunai - sisa;
        var sisaTunai = sisa;
        for (var i = 0; i < tunai.Count; i++)
        {
            // Bagian tagihan yang dilunasi tiap baris tunai; kembalian dicatat di baris tunai terakhir.
            var bagian = Math.Min(tunai[i].Jumlah, sisaTunai);
            sisaTunai -= bagian;
            hasil.Add(new BarisPembayaran { Metode = Tunai, Nominal = bagian, Diterima = tunai[i].Jumlah, Kembalian = i == tunai.Count - 1 ? kembalian : 0 });
        }
        var label = string.Join(" + ", hasil.Select(h => Label(h.Metode)).Distinct());
        return new HasilSplit(hasil, kembalian, baris.Sum(b => b.Jumlah), label);
    }

    /// <summary>
    /// Input dari kasir: baris split bila ada; tanpa baris (alur lama satu metode) → satu baris penuh sesuai metode (tunai: uang diterima bila diisi).
    /// </summary>
    public static HasilSplit Dari(decimal total, List<BarisBayarInput>? baris, string? metodeLama, decimal? diterimaLama = null)
    {
        if (baris is { Count: > 0 }) return Hitung(total, baris);
        if (total <= 0) return new HasilSplit([], 0, 0, "-");
        var kode = Kode(metodeLama) ?? throw new AturanException(400, "Pilih metode pembayaran.");
        if (kode == Tunai) return Hitung(total, [new BarisBayarInput(Tunai, diterimaLama ?? total, null)]);
        // Alur lama tanpa nomor referensi (satu metode non-tunai penuh) tetap diterima supaya integrasi lama tidak putus.
        return new HasilSplit([new BarisPembayaran { Metode = kode, Nominal = total, Diterima = total }], 0, total, Label(kode));
    }

    /// <summary>Simpan baris pembayaran (ikut SaveChanges pemanggil) dan kirim rinciannya ke cloud ERP untuk rekonsiliasi Keuangan.</summary>
    public static async Task SimpanAsync(AppDbContext db, int facilityId, string konteks, int refId, string nomor, HasilSplit hasil, int? shiftId, string? userId)
    {
        if (hasil.Baris.Count == 0) return;
        foreach (var b in hasil.Baris)
        {
            b.FacilityId = facilityId; b.Konteks = konteks; b.RefId = refId; b.Nomor = nomor; b.ShiftId = shiftId; b.OlehUserId = userId;
            db.BarisPembayaran.Add(b);
        }
        var kode = await db.Facility.Where(f => f.Id == facilityId).Select(f => f.Kode).FirstAsync();
        Outlet.Kiriman.CatatData(db, JenisKiriman, $"Pembayaran {nomor}: {hasil.Label}", new
        {
            @ref = $"{kode}:{konteks}:{refId}", nomor, konteks, waktu = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            total = hasil.Baris.Sum(b => b.Nominal), kembalian = hasil.Kembalian,
            baris = hasil.Baris.Select(b => new { metode = b.Metode, nominal = b.Nominal, diterima = b.Diterima, kembalian = b.Kembalian, noReferensi = b.NoReferensi }),
        });
    }

    /// <summary>Koreksi/void: batalkan SEMUA baris pembayaran tagihan ini (ikut SaveChanges pemanggil) dan kirim pembatalannya ke cloud.</summary>
    public static async Task<int> BatalkanAsync(AppDbContext db, int facilityId, string konteks, int refId, string? alasan)
    {
        var baris = await db.BarisPembayaran.Where(b => b.FacilityId == facilityId && b.Konteks == konteks && b.RefId == refId && !b.Batal).ToListAsync();
        if (baris.Count == 0) return 0;
        foreach (var b in baris) { b.Batal = true; b.DibatalkanPada = DateTime.Now; }
        var kode = await db.Facility.Where(f => f.Id == facilityId).Select(f => f.Kode).FirstAsync();
        Outlet.Kiriman.CatatData(db, JenisKirimanBatal, $"Batal pembayaran {baris[0].Nomor}", new { @ref = $"{kode}:{konteks}:{refId}", alasan });
        return baris.Count;
    }
}
