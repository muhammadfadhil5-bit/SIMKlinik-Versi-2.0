using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Controllers;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Services;

public record InvoiceKlinik(string Nama, string? Alamat, string? Telepon);
public record InvoicePasien(string Nama, string NoRm, DateOnly TanggalLahir, string? Alamat, string? Telepon);
public record InvoicePenjamin(string Nama, string Kategori, string? NomorKartu);
/// <summary>Satu baris invoice. Ditanggung + Pasien = Total. Kunci dipakai untuk pindah ke bayar pasien / kembali ke penjamin.</summary>
public record InvoiceBaris(string Kunci, string Jenis, string Nama, string? Keterangan, decimal Qty, decimal Harga, decimal Ditanggung, decimal Pasien,
    decimal Total, bool Pribadi, bool BisaKePasien, bool BisaKembali, bool NonMedis, bool Menunggu, string? KodeTarif = null);
public record InvoiceGrup(string Nama, List<InvoiceBaris> Baris);
public record InvoiceDto(InvoiceKlinik Klinik, string NoTagihan, string Konteks, int RefId, DateTime Tanggal, string NoKunjungan, string Unit, string? Dokter,
    InvoicePasien Pasien, InvoicePenjamin Penjamin, List<InvoiceGrup> Grup, decimal Subtotal, decimal Diskon, string? Promo, decimal Ditanggung, decimal TotalPasien,
    bool Lunas, DateTime? DibayarPada, string? MetodeBayar, List<BarisStruk> Pembayaran, decimal Kembalian, bool AdaObatMenunggu, string? Catatan);
public record AntreanTagihanDto(string Konteks, int RefId, string Nomor, string NamaPasien, string Rm, string Unit, string Penjamin, DateTime Waktu);
public record TarifNonMedisDto(string Kode, string Nama, decimal Harga);
public record ItemTambahanInput(string KodeTarif, int Jumlah);

/// <summary>
/// Invoice tagihan pasien (rawat jalan, IGD, rawat inap) untuk editor kasir bergaya dokumen dan cetak A4.
/// Angka selalu dihitung server dari rincian tagihan per penjamin (TagihanLayanan) yang sama dengan saat pembayaran.
/// </summary>
public class InvoiceTagihanService(AppDbContext db, PelayananService pelayanan, IOptions<OutletOptions> opsiOutlet)
{
    public static readonly string[] Konteks = ["RJ", "IGD", "RI"];

    /// <summary>Urutan & nama kelompok item di invoice.</summary>
    private static readonly string[] UrutanGrup = ["Pendaftaran & konsultasi", "Tindakan", "Laboratorium", "Resep & obat", "BHP", "Kamar & visite", "Administrasi (non-medis)"];

    private static string Grup(BarisTagihan b) => b.Kunci.StartsWith("TBHP:") ? "BHP" : b.Jenis switch
    {
        JenisTagihan.Konsultasi or JenisBaris.JasaIgd => "Pendaftaran & konsultasi",
        JenisBaris.Bhp => "BHP",
        JenisTagihan.Tindakan => "Tindakan",
        JenisTagihan.Lab => "Laboratorium",
        JenisTagihan.Obat => "Resep & obat",
        JenisBaris.Kamar or JenisBaris.Visite => "Kamar & visite",
        JenisBaris.Admin => "Administrasi (non-medis)",
        _ => "Tindakan",
    };

