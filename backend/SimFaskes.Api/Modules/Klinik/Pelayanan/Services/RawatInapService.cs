using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

public record AdmisiRequest(int PasienId, int KamarId, int? DokterId, string Penjamin, string AsalMasuk, string DiagnosisMasuk, int? KunjunganIgdId = null,
    int? KunjunganRawatJalanId = null, int? PenjaminPasienId = null);

/// <summary>
/// Rawat inap (versi dasar): admisi ke kamar & bed kosong → CPPT dan visite dokter → pindah kamar → pulang (rincian biaya) → bayar di kasir.
/// Bed dianggap terisi selama status DIRAWAT. Setiap kamar yang ditempati dicatat sebagai segmen (tarif disalin saat masuk kamar);
/// biaya kamar = jumlah hari tiap segmen (sensus tengah malam) × tarif segmen itu. Lihat TagihanLayanan.HitungKamar.
/// </summary>
public class RawatInapService(AppDbContext db)
{
    /// <summary>Nomor bed yang masih kosong di kamar ini, atau null bila penuh.</summary>
    public async Task<int?> BedKosongAsync(Kamar kamar, int? kecualiRawatInapId = null)
    {
        var terisi = await db.RawatInap.Where(r => r.KamarId == kamar.Id && r.Status == StatusInap.Dirawat && r.Id != kecualiRawatInapId)
            .Select(r => r.NomorBed).ToListAsync();
        for (var b = 1; b <= kamar.JumlahBed; b++) if (!terisi.Contains(b)) return b;
        return null;
    }

    public async Task<RawatInap> AdmisiAsync(int facilityId, AdmisiRequest d, ClaimsPrincipal oleh)
    {
        var pasien = await db.Pasien.AsNoTracking().FirstOrDefaultAsync(p => p.Id == d.PasienId && p.FacilityId == facilityId)
            ?? throw new AturanException(400, "Pasien tidak ditemukan.");
        if (await db.RawatInap.AnyAsync(r => r.PasienId == pasien.Id && r.FacilityId == facilityId && r.Status == StatusInap.Dirawat))
            throw new AturanException(409, $"{pasien.Nama} masih tercatat dirawat.");
        var kamar = await db.Kamar.FirstOrDefaultAsync(k => k.Id == d.KamarId && k.FacilityId == facilityId && k.Aktif)
            ?? throw new AturanException(400, "Kamar tidak tersedia.");
        var bed = await BedKosongAsync(kamar) ?? throw new AturanException(409, $"{kamar.Nama} penuh. Pilih kamar lain.");
        Dokter? dokter = null;
        if (d.DokterId is int dId)
            dokter = await db.Dokter.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dId && x.FacilityId == facilityId)
                ?? throw new AturanException(400, "Dokter penanggung jawab tidak ditemukan.");
        if (string.IsNullOrWhiteSpace(d.DiagnosisMasuk)) throw new AturanException(400, "Isi diagnosis masuk.");
        // Multi-penjamin: penjamin rawat inap dipilih saat admisi (default dari episode sebelumnya, bisa diganti ke penjamin lain milik pasien).
        var penjamin = await PenjaminLayanan.TentukanAsync(db, facilityId, pasien.Id, d.PenjaminPasienId, d.Penjamin);

        var awalan = $"RI-{DateTime.Now:yyMM}-";
        var urut = await db.RawatInap.CountAsync(r => r.FacilityId == facilityId && r.Nomor.StartsWith(awalan)) + 1;
        var ri = new RawatInap
        {
            FacilityId = facilityId, Nomor = $"{awalan}{urut:D4}", PasienId = pasien.Id, KamarId = kamar.Id, NomorBed = bed, DokterId = dokter?.Id,
            Penjamin = penjamin.Kategori, NamaPenjamin = penjamin.Nama, NoKartuPenjamin = penjamin.NomorKartu, AsalMasuk = d.AsalMasuk, KunjunganIgdId = d.KunjunganIgdId,
            KunjunganRawatJalanId = d.KunjunganRawatJalanId, DiagnosisMasuk = d.DiagnosisMasuk.Trim(),
        };
        ri.Segmen.Add(SegmenBaru(kamar, bed, ri.Masuk));
        ri.PeriodePenjamin.Add(new PeriodePenjaminInap
        {
            Kategori = penjamin.Kategori, Nama = penjamin.Nama, NomorKartu = penjamin.NomorKartu, PenjaminPasienId = penjamin.Id, Mulai = ri.Masuk,
            OlehNama = oleh.FindFirstValue(AppClaims.Name) ?? "",
        });
        ri.Catatan.Add(new CatatanInap
        {
            Jenis = "CPPT", Profesi = "Admisi", Keterangan = $"Masuk dari {d.AsalMasuk} ke {kamar.Nama} bed {bed}. Diagnosis masuk: {ri.DiagnosisMasuk}",
            OlehUserId = oleh.GetUserId(), OlehNama = oleh.FindFirstValue(AppClaims.Name) ?? "",
        });
        db.RawatInap.Add(ri);
        // Cloud ERP menghitung "Rawat Inap" sebagai kunjungan dan menambah jumlah pasien dokter DPJP.
        Outlet.Kiriman.Catat(db, "Rawat Inap", $"Admisi {ri.Nomor} {kamar.Nama} ({ri.Penjamin})",
            data: new(ri.Penjamin, kamar.Nama, dokter?.Nama, d.AsalMasuk, DateOnly.FromDateTime(ri.Masuk)));
        await db.SaveChangesAsync();
        return ri;
    }

    /// <summary>Segmen kamar baru dengan tarif per hari saat ini (snapshot; tarif kamar mengikuti Master Tarif pusat).</summary>
    public static SegmenKamar SegmenBaru(Kamar kamar, int bed, DateTime mulai) => new()
    {
        KamarId = kamar.Id, NamaKamar = kamar.Nama, Kelas = kamar.Kelas, KodeTarif = kamar.KodeTarif, TarifPerHari = kamar.TarifPerHari, NomorBed = bed, Mulai = mulai,
    };

    /// <summary>Jumlah hari rawat: selisih tanggal keluar dan masuk, minimal 1 hari.</summary>
    public static int HariRawat(DateTime masuk, DateTime keluar) => Math.Max(1, (keluar.Date - masuk.Date).Days);
}
