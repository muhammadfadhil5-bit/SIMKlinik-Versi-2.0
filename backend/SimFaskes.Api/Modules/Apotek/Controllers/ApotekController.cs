using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ObatPublik(int Id, string Nama, string Kategori, bool PerluResep, string Satuan, decimal Harga, int Stok, string? Deskripsi);
public record ZonaPublik(string Kecamatan, decimal JarakKm, decimal Ongkir);
public record InfoOngkir(decimal TarifDasar, decimal JarakDasarKm, decimal PerKm, List<ZonaPublik> Zona);

public record ItemPesanan(int ObatId, int Jumlah);
public record PesananRequest(
    string? Nama, string? NoHp, string? Metode, string? Alamat, string? Kecamatan,
    string? MetodeBayar, string? Catatan, List<ItemPesanan>? Item);
public record PesananDibuat(string Kode, string Status, decimal Subtotal, decimal Ongkir, decimal Total);

public record ItemDto(int ObatId, string NamaObat, decimal Harga, int Jumlah);
public record RiwayatPesananDto(string Status, DateTime Waktu);
public record PesananDto(
    int Id, string Kode, string Status, string NamaPembeli, string NoHp, string Metode,
    string? Alamat, string? Kecamatan, decimal? JarakKm, decimal Subtotal, decimal Ongkir, decimal Total,
    string MetodeBayar, bool AdaResep, string? Catatan, string? CatatanApoteker, DateTime DibuatPada,
    List<ItemDto> Item, List<RiwayatPesananDto> Riwayat);

public record UbahStatusPesanan(string Status, string? Catatan);
public record UbahObat(int? Stok, bool? Aktif, decimal? Harga, string? Alasan = null);

// Bagian publik apotek: katalog obat, buat pesanan, dan lacak pesanan.
// Sementara ini, pesanan "diantar" berarti pembeli memesan ojol sendiri (GoSend/GrabExpress) untuk
// menjemput obat di apotek. Apotek tidak menagih ongkir; ongkir dibayar pembeli di aplikasi ojolnya.
// Tidak perlu login. Cabang apotek dipilih lewat ?fasilitas=KODE (misalnya APOTEK01).
[ApiController]
[Route("api/apotek")]
[AllowAnonymous]
public class ApotekController(AppDbContext db, ApotekService layanan) : ControllerBase
{
    public static readonly string[] PilihanBayar = ["TUNAI", "QRIS"];
    private const int MaksPerObat = 20;

    private async Task<int?> CariApotekAsync(string? kode) =>
        string.IsNullOrWhiteSpace(kode) ? null : await FasilitasPublik.CariIdAsync(db, kode);

    [HttpGet("katalog")]
    public async Task<ActionResult<List<ObatPublik>>> Katalog([FromQuery] string? fasilitas)
    {
        if (await CariApotekAsync(fasilitas) is not int id) return NotFound("Apotek tidak ditemukan.");
        // Narkotika & psikotropika tidak boleh dijual online: hanya di kasir apotek dengan resep.
        var obat = await db.ObatApotek.AsNoTracking()
            .Where(o => o.FacilityId == id && o.Aktif && o.Kategori != KategoriObat.Narkotika && o.Kategori != KategoriObat.Psikotropika)
            .OrderBy(o => o.Nama)
            .ToListAsync();
        return obat.Select(o => new ObatPublik(o.Id, o.Nama, o.Kategori, o.PerluResep, o.Satuan, o.Harga, o.Stok, o.Deskripsi)).ToList();
    }

    // Belum dipakai: disiapkan untuk saat apotek memesankan kurir sendiri (lihat DECISIONS D-015).
    [HttpGet("ongkir")]
    public InfoOngkir Ongkir()
    {
        var o = layanan.Ongkir;
        return new InfoOngkir(o.TarifDasar, o.JarakDasarKm, o.PerKm,
            o.Zona.OrderBy(z => z.JarakKm).Select(z => new ZonaPublik(z.Kecamatan, z.JarakKm, layanan.HitungOngkir(z.JarakKm))).ToList());
    }