    /// <summary>Tagihan yang menunggu dibayar: rawat jalan di kasir, IGD menunggu bayar, rawat inap menunggu pelunasan.</summary>
    public async Task<List<AntreanTagihanDto>> AntreanAsync(int facilityId)
    {
        var rj = await db.Kunjungan.AsNoTracking().Where(k => k.FacilityId == facilityId && k.Status == StatusKunjungan.Billing && !db.Pembayaran.Any(p => p.KunjunganId == k.Id))
            .Select(k => new AntreanTagihanDto("RJ", k.Id, k.NomorAntrean, k.Pasien!.Nama, k.Pasien.NoRm, k.Poli!.Nama, k.Penjamin, k.DibuatPada)).ToListAsync();
        var igd = await db.KunjunganIgd.AsNoTracking().Where(i => i.FacilityId == facilityId && i.Status == StatusIgd.MenungguBayar)
            .Select(i => new AntreanTagihanDto("IGD", i.Id, i.Nomor, i.Pasien!.Nama, i.Pasien.NoRm, "IGD", i.NamaPenjamin ?? i.Penjamin, i.Datang)).ToListAsync();
        var ri = await db.RawatInap.AsNoTracking().Where(r => r.FacilityId == facilityId && r.Status == StatusInap.MenungguBayar)
            .Select(r => new AntreanTagihanDto("RI", r.Id, r.Nomor, r.Pasien!.Nama, r.Pasien.NoRm, "Rawat inap", r.NamaPenjamin ?? r.Penjamin, r.Masuk)).ToListAsync();
        return [.. rj.Concat(igd).Concat(ri).OrderBy(x => x.Waktu)];
    }

