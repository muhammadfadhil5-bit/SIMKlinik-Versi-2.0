using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record DokterCabangDto(int Id, string? KodePusat, string Nama, string? Nik, string NomorStr, string? NomorSip, string? Spesialisasi, bool Aktif);
public record JadwalDto(int Id, int DokterId, string Dokter, bool DokterAktif, int PoliId, string Poli, int[] Hari, string JamMulai, string JamSelesai,
    int LamaSlotMenit, string[] Slot, bool Aktif);
public record JadwalRequest(int DokterId, int PoliId, [Required] int[] Hari,
    [Required, RegularExpression(@"^\d{2}[.:]\d{2}$", ErrorMessage = "Jam mulai format 08.00.")] string JamMulai,
    [Required, RegularExpression(@"^\d{2}[.:]\d{2}$", ErrorMessage = "Jam selesai format 12.00.")] string JamSelesai,
    [Range(5, 240, ErrorMessage = "Lama tiap pasien 5 sampai 240 menit.")] int LamaSlotMenit, bool Aktif = true);
public record LabRequest([Required, StringLength(150, MinimumLength = 2)] string Nama, [Range(0, 100_000_000)] decimal Harga,
    [StringLength(200)] string? Rujukan, bool Aktif = true);
public record TindakanRequest([StringLength(20)] string? Kode, [Required, StringLength(150, MinimumLength = 2)] string Nama,
    [Range(0, 100_000_000)] decimal Harga, bool Aktif = true);
public record KamarRequest([Required, StringLength(20, MinimumLength = 1)] string Kode, [Required, StringLength(100, MinimumLength = 2)] string Nama,
    [Required(ErrorMessage = "Pilih kelas kamar dari Master Tarif pusat."), StringLength(30)] string KodeTarif, [Range(1, 50)] int JumlahBed, bool Aktif = true);
public record KamarAdminDto(int Id, string Kode, string Nama, string Kelas, decimal TarifPerHari, int JumlahBed, int Terisi, bool Aktif, string? KodeTarif = null);
public record PoliTindakanRequest([Required] List<int> PoliIds);
public record KelasKamarDto(string Kode, string Nama, string Kelas, decimal TarifPerHari, decimal TarifBpjs);
public record ProfilDto(string Kode, string Nama, string? Alamat, string? Telepon, string Jenis, bool NamaDariPusat);
public record ProfilRequest([StringLength(300)] string? Alamat, [StringLength(30)] string? Telepon);
public record CetakDto(int LebarStrukMm, string UkuranLabel, string? KopStruk, string? CatatanKaki, bool CetakOtomatis);
public record CetakRequest([Range(58, 80)] int LebarStrukMm, [Required, RegularExpression(@"^\d{2,3}x\d{2,3}$", ErrorMessage = "Ukuran label format 50x30.")] string UkuranLabel,
    [StringLength(300)] string? KopStruk, [StringLength(300)] string? CatatanKaki, bool CetakOtomatis);
public record BackupDto(string Nama, long UkuranKb, DateTime Dibuat);
public record ObatMasterDto(int Id, string? KodePusat, string Nama, string Satuan, decimal Harga, int Stok, bool Aktif);

