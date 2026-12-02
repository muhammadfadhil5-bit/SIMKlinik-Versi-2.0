using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record IgdDto(int Id, string Nomor, DateOnly Tanggal, DateTime Datang, int PasienId, string Nama, string Rm, string? Alergi, string Penjamin,
    string? CaraDatang, string KeluhanUtama, string? Triase, string? Tensi, string? Nadi, string? Napas, string? Suhu, string? SpO2, string? Gcs,
    int? DokterId, string? Dokter, string? Anamnesis, string? Tindakan, string? Terapi, string? DiagnosisKerja, string? Disposisi,
    string? CatatanDisposisi, int? RawatInapId, string Status, decimal Biaya, decimal DibayarPasien, string? MetodeBayar,
    bool PasienBelumLengkap = false, string? JenisKelamin = null, decimal BiayaObat = 0, decimal BiayaTindakan = 0, decimal BiayaLab = 0,
    string? NamaPenjamin = null, decimal DitanggungPenjamin = 0);
public record IgdBaruRequest(int PasienId, [Required, StringLength(50)] string Penjamin, [StringLength(50)] string? CaraDatang,
    [Required(ErrorMessage = "Isi keluhan utama."), StringLength(500)] string KeluhanUtama, int? PenjaminPasienId = null);
/// <summary>Pasien baru yang datang gawat darurat: cukup nama (boleh kosong = tanpa identitas), jenis kelamin, perkiraan umur.</summary>
public record IgdDaruratRequest(
    [StringLength(150)] string? Nama,
    [Required(ErrorMessage = "Pilih jenis kelamin."), RegularExpression("^[LP]$", ErrorMessage = "Jenis kelamin L atau P.")] string JenisKelamin,
    [Range(0, 120, ErrorMessage = "Perkiraan umur 0 sampai 120 tahun.")] int PerkiraanUmur,
    [Required, StringLength(50)] string Penjamin, [StringLength(50)] string? CaraDatang,
    [Required(ErrorMessage = "Isi keluhan utama."), StringLength(500)] string KeluhanUtama);
public record TriaseRequest([Required, RegularExpression("^(MERAH|KUNING|HIJAU|HITAM)$")] string Triase,
    [StringLength(20)] string? Tensi, [StringLength(20)] string? Nadi, [StringLength(20)] string? Napas,
    [StringLength(20)] string? Suhu, [StringLength(20)] string? SpO2, [StringLength(20)] string? Gcs,
    [StringLength(200)] string? Alergi = null);
public record PenangananRequest(int? DokterId, [StringLength(1000)] string? Anamnesis, [StringLength(1000)] string? Tindakan,
    [StringLength(1000)] string? Terapi, [StringLength(200)] string? DiagnosisKerja);
public record DisposisiRequest([Required, RegularExpression("^(PULANG|RAWAT_INAP|RUJUK|MENINGGAL)$")] string Disposisi,
    [StringLength(500)] string? Catatan, int? KamarId, int? PenjaminPasienId = null, [StringLength(30)] string? PenjaminKategori = null);
public record BayarLayananRequest([StringLength(50)] string? Metode, List<BarisBayarInput>? Pembayaran = null);
public record CatatanIgdDto(long Id, DateTime Waktu, string Profesi, string OlehNama, string? Tensi, string? Nadi, string? Napas,
    string? Suhu, string? SpO2, string? Gcs, string? Tindakan, string? Keterangan);
public record CatatanIgdRequest([StringLength(20)] string? Tensi, [StringLength(20)] string? Nadi, [StringLength(20)] string? Napas,
    [StringLength(20)] string? Suhu, [StringLength(20)] string? SpO2, [StringLength(20)] string? Gcs,
    [StringLength(500)] string? Tindakan, [StringLength(1000)] string? Keterangan);