    // Dikirim sebagai multipart/form-data: "data" berisi JSON PesananRequest, "resep" berisi file (wajib kalau ada obat keras).
    [HttpPost("pesan")]
    [RequestSizeLimit(ApotekService.BatasUkuranResep + 1024 * 1024)]
    public async Task<ActionResult<PesananDibuat>> Pesan([FromQuery] string? fasilitas, [FromForm] string data, IFormFile? resep)
    {
        if (await CariApotekAsync(fasilitas) is not int facilityId) return NotFound("Apotek tidak ditemukan.");

        PesananRequest? input;
        try { input = JsonSerializer.Deserialize<PesananRequest>(data, JsonSerializerOptions.Web); }
        catch (JsonException) { return BadRequest("Data pesanan tidak bisa dibaca."); }
        if (input is null) return BadRequest("Data pesanan kosong.");

        // ---- Data pembeli ----
        var nama = input.Nama?.Trim() ?? "";
        if (nama.Length is < 3 or > 150) return BadRequest("Nama pemesan minimal 3 huruf.");
        var hp = ApotekService.RapikanHp(input.NoHp);
        if (hp.Length is < 10 or > 13 || !hp.StartsWith('0')) return BadRequest("Nomor HP tidak valid. Contoh: 081234567890.");
        if (input.Catatan?.Length > 500) return BadRequest("Catatan maksimal 500 huruf.");
        var bayar = input.MetodeBayar?.Trim().ToUpperInvariant() ?? "";
        if (!PilihanBayar.Contains(bayar)) return BadRequest("Pilih cara bayar: tunai atau QRIS.");

        // ---- Cara terima: ambil sendiri, atau dijemput ojol yang dipesan pembeli sendiri ----
        var metode = input.Metode?.Trim().ToUpperInvariant();
        if (metode != MetodePesanan.Ambil && metode != MetodePesanan.Antar)
            return BadRequest("Pilih cara terima: ambil sendiri atau pesan ojol sendiri.");
        // Kurir ojol tidak menerima uang obat, jadi pesanan yang dijemput ojol wajib lunas lewat QRIS dulu.
        if (metode == MetodePesanan.Antar && bayar != "QRIS")
            return BadRequest("Pesanan yang dijemput ojol wajib dibayar lewat QRIS sebelum obat diserahkan ke kurir.");

        // ---- Isi keranjang ----
        var item = input.Item ?? [];
        if (item.Count == 0) return BadRequest("Keranjang masih kosong.");
        if (item.Select(i => i.ObatId).Distinct().Count() != item.Count) return BadRequest("Ada obat yang tercatat dua kali di keranjang.");
        if (item.Any(i => i.Jumlah is < 1 or > MaksPerObat)) return BadRequest($"Jumlah tiap obat 1 sampai {MaksPerObat}.");

        var ids = item.Select(i => i.ObatId).ToList();
        var obat = await db.ObatApotek.AsNoTracking()
            .Where(o => o.FacilityId == facilityId && o.Aktif && ids.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id);
        if (obat.Count != item.Count) return BadRequest("Ada obat yang sudah tidak dijual. Muat ulang halaman lalu coba lagi.");
        if (item.Any(i => obat[i.ObatId].Terkendali))
            return BadRequest("Narkotika dan psikotropika tidak dijual online. Silakan datang ke apotek dengan resep asli.");

        // ---- Resep untuk obat keras ----
        var perluResep = item.Any(i => obat[i.ObatId].PerluResep);
        if (perluResep)
        {
            if (resep is null) return BadRequest("Keranjang berisi obat keras. Unggah foto resep dokter terlebih dahulu.");
            if (ApotekService.CekResep(resep) is string salah) return BadRequest(salah);
        }

        var subtotal = item.Sum(i => obat[i.ObatId].Harga * i.Jumlah);
        var status = perluResep ? StatusPesanan.MenungguResep : StatusPesanan.Baru;

        // Simpan resep dulu (di luar transaksi). Kalau pesanan gagal, file dihapus lagi.
        string? fileResep = perluResep ? await layanan.SimpanResepAsync(resep!) : null;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();

            // Stok langsung dikurangi (dipesan) supaya tidak dijual dua kali.
            // Syarat "Stok >= Jumlah" dicek di database dalam satu perintah, jadi aman walau ada pesanan bersamaan.
            var batchPesanan = new Dictionary<int, string?>();
            foreach (var i in item)
            {
                // Batch kedaluwarsa tidak boleh terjual lewat pesanan online juga.
                if (await StokBatchService.BolehDijualAsync(db, facilityId, null, i.ObatId, obat[i.ObatId].Stok) < i.Jumlah)
                {
                    await tx.RollbackAsync();
                    HapusResep(fileResep);
                    return Conflict($"Stok {obat[i.ObatId].Nama} yang belum kedaluwarsa tidak cukup. Kurangi jumlahnya lalu coba lagi.");
                }
                var berubah = await db.ObatApotek
                    .Where(o => o.Id == i.ObatId && o.Stok >= i.Jumlah)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok - i.Jumlah));
                if (berubah == 0)
                {
                    await tx.RollbackAsync();
                    HapusResep(fileResep);
                    return Conflict($"Stok {obat[i.ObatId].Nama} tidak cukup. Kurangi jumlahnya lalu coba lagi.");
                }
                batchPesanan[i.ObatId] = await StokBatchService.KurangiAsync(db, facilityId, null, i.ObatId, i.Jumlah, lewatiKedaluwarsa: true);
            }

            var pesanan = new PesananApotek
            {
                FacilityId = facilityId,
                Kode = await layanan.BuatKodeAsync(),
                NamaPembeli = nama,
                NoHp = hp,
                Metode = metode!,
                Subtotal = subtotal,
                Ongkir = 0, // ongkir ojol dibayar pembeli langsung di aplikasi ojol
                Total = subtotal,
                MetodeBayar = bayar,
                Status = status,
                FileResep = fileResep,
                Catatan = string.IsNullOrWhiteSpace(input.Catatan) ? null : input.Catatan.Trim(),
                Item = item.Select(i => new PesananApotekItem
                {
                    ObatId = i.ObatId, NamaObat = obat[i.ObatId].Nama, Harga = obat[i.ObatId].Harga, Jumlah = i.Jumlah, NoBatch = batchPesanan[i.ObatId],
                }).ToList(),
                Riwayat = [new PesananApotekRiwayat { Status = status }],
            };
            db.PesananApotek.Add(pesanan);
            foreach (var it in pesanan.Item)
                db.MutasiStok.Add(new MutasiStok
                {
                    FacilityId = facilityId, ObatApotekId = it.ObatId, Jenis = JenisMutasi.KeluarJual, Jumlah = -it.Jumlah, NoBatch = it.NoBatch,
                    StokSesudah = await db.ObatApotek.Where(x => x.Id == it.ObatId).Select(x => x.Stok).FirstAsync(),
                    Keterangan = $"Pesanan online {pesanan.Kode}",
                });
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return new PesananDibuat(pesanan.Kode, pesanan.Status, pesanan.Subtotal, pesanan.Ongkir, pesanan.Total);
        }
        catch
        {
            HapusResep(fileResep);
            throw;
        }
    }

    // Lacak pesanan. Wajib kode + nomor HP pemesan, supaya orang lain tidak bisa mengintip pesanan.
    [HttpGet("lacak/{kode}")]
    public async Task<ActionResult<PesananDto>> Lacak(string kode, [FromQuery] string? hp)
    {
        var noHp = ApotekService.RapikanHp(hp);
        var p = await db.PesananApotek.AsNoTracking()
            .Include(x => x.Item).Include(x => x.Riwayat)
            .FirstOrDefaultAsync(x => x.Kode == kode.Trim().ToUpper() && x.NoHp == noHp);
        return p is null ? NotFound("Pesanan tidak ditemukan. Periksa kode pesanan dan nomor HP.") : KeDto(p);
    }

    private void HapusResep(string? nama)
    {
        if (nama is null) return;
        var path = Path.Combine(layanan.FolderResep, nama);
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }

    public static PesananDto KeDto(PesananApotek p) => new(
        p.Id, p.Kode, p.Status, p.NamaPembeli, p.NoHp, p.Metode, p.Alamat, p.Kecamatan, p.JarakKm,
        p.Subtotal, p.Ongkir, p.Total, p.MetodeBayar, p.FileResep is not null, p.Catatan, p.CatatanApoteker, p.DibuatPada,
        p.Item.Select(i => new ItemDto(i.ObatId, i.NamaObat, i.Harga, i.Jumlah)).ToList(),
        p.Riwayat.OrderBy(r => r.Waktu).ThenBy(r => r.Id).Select(r => new RiwayatPesananDto(r.Status, r.Waktu)).ToList());
}