/// <summary>
/// Fitur ADMIN CABANG (satu per cabang). Semua data di-scope ke cabang akun yang login (FacilityId di token), jadi admin
/// tidak bisa melihat/mengubah cabang lain. Aksi penting dicatat di audit log.
/// Master obat dan master dokter TIDAK bisa diubah di sini: datangnya dari pusat (sinkron); admin hanya melihat dan mengatur jadwal dokter.
/// </summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController(AppDbContext db, IConfiguration config, IWebHostEnvironment env) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();
    private static readonly string[] NamaHari = ["Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu"];
    private static string Rp(decimal n) => "Rp" + n.ToString("#,0", System.Globalization.CultureInfo.GetCultureInfo("id-ID"));

    // ================= Master dokter (read-only, dari pusat) & master obat (read-only, dari pusat) =================

    [HttpGet("dokter")]
    public async Task<List<DokterCabangDto>> Dokter() =>
        await db.Dokter.AsNoTracking().Where(d => d.FacilityId == FacilityId).OrderByDescending(d => d.Aktif).ThenBy(d => d.Nama)
            .Select(d => new DokterCabangDto(d.Id, d.KodePusat, d.Nama, d.Nik, d.NomorStr, d.NomorSip, d.Spesialisasi, d.Aktif)).ToListAsync();

    [HttpGet("obat")]
    public async Task<List<ObatMasterDto>> Obat() => OutletAktif.Apotek
        ? await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId).OrderByDescending(o => o.Aktif).ThenBy(o => o.Nama)
            .Select(o => new ObatMasterDto(o.Id, o.KodePusat, o.Nama, o.Satuan, o.Harga, o.Stok, o.Aktif)).ToListAsync()
        : await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == FacilityId).OrderByDescending(o => o.Aktif).ThenBy(o => o.Nama)
            .Select(o => new ObatMasterDto(o.Id, o.KodePusat, o.Nama, o.Satuan, o.Harga, o.Stok, o.Aktif)).ToListAsync();

    // ================= Jadwal praktik dokter =================

    private static JadwalDto KeDto(JadwalPraktik j) => new(j.Id, j.DokterId, j.Dokter?.Nama ?? "", j.Dokter?.Aktif ?? false, j.PoliId, j.Poli?.Nama ?? "",
        [.. j.Hari.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)], j.JamMulai, j.JamSelesai, j.LamaSlotMenit,
        j.Slot.Split(',', StringSplitOptions.RemoveEmptyEntries), j.Aktif);

    private static string Ringkas(JadwalPraktik j) =>
        $"{string.Join("/", j.Hari.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(h => NamaHari[int.Parse(h)]))} {j.JamMulai}-{j.JamSelesai} ({j.LamaSlotMenit} mnt){(j.Aktif ? "" : " nonaktif")}";

    [HttpGet("jadwal")]
    public async Task<List<JadwalDto>> DaftarJadwal() =>
        (await db.JadwalPraktik.AsNoTracking().Include(j => j.Dokter).Include(j => j.Poli).Where(j => j.FacilityId == FacilityId)
            .OrderBy(j => j.Poli!.Nama).ThenBy(j => j.Dokter!.Nama).ToListAsync()).Select(KeDto).ToList();

    /// <summary>Periksa isian jadwal dan buat slotnya; galat = pesan untuk petugas.</summary>
    private async Task<(string? Galat, List<string> Slot, string Hari)> PeriksaJadwalAsync(JadwalRequest input, int? kecualiId)
    {
        var dokter = await db.Dokter.AsNoTracking().FirstOrDefaultAsync(d => d.Id == input.DokterId && d.FacilityId == FacilityId);
        if (dokter is null) return ("Dokter tidak ditemukan di cabang ini.", [], "");
        if (!dokter.Aktif && input.Aktif) return ("Dokter ini nonaktif di master pusat, jadi tidak bisa diberi jadwal aktif.", [], "");
        if (!await db.Poli.AnyAsync(p => p.Id == input.PoliId && p.FacilityId == FacilityId && p.Aktif)) return ("Poli tidak ditemukan atau nonaktif.", [], "");
        var hari = input.Hari.Distinct().Order().ToList();
        if (hari.Count == 0 || hari.Any(h => h is < 0 or > 6)) return ("Pilih minimal satu hari praktik.", [], "");
        var slot = SlotJam.Buat(input.JamMulai, input.JamSelesai, input.LamaSlotMenit);
        if (slot.Count == 0) return ("Jam selesai harus setelah jam mulai dan cukup untuk minimal satu pasien.", [], "");
        if (slot.Count > 60) return ("Terlalu banyak slot (maksimal 60). Perbesar lama tiap pasien.", [], "");
        // Dokter yang sama tidak boleh punya dua jadwal aktif yang bentrok di hari yang sama (walau beda poli).
        SlotJam.CobaBaca(input.JamMulai, out var mulai); SlotJam.CobaBaca(input.JamSelesai, out var selesai);
        if (input.Aktif)
        {
            var lain = await db.JadwalPraktik.AsNoTracking().Include(j => j.Poli)
                .Where(j => j.DokterId == input.DokterId && j.FacilityId == FacilityId && j.Aktif && j.Id != kecualiId).ToListAsync();
            foreach (var j in lain)
            {
                if (!j.Hari.Split(',').Select(int.Parse).Intersect(hari).Any()) continue;
                if (SlotJam.CobaBaca(j.JamMulai, out var m2) && SlotJam.CobaBaca(j.JamSelesai, out var s2) && mulai < s2 && m2 < selesai)
                    return ($"Bentrok dengan jadwal {dokter.Nama} di {j.Poli?.Nama} ({j.JamMulai}-{j.JamSelesai}).", [], "");
            }
        }
        return (null, slot, string.Join(",", hari));
    }

    [HttpPost("jadwal")]
    public async Task<ActionResult<JadwalDto>> TambahJadwal(JadwalRequest input)
    {
        var (galat, slot, hari) = await PeriksaJadwalAsync(input, null);
        if (galat is not null) return BadRequest(galat);
        var j = new JadwalPraktik
        {
            FacilityId = FacilityId, DokterId = input.DokterId, PoliId = input.PoliId, Hari = hari, Slot = string.Join(",", slot),
            JamMulai = slot[0], JamSelesai = input.JamSelesai.Replace(':', '.'), LamaSlotMenit = input.LamaSlotMenit, Aktif = input.Aktif,
        };
        db.JadwalPraktik.Add(j);
        await db.SaveChangesAsync();
        await db.Entry(j).Reference(x => x.Dokter).LoadAsync();
        await db.Entry(j).Reference(x => x.Poli).LoadAsync();
        Audit.Catat(db, User, "Jadwal Dokter", $"Jadwal {j.Dokter!.Nama} - {j.Poli!.Nama}", "Jadwal baru", null, Ringkas(j), konteks: "JDW", refId: j.Id);
        await db.SaveChangesAsync();
        return KeDto(j);
    }

    [HttpPut("jadwal/{id:int}")]
    public async Task<ActionResult<JadwalDto>> UbahJadwal(int id, JadwalRequest input)
    {
        var j = await db.JadwalPraktik.Include(x => x.Dokter).Include(x => x.Poli).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (j is null) return NotFound("Jadwal tidak ditemukan.");
        var (galat, slot, hari) = await PeriksaJadwalAsync(input, id);
        if (galat is not null) return BadRequest(galat);
        var lama = $"{j.Poli?.Nama}: {Ringkas(j)}";
        j.DokterId = input.DokterId; j.PoliId = input.PoliId; j.Hari = hari; j.Slot = string.Join(",", slot);
        j.JamMulai = slot[0]; j.JamSelesai = input.JamSelesai.Replace(':', '.'); j.LamaSlotMenit = input.LamaSlotMenit; j.Aktif = input.Aktif;
        await db.SaveChangesAsync();
        await db.Entry(j).Reference(x => x.Dokter).LoadAsync();
        await db.Entry(j).Reference(x => x.Poli).LoadAsync();
        Audit.Catat(db, User, "Jadwal Dokter", $"Jadwal {j.Dokter!.Nama}", "Jadwal", lama, $"{j.Poli!.Nama}: {Ringkas(j)}", konteks: "JDW", refId: j.Id);
        await db.SaveChangesAsync();
        return KeDto(j);
    }

    [HttpDelete("jadwal/{id:int}")]
    public async Task<IActionResult> HapusJadwal(int id)
    {
        var j = await db.JadwalPraktik.Include(x => x.Dokter).Include(x => x.Poli).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (j is null) return NotFound("Jadwal tidak ditemukan.");
        Audit.Catat(db, User, "Jadwal Dokter", $"Jadwal {j.Dokter?.Nama} - {j.Poli?.Nama}", "Jadwal dihapus", Ringkas(j), null, konteks: "JDW", refId: j.Id);
        db.JadwalPraktik.Remove(j);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ================= Pemeriksaan lab, tindakan, kamar (CRUD; "hapus" = nonaktifkan agar riwayat tetap utuh) =================

    [HttpGet("lab")]
    public async Task<List<PemeriksaanLab>> Lab() =>
        await db.PemeriksaanLab.AsNoTracking().Where(l => l.FacilityId == FacilityId).OrderByDescending(l => l.Aktif).ThenBy(l => l.Nama).ToListAsync();

    [HttpPost("lab")]
    public async Task<ActionResult<PemeriksaanLab>> TambahLab(LabRequest input)
    {
        if (await db.PemeriksaanLab.AnyAsync(l => l.FacilityId == FacilityId && l.Nama == input.Nama.Trim())) return Conflict("Nama pemeriksaan sudah ada.");
        var l = new PemeriksaanLab { FacilityId = FacilityId, Nama = input.Nama.Trim(), Harga = input.Harga, Rujukan = input.Rujukan?.Trim(), Aktif = input.Aktif };
        db.PemeriksaanLab.Add(l);
        Audit.Catat(db, User, "Master Lab", $"Lab {l.Nama}", "Data baru", null, $"{Rp(l.Harga)} · {l.Rujukan}");
        await db.SaveChangesAsync();
        return l;
    }

    [HttpPut("lab/{id:int}")]
    public async Task<ActionResult<PemeriksaanLab>> UbahLab(int id, LabRequest input)
    {
        var l = await db.PemeriksaanLab.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (l is null) return NotFound("Pemeriksaan tidak ditemukan.");
        if (await db.PemeriksaanLab.AnyAsync(x => x.FacilityId == FacilityId && x.Nama == input.Nama.Trim() && x.Id != id)) return Conflict("Nama pemeriksaan sudah ada.");
        CatatUbah("Master Lab", $"Lab {l.Nama}", [("Nama", l.Nama, input.Nama.Trim()), ("Harga", Rp(l.Harga), Rp(input.Harga)),
            ("Nilai rujukan", l.Rujukan, input.Rujukan?.Trim()), ("Status", l.Aktif ? "Aktif" : "Nonaktif", input.Aktif ? "Aktif" : "Nonaktif")]);
        l.Nama = input.Nama.Trim(); l.Harga = input.Harga; l.Rujukan = input.Rujukan?.Trim(); l.Aktif = input.Aktif;
        await db.SaveChangesAsync();
        return l;
    }

    // GET /api/admin/tindakan  -> termasuk konteks layanan (dari pusat) dan poli yang dipetakan (poli: [{ tindakanMedisId, poliId }])
    [HttpGet("tindakan")]
    public async Task<List<TindakanMedis>> Tindakan() =>
        await db.TindakanMedis.AsNoTracking().Include(t => t.Poli).Where(t => t.FacilityId == FacilityId).OrderByDescending(t => t.Aktif).ThenBy(t => t.Nama).ToListAsync();

    // PUT /api/admin/tindakan/5/poli  -> Admin cabang memetakan tindakan ke poli (satu tindakan bisa beberapa poli). Hanya tindakan rawat jalan.
    [HttpPut("tindakan/{id:int}/poli")]
    public async Task<ActionResult<TindakanMedis>> PoliTindakan(int id, PoliTindakanRequest input)
    {
        var t = await db.TindakanMedis.Include(x => x.Poli).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (t is null) return NotFound("Tindakan tidak ditemukan.");
        var poli = await db.Poli.Where(p => p.FacilityId == FacilityId).ToDictionaryAsync(p => p.Id, p => p.Nama);
        var baru = input.PoliIds.Distinct().ToList();
        if (baru.Any(p => !poli.ContainsKey(p))) return BadRequest("Ada poli yang tidak terdaftar di cabang ini.");
        if (baru.Count > 0 && !KonteksTindakan.Berlaku(t.Konteks, "RJ")) return BadRequest($"{t.Nama} tidak berlaku di rawat jalan (konteks diatur pusat), jadi tidak bisa dipetakan ke poli.");
        string Teks(IEnumerable<int> ids) => string.Join(", ", ids.Select(i => poli.GetValueOrDefault(i, "?")).Order());
        var lama = t.Poli.Select(p => p.PoliId).ToList();
        if (Teks(lama) != Teks(baru)) Audit.Catat(db, User, "Master Tindakan", $"Tindakan {t.Nama}", "Poli", Teks(lama), Teks(baru));
        t.Poli.Clear();
        foreach (var p in baru) t.Poli.Add(new TindakanPoli { TindakanMedisId = t.Id, PoliId = p });
        t.PoliDiaturAdmin = true;   // pemetaan otomatis tidak menimpa lagi
        await db.SaveChangesAsync();
        return t;
    }

    [HttpPost("tindakan")]
    public async Task<ActionResult<TindakanMedis>> TambahTindakan(TindakanRequest input)
    {
        // Jenis tindakan dan tarifnya ditetapkan pusat (Master Tarif kategori Tindakan) supaya tarif & jasa medis seragam antar cabang.
        if (!OutletAktif.Gabungan)
            return BadRequest("Tindakan baru ditambahkan di Master Tarif pusat (kategori Tindakan). Cabang hanya bisa mengaktifkan/menonaktifkan.");
        if (await db.TindakanMedis.AnyAsync(t => t.FacilityId == FacilityId && t.Nama == input.Nama.Trim())) return Conflict("Nama tindakan sudah ada.");
        var t = new TindakanMedis { FacilityId = FacilityId, Kode = input.Kode?.Trim(), Nama = input.Nama.Trim(), Harga = input.Harga, Aktif = input.Aktif };
        db.TindakanMedis.Add(t);
        Audit.Catat(db, User, "Master Tindakan", $"Tindakan {t.Nama}", "Data baru", null, $"{t.Kode} · {Rp(t.Harga)}");
        await db.SaveChangesAsync();
        return t;
    }

    [HttpPut("tindakan/{id:int}")]
    public async Task<ActionResult<TindakanMedis>> UbahTindakan(int id, TindakanRequest input)
    {
        var t = await db.TindakanMedis.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (t is null) return NotFound("Tindakan tidak ditemukan.");
        if (t.KodeTarif is not null)
        {
            // Tindakan dari tarif pusat: nama, kode, dan harga mengikuti pusat; cabang hanya mengatur aktif/nonaktif.
            if (t.Aktif != input.Aktif) Audit.Catat(db, User, "Master Tindakan", $"Tindakan {t.Nama}", "Status", t.Aktif ? "Aktif" : "Nonaktif", input.Aktif ? "Aktif" : "Nonaktif");
            t.Aktif = input.Aktif;
            await db.SaveChangesAsync();
            return t;
        }
        if (await db.TindakanMedis.AnyAsync(x => x.FacilityId == FacilityId && x.Nama == input.Nama.Trim() && x.Id != id)) return Conflict("Nama tindakan sudah ada.");
        CatatUbah("Master Tindakan", $"Tindakan {t.Nama}", [("Kode ICD-9", t.Kode, input.Kode?.Trim()), ("Nama", t.Nama, input.Nama.Trim()),
            ("Harga", Rp(t.Harga), Rp(input.Harga)), ("Status", t.Aktif ? "Aktif" : "Nonaktif", input.Aktif ? "Aktif" : "Nonaktif")]);
        t.Kode = input.Kode?.Trim(); t.Nama = input.Nama.Trim(); t.Harga = input.Harga; t.Aktif = input.Aktif;
        await db.SaveChangesAsync();
        return t;
    }

    private async Task<Dictionary<int, int>> TerisiAsync() =>
        await db.RawatInap.Where(r => r.FacilityId == FacilityId && r.Status == StatusInap.Dirawat).GroupBy(r => r.KamarId)
            .Select(g => new { g.Key, Jumlah = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Jumlah);

    [HttpGet("kamar")]
    public async Task<List<KamarAdminDto>> Kamar()
    {
        var terisi = await TerisiAsync();
        return (await db.Kamar.AsNoTracking().Where(k => k.FacilityId == FacilityId).OrderByDescending(k => k.Aktif).ThenBy(k => k.Kode).ToListAsync())
            .Select(k => new KamarAdminDto(k.Id, k.Kode, k.Nama, k.Kelas, k.TarifPerHari, k.JumlahBed, terisi.GetValueOrDefault(k.Id), k.Aktif, k.KodeTarif)).ToList();
    }

    // GET /api/admin/kelas-kamar  -> kelas kamar & tarif per hari dari Master Tarif pusat (pilihan saat menambah kamar)
    [HttpGet("kelas-kamar")]
    public async Task<List<KelasKamarDto>> KelasKamar() =>
        await db.TarifPusat.AsNoTracking().Where(t => t.FacilityId == FacilityId && t.Aktif && t.Kategori == KategoriTarif.Kamar).OrderByDescending(t => t.Harga)
            .Select(t => new KelasKamarDto(t.Kode, t.Nama, t.KelasKamar ?? t.Nama, t.Harga, t.TarifBpjs)).ToListAsync();

    private Task<TarifPusat?> TarifKamarAsync(string kode) =>
        db.TarifPusat.AsNoTracking().FirstOrDefaultAsync(t => t.FacilityId == FacilityId && t.Aktif && t.Kategori == KategoriTarif.Kamar && t.Kode == kode.Trim());

    [HttpPost("kamar")]
    public async Task<ActionResult<KamarAdminDto>> TambahKamar(KamarRequest input)
    {
        if (!(await db.Facility.AnyAsync(f => f.Id == FacilityId && f.Kode == DemoSeeder.KodeKlinikUtama)) && !OutletAktif.Gabungan)
            return BadRequest("Cabang ini tidak melayani rawat inap.");
        if (await db.Kamar.AnyAsync(k => k.FacilityId == FacilityId && k.Kode == input.Kode.Trim())) return Conflict("Kode kamar sudah ada.");
        // Kelas & tarif per hari dari Master Tarif pusat; cabang mengatur kamar fisik (kode, nama, jumlah bed).
        var tk = await TarifKamarAsync(input.KodeTarif);
        if (tk is null) return BadRequest("Kelas kamar tidak ada di Master Tarif pusat. Minta pusat menambahkan tarif kategori Kamar.");
        var k = new Kamar { FacilityId = FacilityId, Kode = input.Kode.Trim(), Nama = input.Nama.Trim(), Kelas = tk.KelasKamar ?? tk.Nama, KodeTarif = tk.Kode, TarifPerHari = tk.Harga, JumlahBed = input.JumlahBed, Aktif = input.Aktif };
        db.Kamar.Add(k);
        Audit.Catat(db, User, "Master Kamar", $"Kamar {k.Kode}", "Data baru", null, $"{k.Nama} · {k.Kelas} · {Rp(k.TarifPerHari)}/hari · {k.JumlahBed} bed");
        await db.SaveChangesAsync();
        return new KamarAdminDto(k.Id, k.Kode, k.Nama, k.Kelas, k.TarifPerHari, k.JumlahBed, 0, k.Aktif, k.KodeTarif);
    }

    [HttpPut("kamar/{id:int}")]
    public async Task<ActionResult<KamarAdminDto>> UbahKamar(int id, KamarRequest input)
    {
        var k = await db.Kamar.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (k is null) return NotFound("Kamar tidak ditemukan.");
        if (await db.Kamar.AnyAsync(x => x.FacilityId == FacilityId && x.Kode == input.Kode.Trim() && x.Id != id)) return Conflict("Kode kamar sudah ada.");
        var terisi = (await TerisiAsync()).GetValueOrDefault(id);
        if (input.JumlahBed < terisi) return Conflict($"Kamar ini sedang terisi {terisi} pasien; jumlah bed tidak boleh kurang dari itu.");
        if (!input.Aktif && terisi > 0) return Conflict("Kamar yang sedang terisi tidak bisa dinonaktifkan. Pindahkan pasien dulu.");
        var tk = await TarifKamarAsync(input.KodeTarif);
        if (tk is null) return BadRequest("Kelas kamar tidak ada di Master Tarif pusat.");
        var kelas = tk.KelasKamar ?? tk.Nama;
        // Pasien yang sedang dirawat tetap memakai tarif segmen saat masuk; tarif baru berlaku untuk segmen berikutnya.
        CatatUbah("Master Kamar", $"Kamar {k.Kode}", [("Kode", k.Kode, input.Kode.Trim()), ("Nama", k.Nama, input.Nama.Trim()), ("Kelas", k.Kelas, kelas),
            ("Tarif per hari", Rp(k.TarifPerHari), Rp(tk.Harga)), ("Jumlah bed", k.JumlahBed.ToString(), input.JumlahBed.ToString()),
            ("Status", k.Aktif ? "Aktif" : "Nonaktif", input.Aktif ? "Aktif" : "Nonaktif")]);
        k.Kode = input.Kode.Trim(); k.Nama = input.Nama.Trim(); k.Kelas = kelas; k.KodeTarif = tk.Kode; k.TarifPerHari = tk.Harga; k.JumlahBed = input.JumlahBed; k.Aktif = input.Aktif;
        await db.SaveChangesAsync();
        return new KamarAdminDto(k.Id, k.Kode, k.Nama, k.Kelas, k.TarifPerHari, k.JumlahBed, terisi, k.Aktif, k.KodeTarif);
    }

    /// <summary>Satu baris audit per kolom yang benar-benar berubah.</summary>
    private void CatatUbah(string modul, string objek, (string Kolom, string? Lama, string? Baru)[] kolom)
    {
        foreach (var (nama, lama, baru) in kolom.Where(k => (k.Lama ?? "") != (k.Baru ?? "")))
            Audit.Catat(db, User, modul, objek, nama, lama, baru);
    }

    // ================= Profil outlet & pengaturan cetak =================

    [HttpGet("profil")]
    public async Task<ProfilDto> Profil()
    {
        var f = await db.Facility.AsNoTracking().FirstAsync(x => x.Id == FacilityId);
        return new ProfilDto(f.Kode, f.Nama, f.Alamat, f.Telepon, OutletAktif.Apotek ? "Apotek" : "Klinik", !OutletAktif.Gabungan);
    }

    /// <summary>Alamat dan telepon diatur admin cabang. Nama cabang mengikuti data cabang di pusat (dikelola SuperAdmin).</summary>
    [HttpPut("profil")]
    public async Task<ActionResult<ProfilDto>> UbahProfil(ProfilRequest input)
    {
        var f = await db.Facility.FirstAsync(x => x.Id == FacilityId);
        CatatUbah("Profil Outlet", $"Cabang {f.Kode}", [("Alamat", f.Alamat, input.Alamat?.Trim()), ("Telepon", f.Telepon, input.Telepon?.Trim())]);
        f.Alamat = string.IsNullOrWhiteSpace(input.Alamat) ? null : input.Alamat.Trim();
        f.Telepon = string.IsNullOrWhiteSpace(input.Telepon) ? null : input.Telepon.Trim();
        await db.SaveChangesAsync();
        return await Profil();
    }

    [HttpPut("cetak")]
    public async Task<ActionResult<CetakDto>> UbahCetak(CetakRequest input)
    {
        if (input.LebarStrukMm is not (58 or 80)) return BadRequest("Lebar kertas struk 58 atau 80 mm.");
        var p = await db.PengaturanCetak.FirstOrDefaultAsync(x => x.FacilityId == FacilityId);
        if (p is null) { p = new PengaturanCetak { FacilityId = FacilityId }; db.PengaturanCetak.Add(p); }
        CatatUbah("Pengaturan Cetak", $"Cabang {FacilityId}", [("Lebar struk", $"{p.LebarStrukMm} mm", $"{input.LebarStrukMm} mm"), ("Ukuran label", p.UkuranLabel, input.UkuranLabel),
            ("Kop struk", p.KopStruk, input.KopStruk?.Trim()), ("Catatan kaki", p.CatatanKaki, input.CatatanKaki?.Trim()),
            ("Cetak otomatis", p.CetakOtomatis ? "Ya" : "Tidak", input.CetakOtomatis ? "Ya" : "Tidak")]);
        p.LebarStrukMm = input.LebarStrukMm; p.UkuranLabel = input.UkuranLabel; p.KopStruk = input.KopStruk?.Trim(); p.CatatanKaki = input.CatatanKaki?.Trim();
        p.CetakOtomatis = input.CetakOtomatis;
        await db.SaveChangesAsync();
        return new CetakDto(p.LebarStrukMm, p.UkuranLabel, p.KopStruk, p.CatatanKaki, p.CetakOtomatis);
    }

    // ================= Backup database cabang =================

    private string FolderBackup => Path.Combine(env.ContentRootPath, "backup");

    [HttpGet("backup")]
    public List<BackupDto> DaftarBackup() =>
        !Directory.Exists(FolderBackup) ? [] : [.. new DirectoryInfo(FolderBackup).GetFiles("*.sql").OrderByDescending(f => f.CreationTime)
            .Select(f => new BackupDto(f.Name, Math.Max(1, f.Length / 1024), f.CreationTime))];

    /// <summary>
    /// Backup database CABANG INI (tiap cabang punya database sendiri di server lokalnya) memakai mysqldump, disimpan di folder
    /// "backup" server lokal. Tidak dikirim ke VPS. Di mode gabungan (semua cabang satu database) ditolak supaya data cabang lain tidak ikut.
    /// </summary>
    [HttpPost("backup")]
    public async Task<ActionResult<BackupDto>> BuatBackup()
    {
        if (OutletAktif.Gabungan) return BadRequest("Backup per cabang hanya tersedia di server lokal cabang (mode outlet).");
        var cs = new MySqlConnectionStringBuilder(config.GetConnectionString("Default") ?? "");
        var mysqldump = CariMysqldump();
        if (mysqldump is null) return StatusCode(500, "Program mysqldump tidak ditemukan. Isi pengaturan Backup:Mysqldump di appsettings.");
        Directory.CreateDirectory(FolderBackup);
        var nama = $"{cs.Database}_{DateTime.Now:yyyyMMdd_HHmmss}.sql";
        var tujuan = Path.Combine(FolderBackup, nama);

        var psi = new ProcessStartInfo(mysqldump)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var a in new[] { $"--host={cs.Server}", $"--port={cs.Port}", $"--user={cs.UserID}", "--single-transaction", "--routines", "--default-character-set=utf8mb4", $"--result-file={tujuan}", cs.Database })
            psi.ArgumentList.Add(a);
        // Password lewat variabel lingkungan supaya tidak terlihat di daftar proses.
        if (!string.IsNullOrEmpty(cs.Password)) psi.Environment["MYSQL_PWD"] = cs.Password;
        using var proses = Process.Start(psi)!;
        var galat = await proses.StandardError.ReadToEndAsync();
        await proses.WaitForExitAsync();
        if (proses.ExitCode != 0 || !System.IO.File.Exists(tujuan))
            return StatusCode(500, $"Backup gagal: {galat.Trim()}");

        var info = new FileInfo(tujuan);
        Audit.Catat(db, User, "Backup", $"Database {cs.Database}", "Backup dibuat", null, $"{nama} ({Math.Max(1, info.Length / 1024)} KB)");
        await db.SaveChangesAsync();
        return new BackupDto(nama, Math.Max(1, info.Length / 1024), info.CreationTime);
    }

    [HttpGet("backup/{nama}")]
    public IActionResult UnduhBackup(string nama)
    {
        // Hanya nama file di folder backup (tanpa garis miring / ..), supaya tidak bisa membaca file lain di server.
        if (nama != Path.GetFileName(nama) || !nama.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)) return BadRequest("Nama file tidak valid.");
        var jalur = Path.Combine(FolderBackup, nama);
        if (!System.IO.File.Exists(jalur)) return NotFound("File backup tidak ditemukan.");
        Audit.Catat(db, User, "Backup", $"File {nama}", "Backup diunduh", null, nama);
        db.SaveChanges();
        return PhysicalFile(jalur, "application/sql", nama);
    }

    private string? CariMysqldump()
    {
        var atur = config["Backup:Mysqldump"];
        if (!string.IsNullOrWhiteSpace(atur) && System.IO.File.Exists(atur)) return atur;
        // Laragon: C:\laragon\bin\mysql\<versi>\bin\. Database klinik memakai MariaDB, jadi utamakan mariadb-dump versi terbaru;
        // mysqldump MySQL 8 gagal ke MariaDB (tabel COLUMN_STATISTICS tidak ada).
        var laragon = @"C:\laragon\bin\mysql";
        if (!Directory.Exists(laragon)) return null;
        var folder = Directory.GetDirectories(laragon)
            .OrderByDescending(d => Path.GetFileName(d).StartsWith("mariadb", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(d => Version.TryParse(System.Text.RegularExpressions.Regex.Match(Path.GetFileName(d), @"\d+(\.\d+)+").Value, out var v) ? v : new Version(0, 0));
        foreach (var d in folder)
            foreach (var exe in new[] { "mariadb-dump.exe", "mysqldump.exe" })
            {
                var kandidat = Path.Combine(d, "bin", exe);
                if (System.IO.File.Exists(kandidat)) return kandidat;
            }
        return null;
    }

    // ================= Audit log cabang =================

    [HttpGet("audit")]
    public async Task<List<AuditLogDto>> AuditLog([FromQuery] string? modul) =>
        await db.AuditLog.AsNoTracking().Where(a => a.FacilityId == FacilityId && (modul == null || a.Modul == modul))
            .OrderByDescending(a => a.Id).Take(300)
            .Select(a => new AuditLogDto(a.Id, a.Waktu, a.OlehNama, a.Modul, a.Objek, a.Kolom, a.NilaiLama, a.NilaiBaru, a.Alasan)).ToListAsync();
}

/// <summary>Pengaturan cetak dibaca semua petugas (halaman cetak struk/tiket), diubah admin cabang lewat /api/admin/cetak.</summary>
[ApiController]
[Route("api/pengaturan-cetak")]
[Authorize]
public class PengaturanCetakController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<CetakDto> Ambil()
    {
        var p = await db.PengaturanCetak.AsNoTracking().FirstOrDefaultAsync(x => x.FacilityId == User.GetFacilityId()) ?? new PengaturanCetak();
        return new CetakDto(p.LebarStrukMm, p.UkuranLabel, p.KopStruk, p.CatatanKaki, p.CetakOtomatis);
    }
}