/// <summary>
/// Instalasi Gawat Darurat (versi dasar): daftar cepat → triase (MERAH/KUNING/HIJAU/HITAM) + tanda vital →
/// penanganan dokter → disposisi (pulang, rawat inap, rujuk, meninggal) → bayar di kasir.
/// Setiap kunjungan IGD dikirim ke cloud ERP sebagai kunjungan; pembayarannya masuk jurnal pendapatan.
/// </summary>
[ApiController]
[Route("api/igd")]
[Authorize(Roles = PeranLihat)]
public class IgdController(AppDbContext db, RawatInapService rawatInap) : ControllerBase
{
    private const string PeranLihat = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.Dokter},{Roles.Kasir},{Roles.KepalaKlinik}";
    private int FacilityId => User.GetFacilityId();

    private static IgdDto KeDto(KunjunganIgd i) => new(i.Id, i.Nomor, i.Tanggal, i.Datang, i.PasienId, i.Pasien?.Nama ?? "", i.Pasien?.NoRm ?? "",
        i.Pasien?.Alergi, i.Penjamin, i.CaraDatang, i.KeluhanUtama, i.Triase, i.Tensi, i.Nadi, i.Napas, i.Suhu, i.SpO2, i.Gcs,
        i.DokterId, i.Dokter?.Nama, i.Anamnesis, i.Tindakan, i.Terapi, i.DiagnosisKerja, i.Disposisi, i.CatatanDisposisi, i.RawatInapId,
        i.Status, i.Biaya, i.DibayarPasien, i.MetodeBayar, i.Pasien?.DataBelumLengkap ?? false, i.Pasien?.JenisKelamin, i.BiayaObat, i.BiayaTindakan, i.BiayaLab,
        i.NamaPenjamin ?? i.Penjamin, i.DitanggungPenjamin);

    private IQueryable<KunjunganIgd> IgdSaya => db.KunjunganIgd.Include(i => i.Pasien).Include(i => i.Dokter).Where(i => i.FacilityId == FacilityId);

    // GET /api/igd  -> pasien IGD yang belum selesai + yang selesai hari ini (triase merah paling atas)
    [HttpGet]
    public async Task<List<IgdDto>> Daftar()
    {
        var hariIni = KunjunganService.HariIni;
        var daftar = await IgdSaya.AsNoTracking().Where(i => i.Status != StatusIgd.Selesai || i.Tanggal == hariIni).ToListAsync();
        string[] urutan = ["MERAH", "KUNING", "HIJAU", "HITAM"];
        return daftar.OrderBy(i => i.Status == StatusIgd.Selesai)
            .ThenBy(i => i.Triase is null ? -1 : Array.IndexOf(urutan, i.Triase))
            .ThenBy(i => i.Datang).Select(KeDto).ToList();
    }

    // POST /api/igd  -> daftar cepat pasien IGD
    [HttpPost]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<IgdDto>> Daftar(IgdBaruRequest input)
    {
        var pasien = await db.Pasien.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.PasienId && p.FacilityId == FacilityId);
        if (pasien is null) return BadRequest("Pasien tidak ditemukan.");

        // Penjamin episode IGD: penjamin milik pasien yang dipilih (atau kategori Umum/BPJS/Asuransi seperti alur lama).
        PilihanPenjamin penjamin;
        try { penjamin = await PenjaminLayanan.TentukanAsync(db, FacilityId, pasien.Id, input.PenjaminPasienId, input.Penjamin); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        await using var tx = await db.Database.BeginTransactionAsync();
        var igd = await TambahIgdAsync(pasien.Id, penjamin.Kategori, input.CaraDatang, input.KeluhanUtama);
        igd.NamaPenjamin = penjamin.Nama; igd.NoKartuPenjamin = penjamin.NomorKartu;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        igd.Pasien = pasien;
        return StatusCode(201, KeDto(igd));
    }

    // POST /api/igd/darurat  -> pasien yang BELUM PERNAH terdaftar: buat data pasien minimal + kunjungan IGD sekaligus.
    // Prinsip IGD "tolong dulu, data menyusul": NIK dan HP boleh kosong, tanggal lahir dari perkiraan umur.
    // Pasien ditandai DataBelumLengkap dan muncul sebagai pengingat di menu Pendaftaran sampai datanya dilengkapi.
    [HttpPost("darurat")]
    [Authorize(Roles = $"{Roles.Pendaftaran},{Roles.Perawat},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<IgdDto>> DaftarDarurat(IgdDaruratRequest input)
    {
        var sekarang = DateTime.Now;
        var nama = input.Nama?.Trim();
        if (string.IsNullOrEmpty(nama))
            nama = $"{(input.JenisKelamin == "L" ? "Tn. X" : "Ny. X")} ({sekarang:dd-MM HH.mm})";  // tanpa identitas, mis. "Tn. X (29-11 14.05)"

        await using var tx = await db.Database.BeginTransactionAsync();
        var pasien = new Pasien
        {
            FacilityId = FacilityId, NoRm = "TMP-" + Guid.NewGuid().ToString("N")[..12], Nama = nama, Nik = null, NoHp = "",
            TanggalLahir = DateOnly.FromDateTime(sekarang.AddYears(-input.PerkiraanUmur)), JenisKelamin = input.JenisKelamin,
            DataBelumLengkap = true,
        };
        db.Pasien.Add(pasien);
        await db.SaveChangesAsync();
        pasien.NoRm = $"RM-{pasien.Id:D6}";  // aturan nomor RM sama dengan pendaftaran biasa
        var igd = await TambahIgdAsync(pasien.Id, input.Penjamin, input.CaraDatang, input.KeluhanUtama);
        await tx.CommitAsync();
        igd.Pasien = pasien;
        return StatusCode(201, KeDto(igd));
    }

    /// <summary>Buat kunjungan IGD bernomor G-001 dst. (urut per hari) dan catat ke antrean kiriman cloud. Dipanggil di dalam transaksi.</summary>
    private async Task<KunjunganIgd> TambahIgdAsync(int pasienId, string penjamin, string? caraDatang, string keluhan)
    {
        var hariIni = KunjunganService.HariIni;
        var urut = await db.KunjunganIgd.CountAsync(i => i.FacilityId == FacilityId && i.Tanggal == hariIni) + 1;
        var igd = new KunjunganIgd
        {
            FacilityId = FacilityId, PasienId = pasienId, Tanggal = hariIni, Nomor = $"G-{urut:D3}", Penjamin = penjamin.Trim(),
            CaraDatang = caraDatang?.Trim(), KeluhanUtama = keluhan.Trim(),
        };
        db.KunjunganIgd.Add(igd);
        Outlet.Kiriman.Catat(db, "Kunjungan", $"IGD {igd.Nomor} ({igd.Penjamin})", data: new(igd.Penjamin, "IGD", null, "IGD", hariIni));
        await db.SaveChangesAsync();
        return igd;
    }

    private async Task<KunjunganIgd?> AmbilAsync(int id) => await IgdSaya.FirstOrDefaultAsync(i => i.Id == id);

    // GET /api/igd/3/tagihan  -> rincian tagihan berjalan: jasa IGD, obat, BHP, tindakan, lab
    [HttpGet("{id:int}/tagihan")]
    public async Task<ActionResult<RincianTagihan>> Tagihan(int id)
    {
        var i = await IgdSaya.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return i is null ? NotFound("Kunjungan IGD tidak ditemukan.") : await TagihanLayanan.IgdAsync(db, i);
    }

    // PUT /api/igd/3/triase  -> perawat/dokter menetapkan warna triase dan tanda vital
    [HttpPut("{id:int}/triase")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Dokter}")]  // triase = tugas klinis: kepala klinik hanya lihat
    public async Task<ActionResult<IgdDto>> Triase(int id, TriaseRequest input)
    {
        var i = await AmbilAsync(id);
        if (i is null) return NotFound("Kunjungan IGD tidak ditemukan.");
        if (i.Status is StatusIgd.MenungguBayar or StatusIgd.Selesai) return Conflict("Pasien ini sudah selesai ditangani.");
        i.Triase = input.Triase; i.Tensi = input.Tensi; i.Nadi = input.Nadi; i.Napas = input.Napas; i.Suhu = input.Suhu; i.SpO2 = input.SpO2; i.Gcs = input.Gcs;
        i.WaktuTriase ??= DateTime.Now;
        // Alergi dicatat di data pasien (bukan di kunjungan IGD) supaya terbawa ke kunjungan berikutnya.
        if (Pasien.RapikanAlergi(input.Alergi) is { } alergi && i.Pasien is not null) i.Pasien.Alergi = alergi;
        if (i.Status == StatusIgd.Triase) i.Status = StatusIgd.Penanganan;
        await db.SaveChangesAsync();
        return KeDto(i);
    }

    // PUT /api/igd/3/penanganan  -> dokter mengisi anamnesis, tindakan, terapi, diagnosis kerja (boleh disimpan berkali-kali)
    [HttpPut("{id:int}/penanganan")]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<IgdDto>> Penanganan(int id, PenangananRequest input)
    {
        var i = await AmbilAsync(id);
        if (i is null) return NotFound("Kunjungan IGD tidak ditemukan.");
        if (i.Status is StatusIgd.MenungguBayar or StatusIgd.Selesai) return Conflict("Pasien ini sudah selesai ditangani.");
        if (input.DokterId is int dId && !await db.Dokter.AnyAsync(d => d.Id == dId && d.FacilityId == FacilityId)) return BadRequest("Dokter tidak ditemukan.");
        i.DokterId = input.DokterId ?? i.DokterId;
        i.Anamnesis = input.Anamnesis; i.Tindakan = input.Tindakan; i.Terapi = input.Terapi; i.DiagnosisKerja = input.DiagnosisKerja;
        if (i.Status == StatusIgd.Triase) i.Status = StatusIgd.Penanganan;
        await db.SaveChangesAsync();
        await db.Entry(i).Reference(x => x.Dokter).LoadAsync();
        return KeDto(i);
    }

    // GET /api/igd/3/catatan  -> catatan observasi dan tindakan keperawatan, urut waktu
    [HttpGet("{id:int}/catatan")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Dokter},{Roles.KepalaKlinik}")]  // data medis: bukan untuk kasir/pendaftaran
    public async Task<ActionResult<List<CatatanIgdDto>>> DaftarCatatan(int id)
    {
        if (!await db.KunjunganIgd.AnyAsync(i => i.Id == id && i.FacilityId == FacilityId)) return NotFound("Kunjungan IGD tidak ditemukan.");
        return await db.CatatanIgd.AsNoTracking().Where(c => c.KunjunganIgdId == id).OrderBy(c => c.Waktu)
            .Select(c => new CatatanIgdDto(c.Id, c.Waktu, c.Profesi, c.OlehNama, c.Tensi, c.Nadi, c.Napas, c.Suhu, c.SpO2, c.Gcs, c.Tindakan, c.Keterangan))
            .ToListAsync();
    }

    // POST /api/igd/3/catatan  -> perawat/dokter mencatat observasi tanda vital dan/atau tindakan keperawatan (jam dan nama otomatis)
    [HttpPost("{id:int}/catatan")]
    [Authorize(Roles = $"{Roles.Perawat},{Roles.Dokter}")]  // catatan klinis: bukan untuk kepala klinik
    public async Task<ActionResult<List<CatatanIgdDto>>> TambahCatatan(int id, CatatanIgdRequest input)
    {
        var i = await db.KunjunganIgd.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (i is null) return NotFound("Kunjungan IGD tidak ditemukan.");
        // Setelah disposisi pasien bisa masih menunggu di IGD (mis. menunggu kamar), jadi catatan baru ditutup saat selesai.
        if (i.Status == StatusIgd.Selesai) return Conflict("Kunjungan IGD ini sudah selesai.");
        static string? Rapi(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var c = new CatatanIgd
        {
            KunjunganIgdId = id, Profesi = User.HasClaim(AppClaims.Role, Roles.Dokter) ? "Dokter"
                : User.HasClaim(AppClaims.Role, Roles.Perawat) ? "Perawat" : "Kepala Klinik",
            Tensi = Rapi(input.Tensi), Nadi = Rapi(input.Nadi), Napas = Rapi(input.Napas), Suhu = Rapi(input.Suhu),
            SpO2 = Rapi(input.SpO2), Gcs = Rapi(input.Gcs), Tindakan = Rapi(input.Tindakan), Keterangan = Rapi(input.Keterangan),
            OlehUserId = User.GetUserId(), OlehNama = User.FindFirstValue(AppClaims.Name) ?? "",
        };
        if (new[] { c.Tensi, c.Nadi, c.Napas, c.Suhu, c.SpO2, c.Gcs, c.Tindakan, c.Keterangan }.All(x => x is null))
            return BadRequest("Isi minimal satu tanda vital, tindakan, atau keterangan.");
        db.CatatanIgd.Add(c);
        await db.SaveChangesAsync();
        return await DaftarCatatan(id);
    }

    // POST /api/igd/3/disposisi  -> akhir penanganan IGD. RAWAT_INAP langsung membuat admisi di kamar yang dipilih.
    [HttpPost("{id:int}/disposisi")]
    [Authorize(Roles = Roles.Dokter)]
    public async Task<ActionResult<IgdDto>> Disposisi(int id, DisposisiRequest input)
    {
        var i = await AmbilAsync(id);
        if (i is null) return NotFound("Kunjungan IGD tidak ditemukan.");
        if (i.Status is StatusIgd.MenungguBayar or StatusIgd.Selesai) return Conflict("Disposisi sudah ditetapkan.");
        if (i.Triase is null) return BadRequest("Tetapkan triase dulu.");
        if (string.IsNullOrWhiteSpace(i.DiagnosisKerja)) return BadRequest("Isi diagnosis kerja dulu.");

        await using var tx = await db.Database.BeginTransactionAsync();
        if (input.Disposisi == "RAWAT_INAP")
        {
            if (input.KamarId is not int kamarId) return BadRequest("Pilih kamar rawat inap.");
            try
            {
                // Penjamin rawat inap dipilih saat disposisi (default: penjamin IGD), bisa penjamin lain milik pasien.
                var ri = await rawatInap.AdmisiAsync(FacilityId, new AdmisiRequest(i.PasienId, kamarId, i.DokterId, input.PenjaminKategori ?? i.Penjamin, "IGD", i.DiagnosisKerja!, i.Id,
                    PenjaminPasienId: input.PenjaminPasienId), User);
                i.RawatInapId = ri.Id;
            }
            catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        }
        i.Disposisi = input.Disposisi;
        i.CatatanDisposisi = input.Catatan?.Trim();
        i.WaktuDisposisi = DateTime.Now;
        // Jasa pelayanan IGD dari Master Tarif pusat, disalin saat disposisi (perubahan tarif tidak mengubah tagihan ini).
        i.Biaya = (await TagihanLayanan.TarifAsync(db, FacilityId, KategoriTarif.Igd))?.Harga ?? 0;
        i.Status = StatusIgd.MenungguBayar;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return KeDto(i);
    }

    // POST /api/igd/3/bayar  -> kasir: jasa IGD (BPJS Rp0). Uang yang diterima dikirim ke cloud sebagai pendapatan.
    [HttpPost("{id:int}/bayar")]
    [Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
    public async Task<ActionResult<IgdDto>> Bayar(int id, BayarLayananRequest input)
    {
        var i = await AmbilAsync(id);
        if (i is null) return NotFound("Kunjungan IGD tidak ditemukan.");
        if (i.Status != StatusIgd.MenungguBayar) return Conflict("Kunjungan IGD ini belum atau sudah dibayar.");
        // Obat, BHP, tindakan, dan lab IGD ikut ditagih. Permintaan obat yang belum diproses harus diserahkan atau dibatalkan dulu.
        var tagihan = await TagihanLayanan.IgdAsync(db, i);
        if (tagihan.AdaObatMenunggu)
            return Conflict("Masih ada permintaan obat yang belum diserahkan farmasi. Serahkan atau batalkan dulu.");
        i.BiayaObat = tagihan.Obat;
        i.BiayaTindakan = tagihan.Tindakan + tagihan.Bhp;
        i.BiayaLab = tagihan.Lab;

        // Multi-penjamin: BPJS/asuransi menanggung tagihan IGD; pasien membayar Umum + item yang dipindah ke tagihan pribadi.
        i.DibayarPasien = tagihan.TotalPasien;
        i.DitanggungPenjamin = tagihan.TotalPenjamin;
        HasilSplit split;
        try { split = PembayaranSplit.Dari(i.DibayarPasien, input.Pembayaran, input.Metode); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        var metode = i.DibayarPasien == 0 ? i.Penjamin : split.Label;
        // Uang pasien hanya boleh diterima di dalam shift kasir yang terbuka (tagihan pasien Rp0 tidak memakai laci kas).
        var shift = await ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId());
        if (i.DibayarPasien > 0 && shift is null) return Conflict("Buka shift kasir dulu (modal awal) di halaman Kasir sebelum menerima pembayaran.");
        i.MetodeBayar = metode;
        i.DibayarPada = DateTime.Now;
        i.ShiftId = i.DibayarPasien > 0 ? shift?.Id : null;
        i.Status = StatusIgd.Selesai;
        await PembayaranSplit.SimpanAsync(db, FacilityId, "IGD", i.Id, i.Nomor, split, i.ShiftId, User.GetUserId());
        await PenilaianService.UndangAsync(db, FacilityId, "IGD", i.Id, i.PasienId, $"IGD{(i.Dokter is null ? "" : " · " + i.Dokter.Nama)}");
        Outlet.Kiriman.Catat(db, "Pembayaran IGD", $"Pembayaran IGD {i.Nomor} ({metode})", i.DibayarPasien,
            new(i.Penjamin, "IGD", i.Dokter?.Nama, "IGD", i.Tanggal));
        await db.SaveChangesAsync();
        return KeDto(i);
    }
}