// Bagian petugas apotek: memproses pesanan, memeriksa resep, dan mengatur stok.
// Data selalu dibatasi ke apotek tempat petugas bertugas (facility_id di token).
[ApiController]
[Route("api/apotek/petugas")]
[Authorize(Roles = Roles.Apotek)]
public class ApotekPetugasController(AppDbContext db, ApotekService layanan) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    private static readonly string[] Aktif =
        [StatusPesanan.MenungguResep, StatusPesanan.Baru, StatusPesanan.Diproses, StatusPesanan.SiapDiambil, StatusPesanan.Dikirim];

    /// <summary>Daftar pesanan. Tanpa filter: pesanan yang masih berjalan + yang selesai/batal hari ini.</summary>
    [HttpGet("pesanan")]
    public async Task<List<PesananDto>> Pesanan()
    {
        var hariIni = DateTime.Today;
        var daftar = await db.PesananApotek.AsNoTracking()
            .Include(x => x.Item).Include(x => x.Riwayat)
            .Where(x => x.FacilityId == FacilityId && (Aktif.Contains(x.Status) || x.DibuatPada >= hariIni))
            .OrderBy(x => x.DibuatPada)
            .ToListAsync();
        return daftar.Select(ApotekController.KeDto).ToList();
    }

    [HttpGet("pesanan/{id:int}/resep")]
    public async Task<IActionResult> Resep(int id)
    {
        var nama = await db.PesananApotek.Where(x => x.Id == id && x.FacilityId == FacilityId).Select(x => x.FileResep).FirstOrDefaultAsync();
        if (nama is null) return NotFound("Pesanan ini tidak memiliki resep.");
        var path = Path.Combine(layanan.FolderResep, Path.GetFileName(nama));
        if (!System.IO.File.Exists(path)) return NotFound("File resep tidak ditemukan di server.");
        var jenis = Path.GetExtension(path) switch { ".png" => "image/png", ".pdf" => "application/pdf", _ => "image/jpeg" };
        return PhysicalFile(path, jenis);
    }

    [HttpPost("pesanan/{id:int}/status")]
    public async Task<ActionResult<PesananDto>> UbahStatus(int id, UbahStatusPesanan input)
    {
        var p = await db.PesananApotek.Include(x => x.Item).Include(x => x.Riwayat)
            .FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (p is null) return NotFound("Pesanan tidak ditemukan.");
        if (input.Catatan?.Length > 500) return BadRequest("Catatan maksimal 500 huruf.");
        if (await layanan.PindahStatusAsync(p, input.Status, User.GetUserId(), input.Catatan) is string salah) return BadRequest(salah);
        return ApotekController.KeDto(p);
    }

    [HttpGet("obat")]
    public async Task<List<ObatApotek>> Obat() =>
        await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId).OrderBy(o => o.Nama).ToListAsync();

    /// <summary>
    /// Ubah stok (hasil hitung fisik) atau tampil/sembunyikan obat dari katalog. Nama, golongan, dan HARGA mengikuti master obat pusat
    /// (sinkron), jadi tidak bisa diubah di apotek. Obat yang dinonaktifkan pusat tidak bisa ditampilkan lagi.
    /// </summary>
    [HttpPatch("obat/{id:int}")]
    public async Task<ActionResult<ObatApotek>> UbahObat(int id, UbahObat input)
    {
        var o = await db.ObatApotek.FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        if (o is null) return NotFound("Obat tidak ditemukan.");
        if (input.Stok is < 0 or > 100000) return BadRequest("Stok harus 0 sampai 100.000.");
        if (input.Harga is decimal hargaBaru && hargaBaru != o.Harga) return StatusCode(403, "Harga obat diatur manajemen pusat (master obat).");
        if (input.Aktif == true && o.KodePusat is null && await db.ObatApotek.AnyAsync(x => x.FacilityId == FacilityId && x.KodePusat != null))
            return StatusCode(403, "Obat ini tidak ada di master obat pusat, jadi tidak bisa ditampilkan.");
        if (input.Stok is int stok && stok != o.Stok)
        {
            // Stok tidak boleh berubah tanpa jejak: wajib alasan, tercatat di kartu stok, register narkotika, dan audit log.
            if (string.IsNullOrWhiteSpace(input.Alasan) || input.Alasan.Trim().Length < 5)
                return BadRequest("Perubahan stok wajib diberi alasan (penyesuaian stok). Pakai menu Stok Apotek → Penyesuaian / Opname.");
            await ApotekStokController.UbahStokAsync(db, User, o, stok, JenisMutasi.Koreksi, $"Penyesuaian: {input.Alasan.Trim()}");
        }
        if (input.Aktif is bool aktif) o.Aktif = aktif;
        await db.SaveChangesAsync();
        return o;
    }
}