    /// <summary>Konteks + rincian + data kepala invoice. Terbuka = belum lunas (item masih boleh diubah kasir).</summary>
    private async Task<(RincianTagihan Rincian, string Nomor, DateTime Tanggal, string Unit, string? Dokter, int PasienId, string Penjamin, string? NamaPenjamin,
        bool Terbuka, DateTime? DibayarPada, string? Metode, decimal? DibayarPasien, decimal Diskon, string? Promo)> SumberAsync(int facilityId, string konteks, int refId)
    {
        switch (konteks)
        {
            case "RJ":
            {
                var k = await db.Kunjungan.AsNoTracking().Include(x => x.Poli).Include(x => x.Dokter).FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == facilityId)
                    ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
                var r = await TagihanLayanan.RawatJalanAsync(db, k, await pelayanan.BarisRawatJalanAsync(facilityId, refId));
                var bayar = await db.Pembayaran.AsNoTracking().FirstOrDefaultAsync(p => p.KunjunganId == refId);
                decimal diskon = 0; string? promo = null;
                if (bayar is not null) { diskon = bayar.Diskon; promo = bayar.Promo; }
                else if (!KategoriPenjamin.Menanggung(k.Penjamin)) { var h = await pelayanan.PratinjauPromoAsync(facilityId, refId); diskon = h.Diskon; promo = h.Keterangan; }
                return (r, k.NomorAntrean, k.DibuatPada, k.Poli?.Nama ?? "Rawat jalan", k.Dokter?.Nama, k.PasienId, k.Penjamin, null, bayar is null,
                    bayar?.DibayarPada, bayar?.MetodeBayar, bayar?.DibayarPasien, diskon, promo);
            }
            case "IGD":
            {
                var i = await db.KunjunganIgd.AsNoTracking().Include(x => x.Dokter).FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == facilityId)
                    ?? throw new AturanException(404, "Kunjungan IGD tidak ditemukan.");
                var selesai = i.Status == StatusIgd.Selesai;
                return (await TagihanLayanan.IgdAsync(db, i), i.Nomor, i.Datang, "IGD", i.Dokter?.Nama, i.PasienId, i.Penjamin, i.NamaPenjamin, !selesai,
                    i.DibayarPada, i.MetodeBayar, selesai ? i.DibayarPasien : null, 0, null);
            }
            case "RI":
            {
                var ri = await db.RawatInap.AsNoTracking().Include(x => x.Catatan).Include(x => x.Segmen).Include(x => x.Kamar).Include(x => x.Dokter)
                    .FirstOrDefaultAsync(x => x.Id == refId && x.FacilityId == facilityId) ?? throw new AturanException(404, "Rawat inap tidak ditemukan.");
                var pulang = ri.Status == StatusInap.Pulang;
                return (await TagihanLayanan.RawatInapAsync(db, ri), ri.Nomor, ri.Masuk, $"Rawat inap{(ri.Kamar is null ? "" : " · " + ri.Kamar.Nama)}", ri.Dokter?.Nama,
                    ri.PasienId, ri.Penjamin, ri.NamaPenjamin, !pulang, ri.DibayarPada, ri.MetodeBayar, pulang ? ri.DibayarPasien : null, 0, null);
            }
            default: throw new AturanException(400, "Konteks tagihan harus RJ, IGD, atau RI.");
        }
    }

    public async Task<bool> TerbukaAsync(int facilityId, string konteks, int refId) => (await SumberAsync(facilityId, konteks, refId)).Terbuka;

    /// <summary>Invoice lengkap (dipakai editor kasir dan halaman cetak A4).</summary>
    public async Task<InvoiceDto> InvoiceAsync(int facilityId, string konteks, int refId)
    {
        var s = await SumberAsync(facilityId, konteks, refId);
        var pasien = await db.Pasien.AsNoTracking().FirstAsync(p => p.Id == s.PasienId);
        var f = await db.Facility.AsNoTracking().FirstAsync(x => x.Id == facilityId);
        var namaKlinik = (OutletAktif.Gabungan ? null : opsiOutlet.Value.ErpNama) ?? f.Nama;
        // Nomor kartu/polis: penjamin aktif milik pasien yang sesuai; BPJS cadangan dari data pasien.
        var kartu = await db.PenjaminPasien.AsNoTracking().Where(p => p.PasienId == pasien.Id && p.Aktif && p.Kategori == s.Penjamin)
            .OrderByDescending(p => s.NamaPenjamin != null && p.Nama == s.NamaPenjamin).Select(p => new { p.Nama, p.NomorKartu }).FirstOrDefaultAsync();
        var nomorKartu = kartu?.NomorKartu ?? (s.Penjamin == KategoriPenjamin.Bpjs ? pasien.NoBpjs : null);
        var namaPenjamin = s.NamaPenjamin ?? kartu?.Nama ?? s.Penjamin;

        var kodeTambahan = await db.ItemTambahanTagihan.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Konteks == konteks && t.RefId == refId)
            .ToDictionaryAsync(t => $"ADMIN:{t.Id}", t => t.KodeTarif);
        var baris = s.Rincian.Baris.Select(b =>
        {
            var ditanggung = KategoriPenjamin.Menanggung(b.Kategori);
            var admin = b.Jenis == JenisBaris.Admin;
            return (Grup: Grup(b), Baris: new InvoiceBaris(b.Kunci, b.Jenis, b.Nama, b.Keterangan, b.Jumlah, b.Harga, ditanggung ? b.Subtotal : 0, ditanggung ? 0 : b.Subtotal,
                b.Subtotal, b.Pribadi, s.Terbuka && ditanggung && !admin, s.Terbuka && b.Pribadi && !admin, admin, b.Menunggu, kodeTambahan.GetValueOrDefault(b.Kunci)));
        }).ToList();
        var grup = UrutanGrup.Select(g => new InvoiceGrup(g, baris.Where(x => x.Grup == g).Select(x => x.Baris).ToList())).Where(g => g.Baris.Count > 0).ToList();

        // Diskon promo pusat hanya untuk pasien yang membayar sendiri (sama dengan perhitungan saat bayar).
        var totalPasien = s.DibayarPasien ?? (KategoriPenjamin.Menanggung(s.Penjamin) ? s.Rincian.TotalPasien : s.Rincian.TotalPasien - s.Diskon);
        var lines = await db.BarisPembayaran.AsNoTracking().Where(b => b.FacilityId == facilityId && b.Konteks == konteks && b.RefId == refId && !b.Batal)
            .OrderBy(b => b.Id).ToListAsync();
        var tanggal = s.Tanggal;
        return new InvoiceDto(new InvoiceKlinik(namaKlinik, f.Alamat, f.Telepon), $"INV/{tanggal:yyMMdd}/{konteks}/{s.Nomor}", konteks, refId, tanggal, s.Nomor, s.Unit, s.Dokter,
            new InvoicePasien(pasien.Nama, pasien.NoRm, pasien.TanggalLahir, pasien.Alamat, string.IsNullOrWhiteSpace(pasien.NoHp) ? null : pasien.NoHp),
            new InvoicePenjamin(namaPenjamin, s.Penjamin, nomorKartu), grup, s.Rincian.Total, s.Diskon, s.Promo, s.Rincian.TotalPenjamin, totalPasien,
            !s.Terbuka, s.DibayarPada, s.Metode,
            lines.Select(b => new BarisStruk(b.Metode, PembayaranSplit.Label(b.Metode), b.Nominal, b.Diterima, b.Kembalian, b.NoReferensi)).ToList(),
            lines.Sum(b => b.Kembalian), s.Rincian.AdaObatMenunggu,
            s.Rincian.AdaObatMenunggu ? "Masih ada permintaan obat yang belum diserahkan farmasi." : null);
    }

    /// <summary>Tarif non-medis (kategori Administrasi) dari Master Tarif pusat.</summary>
    public Task<List<TarifNonMedisDto>> TarifNonMedisAsync(int facilityId) =>
        db.TarifPusat.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Kategori == KategoriTarif.Administrasi && t.Aktif)
            .OrderBy(t => t.Nama).Select(t => new TarifNonMedisDto(t.Kode, t.Nama, t.Harga)).ToListAsync();

    /// <summary>
    /// Simpan daftar item non-medis tagihan (Simpan Draft / sebelum Selesaikan Pembayaran). Menggantikan daftar lama; harga dari master.
    /// Mengembalikan (lama, baru) untuk audit log.
    /// </summary>
    public async Task<(string Lama, string Baru, string Nomor)> SimpanTambahanAsync(int facilityId, string konteks, int refId, List<ItemTambahanInput> items, string userId)
    {
        var s = await SumberAsync(facilityId, konteks, refId);
        if (!s.Terbuka) throw new AturanException(409, "Tagihan sudah lunas. Koreksi lewat Kepala Klinik.");
        if (items.Count > 20) throw new AturanException(400, "Maksimal 20 item non-medis.");
        if (items.GroupBy(i => i.KodeTarif).Any(g => g.Count() > 1)) throw new AturanException(400, "Item non-medis yang sama cukup satu baris (ubah jumlahnya).");
        var tarif = await db.TarifPusat.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Kategori == KategoriTarif.Administrasi && t.Aktif).ToDictionaryAsync(t => t.Kode);
        foreach (var i in items)
        {
            if (!tarif.ContainsKey(i.KodeTarif)) throw new AturanException(400, $"Tarif {i.KodeTarif} bukan tarif non-medis (Administrasi) di Master Tarif.");
            if (i.Jumlah is < 1 or > 100) throw new AturanException(400, "Jumlah item non-medis 1 sampai 100.");
        }
        var lama = await db.ItemTambahanTagihan.Where(t => t.FacilityId == facilityId && t.Konteks == konteks && t.RefId == refId).ToListAsync();
        string Teks(IEnumerable<(string Nama, int Jumlah)> x) => string.Join(", ", x.Select(y => $"{y.Nama} x{y.Jumlah}")) is { Length: > 0 } t ? t : "-";
        var teksLama = Teks(lama.Select(t => (t.Nama, t.Jumlah)));
        db.ItemTambahanTagihan.RemoveRange(lama);
        db.ItemTambahanTagihan.AddRange(items.Select(i => new ItemTambahanTagihan
        {
            FacilityId = facilityId, Konteks = konteks, RefId = refId, KodeTarif = i.KodeTarif, Nama = tarif[i.KodeTarif].Nama, Harga = tarif[i.KodeTarif].Harga,
            Jumlah = i.Jumlah, OlehUserId = userId,
        }));
        await db.SaveChangesAsync();
        await TagihanLayanan.HitungUlangRiBilaMenungguAsync(db, konteks, refId);   // total rawat inap yang tersimpan ikut diperbarui
        await db.SaveChangesAsync();
        return (teksLama, Teks(items.Select(i => (tarif[i.KodeTarif].Nama, i.Jumlah))), s.Nomor);
    }
}
