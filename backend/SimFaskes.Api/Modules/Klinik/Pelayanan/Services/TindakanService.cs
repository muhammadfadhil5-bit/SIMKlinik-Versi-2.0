using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

public record PetugasTindakan(string UserId, string Peran);
public record BhpTindakan(int ObatId, int Jumlah);
public record CatatTindakanData(string Konteks, int RefId, int TindakanMedisId, int Jumlah, DateTime? Waktu, List<PetugasTindakan> Petugas,
    List<BhpTindakan>? Bhp, string? Catatan);

/// <summary>Petugas klinik yang bisa menjadi pelaksana tindakan (akun aktif berperan Dokter / Perawat).</summary>
public record PetugasDto(string UserId, string Nama, string? Email, string Peran);

/// <summary>
/// Pencatatan tindakan pasien (RJ, IGD, rawat inap) beserta petugas pelaksana, BHP yang dipakai, dan jasa medis (fee) tiap petugas.
/// Tarif dan aturan fee disalin dari Master Tarif pusat saat dicatat. Pembatalan mengembalikan stok BHP, membatalkan fee,
/// menulis audit log, dan mengirim koreksi fee ke cloud ERP (rekap gaji ada di pusat).
/// </summary>
public class TindakanService(AppDbContext db)
{
    public const string JenisKirimanFee = "Jasa Medis";
    public const string JenisKirimanFeeBatal = "Jasa Medis Batal";

    /// <summary>
    /// Tindakan boleh dipakai di konteks ini: konteksnya cocok (RJ/IGD/RI), dan untuk rawat jalan harus dipetakan ke poli kunjungan.
    /// Tindakan tertaut poli dimuat lewat Include(t => t.Poli).
    /// </summary>
    public static bool BolehDipakai(TindakanMedis t, string konteks, int? poliId) =>
        KonteksTindakan.Berlaku(t.Konteks, konteks) && (konteks != "RJ" || poliId is null || t.Poli.Any(p => p.PoliId == poliId));

    public async Task<List<PetugasDto>> PetugasAsync(int facilityId)
    {
        var baris = await (from u in db.Users
                           join ur in db.UserRoles on u.Id equals ur.UserId
                           join r in db.Roles on ur.RoleId equals r.Id
                           where u.FacilityId == facilityId && u.Aktif && (r.Name == Roles.Dokter || r.Name == Roles.Perawat)
                           select new { u.Id, u.NamaLengkap, u.Email, Peran = r.Name! }).ToListAsync();
        // Akun yang punya dua peran (dokter sekaligus perawat) muncul sekali, sebagai dokter.
        return baris.GroupBy(b => b.Id).Select(g => g.OrderBy(x => x.Peran == Roles.Dokter ? 0 : 1).First())
            .Select(b => new PetugasDto(b.Id, b.NamaLengkap, b.Email, b.Peran)).OrderBy(p => p.Peran).ThenBy(p => p.Nama).ToList();
    }

