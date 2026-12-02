using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Outlet;

/// <summary>
/// Antrean kiriman (outbox) ke cloud ERP. Setiap transaksi penting dicatat di sini dalam transaksi database yang sama,
/// lalu dikirim berkala oleh <see cref="SinkronCloudService"/>. Saat internet mati, baris menumpuk dan dikirim
/// semuanya begitu cloud bisa dihubungi lagi. Tidak berisi nama atau data medis pasien.
/// </summary>
public class SinkronAntrean
{
    /// <summary>Id unik global (Guid), dipakai cloud untuk menolak kiriman ganda.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    /// <summary>Jenis menurut ERP: Pendaftaran, Pembatalan, Pembayaran Rawat Jalan, Penjualan.</summary>
    public string Jenis { get; set; } = "";
    public string Ringkasan { get; set; } = "";
    /// <summary>Nilai uang dalam juta rupiah (format ERP: amountMillions).</summary>
    public decimal NilaiJuta { get; set; }

    // Data terstruktur supaya cloud bisa menghitung (bukan hanya membaca kalimat Ringkasan). Boleh kosong.
    /// <summary>Penjamin: Umum, BPJS Kesehatan, Asuransi Swasta.</summary>
    public string? Penjamin { get; set; }
    public string? Poli { get; set; }
    /// <summary>Nama dokter, dipakai cloud untuk honor dokter.</summary>
    public string? Dokter { get; set; }
    /// <summary>Asal pendaftaran: Loket atau Online.</summary>
    public string? Kanal { get; set; }
    /// <summary>Tanggal kunjungan (bisa hari lain untuk booking). Cloud menghitung kunjungan pada tanggal ini, bukan tanggal kirim.</summary>
    public DateOnly? TanggalKunjungan { get; set; }

    /// <summary>Isi terstruktur untuk kiriman non-transaksi (audit log, SIPNAP, konfirmasi transfer), JSON.</summary>
    public string? Payload { get; set; }
    /// <summary>Jumlah percobaan kirim yang gagal (untuk log).</summary>
    public int Percobaan { get; set; }

    public DateTime DibuatPada { get; set; } = DateTime.Now;
    public DateTime? TerkirimPada { get; set; }
}

/// <summary>Data terstruktur opsional untuk satu kiriman.</summary>
public record DataKiriman(string? Penjamin = null, string? Poli = null, string? Dokter = null, string? Kanal = null, DateOnly? Tanggal = null);

public static class Kiriman
{
    /// <summary>Dipanggil setiap ada kiriman baru (diisi SinkronCloudService) supaya antrean langsung dikirim, tanpa menunggu putaran berikutnya.</summary>
    public static Action? SaatAdaBaru { get; set; }

    public const string Pendaftaran = "Pendaftaran";
    /// <summary>Koreksi: kunjungan yang sudah dikirim sebagai Pendaftaran ternyata batal / pasien tidak datang.</summary>
    public const string Pembatalan = "Pembatalan";
    public const string PembayaranRawatJalan = "Pembayaran Rawat Jalan";
    /// <summary>Biaya lab rawat jalan yang dibayar dulu: di cloud hanya dicatat sebagai pendapatan (tidak menambah kunjungan/honor dokter).</summary>
    public const string PembayaranLab = "Pembayaran Lab";
    public const string Penjualan = "Penjualan";
    public const string AuditLog = "Audit Log";
    public const string LaporanSipnap = "Laporan SIPNAP";
    public const string KonfirmasiTransfer = "Konfirmasi Transfer";
    public const string PemakaianPromo = "Pemakaian Promo";
    public const string PermintaanStok = "Permintaan Stok";
    public const string ReturKePusat = "Retur ke Pusat";
    /// <summary>Koreksi pendapatan apotek karena retur pasien (nilai negatif). Tidak dihitung sebagai kunjungan.</summary>
    public const string ReturPenjualan = "Retur Penjualan";

    /// <summary>Tambah ke antrean kiriman (hanya di mode outlet). Disimpan bersama SaveChanges pemanggil.</summary>
    public static void Catat(AppDbContext db, string jenis, string ringkasan, decimal rupiah = 0, DataKiriman? data = null)
    {
        if (OutletAktif.Gabungan) return;
        db.SinkronAntrean.Add(new SinkronAntrean
        {
            Jenis = jenis, Ringkasan = ringkasan, NilaiJuta = Math.Round(rupiah / 1_000_000m, 4),
            Penjamin = data?.Penjamin, Poli = data?.Poli, Dokter = data?.Dokter, Kanal = data?.Kanal, TanggalKunjungan = data?.Tanggal,
        });
        SaatAdaBaru?.Invoke();
    }

    /// <summary>Kiriman non-transaksi dengan isi JSON (audit log, SIPNAP, konfirmasi transfer). Id tetap = kunci idempotensi di cloud.</summary>
    public static void CatatData(AppDbContext db, string jenis, string ringkasan, object payload, string? id = null)
    {
        if (OutletAktif.Gabungan) return;
        var x = new SinkronAntrean { Jenis = jenis, Ringkasan = ringkasan.Length > 200 ? ringkasan[..200] : ringkasan, Payload = System.Text.Json.JsonSerializer.Serialize(payload, JsonWeb) };
        if (id is not null) x.Id = id;
        db.SinkronAntrean.Add(x);
        SaatAdaBaru?.Invoke();
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonWeb = new(System.Text.Json.JsonSerializerDefaults.Web);

    public static Task<int> JumlahTertundaAsync(AppDbContext db) => db.SinkronAntrean.CountAsync(x => x.TerkirimPada == null);
}