    /// <summary>Data episode untuk label + apakah masih boleh dicatat/dibatalkan tindakannya.</summary>
    public async Task<(int PasienId, string Nomor, string? Tutup)> EpisodeAsync(int facilityId, string konteks, int refId)
    {
        switch (konteks)
        {
            case "RJ":
                var k = await db.Kunjungan.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == facilityId)
                    .Select(x => new { x.PasienId, x.NomorAntrean }).FirstOrDefaultAsync() ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
                var lunas = await db.Pembayaran.AnyAsync(p => p.KunjunganId == refId);
                return (k.PasienId, k.NomorAntrean, lunas ? "Kunjungan ini sudah dibayar. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik)." : null);
            case "IGD":
                var i = await db.KunjunganIgd.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == facilityId)
                    .Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync() ?? throw new AturanException(404, "Kunjungan IGD tidak ditemukan.");
                return (i.PasienId, i.Nomor, i.Status == StatusIgd.Selesai ? "Tagihan IGD ini sudah dibayar. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik)." : null);
            case "RI":
                var r = await db.RawatInap.AsNoTracking().Where(x => x.Id == refId && x.FacilityId == facilityId)
                    .Select(x => new { x.PasienId, x.Nomor, x.Status }).FirstOrDefaultAsync() ?? throw new AturanException(404, "Data rawat inap tidak ditemukan.");
                return (r.PasienId, r.Nomor, r.Status == StatusInap.Pulang ? "Tagihan rawat inap ini sudah lunas. Batalkan pembayaran dulu lewat koreksi kasir (Kepala Klinik)." : null);
            default:
                throw new AturanException(400, "Konteks harus RJ, IGD, atau RI.");
        }
    }

    public async Task<TindakanPasien> CatatAsync(int facilityId, CatatTindakanData d, ClaimsPrincipal oleh)
    {
        var (pasienId, nomor, tutup) = await EpisodeAsync(facilityId, d.Konteks, d.RefId);
        if (tutup is not null) throw new AturanException(409, tutup);
        if (d.Konteks == "RI" && await db.RawatInap.AnyAsync(r => r.Id == d.RefId && r.Status != StatusInap.Dirawat))
            throw new AturanException(409, "Pasien sudah dipulangkan. Tindakan baru tidak bisa dicatat.");
        var master = await db.TindakanMedis.AsNoTracking().Include(t => t.Poli).FirstOrDefaultAsync(t => t.Id == d.TindakanMedisId && t.FacilityId == facilityId && t.Aktif)
            ?? throw new AturanException(400, "Tindakan tidak terdaftar di Master Tindakan.");
        // Tindakan hanya di konteks layanannya (mis. operasi sedang khusus rawat inap) dan, di rawat jalan, sesuai poli kunjungan.
        var poliKunjungan = d.Konteks == "RJ" ? await db.Kunjungan.Where(k => k.Id == d.RefId).Select(k => (int?)k.PoliId).FirstOrDefaultAsync() : null;
        if (!BolehDipakai(master, d.Konteks, poliKunjungan))
            throw new AturanException(400, d.Konteks == "RJ" && KonteksTindakan.Berlaku(master.Konteks, "RJ")
                ? $"{master.Nama} tidak tersedia untuk poli kunjungan ini (atur poli tindakan di Master Layanan)."
                : $"{master.Nama} tidak berlaku untuk {(d.Konteks == "RJ" ? "rawat jalan" : d.Konteks == "IGD" ? "IGD" : "rawat inap")}.");
        if (d.Petugas.Count == 0) throw new AturanException(400, "Pilih minimal satu petugas pelaksana.");
        if (d.Petugas.Select(p => p.UserId).Distinct().Count() != d.Petugas.Count) throw new AturanException(400, "Petugas pelaksana tidak boleh dobel.");
        var daftar = (await PetugasAsync(facilityId)).ToDictionary(p => p.UserId);
        var pelaksana = new List<(string UserId, string Nama, string? Email, string Peran)>();
        foreach (var p in d.Petugas)
        {
            if (!daftar.TryGetValue(p.UserId, out var u)) throw new AturanException(400, "Petugas pelaksana harus akun dokter/perawat aktif di cabang ini.");
            var peran = p.Peran is Roles.Dokter or Roles.Perawat ? p.Peran : u.Peran;
            if (peran == Roles.Dokter && u.Peran != Roles.Dokter) throw new AturanException(400, $"{u.Nama} bukan dokter.");
            pelaksana.Add((u.UserId, u.Nama, u.Email, peran));
        }
        var waktu = d.Waktu ?? DateTime.Now;
        if (waktu > DateTime.Now.AddMinutes(5)) throw new AturanException(400, "Waktu tindakan tidak boleh di masa depan.");

        // Tarif & aturan fee dari Master Tarif pusat (snapshot). Tindakan lokal lama tanpa kode pusat: harga lokal, tanpa fee.
        var aturan = master.KodeTarif is null ? null
            : await db.TarifPusat.AsNoTracking().FirstOrDefaultAsync(t => t.FacilityId == facilityId && t.Kode == master.KodeTarif);
        var tarif = aturan?.Harga ?? master.Harga;
        var (totalFee, uraian, porsi) = TagihanLayanan.HitungFee(aturan, tarif, d.Jumlah, pelaksana);
        var namaSaya = oleh.FindFirstValue(AppClaims.Name) ?? "";
        var t = new TindakanPasien
        {
            FacilityId = facilityId, Konteks = d.Konteks, RefId = d.RefId, PasienId = pasienId, TindakanMedisId = master.Id, KodeTarif = master.KodeTarif,
            NamaTindakan = master.Nama, Tarif = tarif, Jumlah = d.Jumlah, TotalFee = totalFee, AturanFee = uraian, Waktu = waktu,
            Catatan = string.IsNullOrWhiteSpace(d.Catatan) ? null : d.Catatan.Trim(), DicatatOlehUserId = oleh.GetUserId(), DicatatOleh = namaSaya,
            Petugas = porsi.Select(p => new TindakanPetugas { UserId = p.UserId, Nama = p.Nama, Email = p.Email, Peran = p.Peran, Fee = p.Fee }).ToList(),
        };

        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var b in (d.Bhp ?? []).Where(b => b.Jumlah > 0).GroupBy(b => b.ObatId).Select(g => new BhpTindakan(g.Key, g.Sum(x => x.Jumlah))))
            t.Bhp.Add(await PakaiBhpAsync(facilityId, b, $"{master.Nama} {nomor}", oleh));
        db.TindakanPasien.Add(t);
        await db.SaveChangesAsync();
        await KirimFeeAsync(facilityId, t, nomor, StatusTindakan.Aktif, null);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return t;
    }

    /// <summary>Kurangi stok farmasi untuk BHP yang dipakai (FEFO, batch kedaluwarsa dilewati) dan catat di kartu stok.</summary>
    private async Task<TindakanBhp> PakaiBhpAsync(int facilityId, BhpTindakan b, string keterangan, ClaimsPrincipal oleh)
    {
        var obat = await db.ObatKlinik.AsNoTracking().FirstOrDefaultAsync(o => o.Id == b.ObatId && o.FacilityId == facilityId && o.Aktif)
            ?? throw new AturanException(400, "BHP/obat tidak terdaftar di farmasi klinik ini.");
        if (await StokBatchService.BolehDijualAsync(db, facilityId, obat.Id, null, obat.Stok) < b.Jumlah)
            throw new AturanException(409, $"Stok {obat.Nama} (yang belum kedaluwarsa) tidak cukup untuk {b.Jumlah} {obat.Satuan}.");
        var berkurang = await db.ObatKlinik.Where(o => o.Id == obat.Id && o.Stok >= b.Jumlah)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok - b.Jumlah));
        if (berkurang == 0) throw new AturanException(409, $"Stok {obat.Nama} tidak cukup.");
        var sisa = await db.ObatKlinik.Where(o => o.Id == obat.Id).Select(o => o.Stok).FirstAsync();
        var batch = await StokBatchService.KurangiAsync(db, facilityId, obat.Id, null, b.Jumlah, lewatiKedaluwarsa: true);
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = facilityId, ObatKlinikId = obat.Id, Jenis = JenisMutasi.PakaiTindakan, Jumlah = -b.Jumlah, StokSesudah = sisa, NoBatch = batch,
            Keterangan = $"Dipakai tindakan {keterangan}", OlehUserId = oleh.GetUserId(), OlehNama = oleh.FindFirstValue(AppClaims.Name),
        });
        return new TindakanBhp { ObatKlinikId = obat.Id, Nama = obat.Nama, Satuan = obat.Satuan, Jumlah = b.Jumlah, Harga = obat.Harga, NoBatch = batch };
    }

    /// <summary>
    /// Batalkan / koreksi tindakan: tagihan & fee batal, stok BHP kembali ke batch asal, audit log, koreksi fee ke cloud.
    /// Hanya selama tagihan belum dibayar (setelah lunas: koreksi kasir oleh Kepala Klinik dulu).
    /// </summary>
    public async Task BatalAsync(int facilityId, int id, string alasan, ClaimsPrincipal oleh)
    {
        var t = await db.TindakanPasien.Include(x => x.Petugas).Include(x => x.Bhp).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Tindakan tidak ditemukan.");
        if (t.Status == StatusTindakan.Batal) throw new AturanException(409, "Tindakan ini sudah dibatalkan.");
        if (string.IsNullOrWhiteSpace(alasan)) throw new AturanException(400, "Tulis alasan pembatalan.");
        var (_, nomor, tutup) = await EpisodeAsync(facilityId, t.Konteks, t.RefId);
        if (tutup is not null) throw new AturanException(409, tutup);

        await using var tx = await db.Database.BeginTransactionAsync();
        await BatalkanAsync(facilityId, t, nomor, alasan.Trim(), oleh);
        await db.SaveChangesAsync();
        await TagihanLayanan.HitungUlangRiBilaMenungguAsync(db, t.Konteks, t.RefId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task BatalkanAsync(int facilityId, TindakanPasien t, string nomor, string alasan, ClaimsPrincipal oleh)
    {
        var namaSaya = oleh.FindFirstValue(AppClaims.Name) ?? "";
        t.Status = StatusTindakan.Batal;
        t.AlasanBatal = alasan.Length > 300 ? alasan[..300] : alasan;
        t.DibatalkanOleh = namaSaya;
        t.DibatalkanPada = DateTime.Now;
        foreach (var b in t.Bhp)
        {
            var kembali = await StokBatchService.KembalikanAsync(db, facilityId, b.ObatKlinikId, null, b.NoBatch, b.Jumlah);
            await db.ObatKlinik.Where(o => o.Id == b.ObatKlinikId).ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + b.Jumlah));
            var sisa = await db.ObatKlinik.Where(o => o.Id == b.ObatKlinikId).Select(o => o.Stok).FirstAsync();
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = facilityId, ObatKlinikId = b.ObatKlinikId, Jenis = JenisMutasi.KembaliBatal, Jumlah = b.Jumlah, StokSesudah = sisa, NoBatch = kembali,
                Keterangan = $"Tindakan {t.NamaTindakan} {nomor} dibatalkan", OlehUserId = oleh.GetUserId(), OlehNama = namaSaya,
            });
        }
        var objek = $"Tindakan {t.NamaTindakan} {nomor}";
        Audit.Catat(db, oleh, "Tindakan", objek, "Status", "Aktif", "Batal", alasan, t.Konteks, t.RefId);
        Audit.Catat(db, oleh, "Tindakan", objek, "Tagihan", $"Rp{t.Tarif * t.Jumlah + t.Bhp.Sum(b => b.Harga * b.Jumlah):N0}", "Rp0", alasan, t.Konteks, t.RefId);
        if (t.TotalFee > 0)
            Audit.Catat(db, oleh, "Tindakan", objek, "Jasa medis",
                string.Join(", ", t.Petugas.Where(p => p.Fee > 0).Select(p => $"{p.Nama} Rp{p.Fee:N0}")), "Rp0 (batal)", alasan, t.Konteks, t.RefId);
        await KirimFeeAsync(facilityId, t, nomor, StatusTindakan.Batal, alasan);
    }

    /// <summary>
    /// Tindakan yang dipilih dokter di pemeriksaan rawat jalan (termasuk kontrol pasca operasi) dicatat saat dibayar di kasir,
    /// dengan dokter pemeriksa sebagai pelaksana. Dipanggil dari PelayananService.BayarAsync di dalam transaksinya.
    /// </summary>
    public async Task CatatDariRawatJalanAsync(int facilityId, Kunjungan k, IEnumerable<(TindakanMedis Master, int Jumlah)> tindakan, string userId, string namaKasir)
    {
        var dokter = k.DokterId is int dId ? await db.Dokter.AsNoTracking().Include(d => d.User).FirstOrDefaultAsync(d => d.Id == dId) : null;
        foreach (var (master, jumlah) in tindakan)
        {
            var aturan = master.KodeTarif is null ? null : await db.TarifPusat.AsNoTracking().FirstOrDefaultAsync(t => t.FacilityId == facilityId && t.Kode == master.KodeTarif);
            var tarif = master.Harga;   // harga yang ditagih kasir (Master Tindakan cabang, mengikuti pusat bila tertaut)
            var pelaksana = dokter is null ? new List<(string, string, string?, string)>()
                : [(dokter.UserId ?? $"dokter:{dokter.Id}", dokter.Nama, dokter.User?.Email, Roles.Dokter)];
            var (totalFee, uraian, porsi) = TagihanLayanan.HitungFee(aturan, tarif, jumlah, pelaksana);
            var t = new TindakanPasien
            {
                FacilityId = facilityId, Konteks = "RJ", RefId = k.Id, PasienId = k.PasienId, TindakanMedisId = master.Id, KodeTarif = master.KodeTarif,
                NamaTindakan = master.Nama, Tarif = tarif, Jumlah = jumlah, TotalFee = totalFee, AturanFee = uraian, Sumber = "RESEP_RJ",
                DicatatOlehUserId = userId, DicatatOleh = namaKasir,
                Catatan = "Dari pemeriksaan dokter rawat jalan",
                Petugas = porsi.Select(p => new TindakanPetugas { UserId = p.UserId, Nama = p.Nama, Email = p.Email, Peran = p.Peran, Fee = p.Fee }).ToList(),
            };
            db.TindakanPasien.Add(t);
            await db.SaveChangesAsync();
            await KirimFeeAsync(facilityId, t, k.NomorAntrean, StatusTindakan.Aktif, null);
        }
    }

    /// <summary>Pembayaran rawat jalan dibatalkan (koreksi kasir): tindakan yang dibuat otomatis saat bayar ikut batal (dibuat ulang saat bayar ulang).</summary>
    public async Task BatalkanOtomatisRawatJalanAsync(int facilityId, int kunjunganId, string nomor, string alasan, ClaimsPrincipal oleh)
    {
        var daftar = await db.TindakanPasien.Include(x => x.Petugas).Include(x => x.Bhp)
            .Where(x => x.FacilityId == facilityId && x.Konteks == "RJ" && x.RefId == kunjunganId && x.Sumber == "RESEP_RJ" && x.Status == StatusTindakan.Aktif).ToListAsync();
        foreach (var t in daftar) await BatalkanAsync(facilityId, t, nomor, $"Pembayaran dibatalkan: {alasan}", oleh);
    }

    /// <summary>Fee tiap petugas dikirim ke cloud ERP (masuk payroll periode bulan tindakan). Status BATAL = koreksi (fee dikurangi).</summary>
    private async Task KirimFeeAsync(int facilityId, TindakanPasien t, string nomor, string status, string? alasan)
    {
        if (t.TotalFee <= 0) return;
        var kode = await db.Facility.Where(f => f.Id == facilityId).Select(f => f.Kode).FirstAsync();
        var batal = status == StatusTindakan.Batal;
        Outlet.Kiriman.CatatData(db, batal ? JenisKirimanFeeBatal : JenisKirimanFee,
            $"{(batal ? "Batal jasa medis" : "Jasa medis")} {t.NamaTindakan} {nomor} Rp{t.TotalFee:N0}", new
            {
                @ref = $"{kode}:{t.Id}", status, period = t.Waktu.ToString("yyyy-MM"), performedAt = t.Waktu.ToString("yyyy-MM-dd HH:mm"),
                procedure = t.NamaTindakan, code = t.KodeTarif, context = t.Konteks, episode = nomor, rule = t.AturanFee, reason = alasan,
                staff = t.Petugas.Where(p => p.Fee > 0).Select(p => new { name = p.Nama, email = p.Email, role = p.Peran, amountRp = p.Fee }),
            });
    }
}
