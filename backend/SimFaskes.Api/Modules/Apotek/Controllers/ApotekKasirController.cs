using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record ItemJual(int ObatId, int Jumlah);
public record DataResepJual([StringLength(50)] string? NoResep, [StringLength(150)] string? Dokter,
    [StringLength(150)] string? NamaPasien, [StringLength(300)] string? AlamatPasien);
/// <summary>Racikan dari resep: bahan (jumlah total tiap obat) dibagi menjadi JumlahBungkus puyer/kapsul. Biaya racik = tarif pusat × bungkus.</summary>
public record RacikanJual([Required(ErrorMessage = "Isi nama racikan."), StringLength(60)] string Nama,
    [RegularExpression("^(Puyer|Kapsul)$", ErrorMessage = "Bentuk racikan Puyer atau Kapsul.")] string Bentuk,
    [Range(1, 200, ErrorMessage = "Jumlah bungkus/kapsul 1 sampai 200.")] int JumlahBungkus, [StringLength(150)] string? AturanPakai,
    [Required] List<ItemJual> Bahan);
public record JualRequest(List<ItemJual>? Item, [RegularExpression("^(TUNAI|QRIS|DEBIT)$")] string? MetodeBayar,
    decimal? Dibayar, [StringLength(150)] string? NamaPembeli, DataResepJual? Resep, List<RacikanJual>? Racikan = null, List<BarisBayarInput>? Pembayaran = null);
/// <summary>Satu baris pembayaran di struk (split payment).</summary>
public record BarisStruk(string Metode, string Label, decimal Nominal, decimal Diterima, decimal Kembalian, string? NoReferensi);
public record ItemStruk(string NamaObat, string Kategori, decimal Harga, int Jumlah, decimal Subtotal, int Id = 0, string? Racikan = null, int Diretur = 0);
public record RacikanStruk(string Nama, string Bentuk, int JumlahBungkus, string? AturanPakai, decimal BiayaRacik);
public record ShiftDto(int Id, string UserNama, DateTime DibukaPada, decimal ModalAwal, DateTime? DitutupPada, decimal? UangFisik, decimal TotalTunai,
    decimal TotalQris, decimal TotalDebit, decimal ReturTunai, decimal KasSeharusnya, decimal Selisih, int JumlahTransaksi, string? Catatan, bool Terbuka,
    List<RincianMetode>? Rincian = null);
public record BukaShiftRequest([Range(0, 100_000_000, ErrorMessage = "Modal awal 0 sampai 100 juta.")] decimal ModalAwal);
public record TutupShiftRequest([Range(0, 1_000_000_000)] decimal UangFisik, [StringLength(300)] string? Catatan);
public record ItemRetur(int ItemId, [Range(1, 100_000)] int Jumlah, [RegularExpression("^(BAIK|RUSAK)$", ErrorMessage = "Kondisi BAIK atau RUSAK.")] string Kondisi);
public record ReturJualRequest(int PenjualanId, [Required] List<ItemRetur> Item,
    [Required(ErrorMessage = "Alasan retur wajib diisi."), StringLength(300, MinimumLength = 5, ErrorMessage = "Alasan minimal 5 huruf.")] string Alasan);
public record ReturJualDto(int Id, string Nomor, string NomorPenjualan, DateTime Waktu, string Alasan, decimal TotalRefund, string MetodeBayar, string OlehNama,
    List<ReturJualItemDto> Item);
public record ReturJualItemDto(string NamaObat, int Jumlah, string Kondisi, decimal Refund, string? NoBatch);
public record StrukDto(int Id, string Nomor, DateTime Waktu, string NamaApotek, string? AlamatApotek, decimal Total, string MetodeBayar,
    decimal Dibayar, decimal Kembalian, string? NamaPembeli, string? NoResep, string? DokterPenulis, string? NamaPasien, string Kasir, List<ItemStruk> Item,
    decimal Subtotal = 0, decimal Diskon = 0, string? Promo = null, decimal BiayaRacik = 0, List<RacikanStruk>? Racikan = null, List<BarisStruk>? Pembayaran = null);
public record HitungJualRequest(List<ItemJual>? Item, List<RacikanJual>? Racikan = null);
public record HasilHitung(decimal Subtotal, decimal Diskon, string? Promo, decimal Total, decimal BiayaRacik = 0, decimal TarifRacik = 0);
public record RingkasanHarian(int JumlahTransaksi, decimal Total, Dictionary<string, decimal> PerMetode, List<StrukDto> Transaksi);

public record RegisterDto(long Id, int ObatId, string Obat, string Kategori, DateTime Waktu, string Jenis, int Jumlah, int Saldo,
    string? NoDokumen, string? Dokter, string? NamaPasien, string? AlamatPasien, string? Keterangan, string Oleh);
public record ObatTerkendaliDto(int Id, string Nama, string Kategori, string Satuan, int Stok, int SaldoRegister);
public record TerimaTerkendaliRequest(int ObatId, [Range(1, 100_000, ErrorMessage = "Jumlah minimal 1.")] int Jumlah,
    [Required(ErrorMessage = "Isi nomor faktur / surat pesanan."), StringLength(50)] string NoFaktur,
    [Required(ErrorMessage = "Isi nama pemasok (PBF)."), StringLength(150)] string Pemasok,
    [Required(ErrorMessage = "Isi nomor batch."), StringLength(50)] string NoBatch,
    [Required(ErrorMessage = "Isi tanggal kedaluwarsa."), RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Kedaluwarsa format YYYY-MM-DD.")] string Kedaluwarsa);
public record RekapBulanan(int ObatId, string Obat, string Kategori, string Satuan, int SaldoAwal, int Masuk, int Keluar, int Penyesuaian, int SaldoAkhir);

/// <summary>
/// Kasir apotek: penjualan langsung di toko (OTC dan dengan resep) beserta struk.
/// Obat keras/narkotika/psikotropika wajib data resep; narkotika & psikotropika juga mencatat alamat pasien di buku register.
/// Stok berkurang aman (dicek di database), penjualan dikirim ke cloud ERP sebagai pendapatan apotek.
/// </summary>
[ApiController]
[Route("api/apotek/kasir")]
[Authorize(Roles = Roles.Apotek)]
public class ApotekKasirController(AppDbContext db) : ControllerBase
{
    private const int MaksPerObat = 1000;
    private int FacilityId => User.GetFacilityId();
    private string NamaSaya => User.FindFirstValue(AppClaims.Name) ?? "";

    private async Task<StrukDto> StrukAsync(PenjualanApotek p)
    {
        var f = await db.Facility.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.FacilityId);
        var baris = await db.BarisPembayaran.AsNoTracking().Where(b => b.FacilityId == p.FacilityId && b.Konteks == "APT" && b.RefId == p.Id && !b.Batal).OrderBy(b => b.Id).ToListAsync();
        return new StrukDto(p.Id, p.Nomor, p.Waktu, f?.Nama ?? "Apotek", f?.Alamat, p.Total, p.MetodeBayar, p.Dibayar, p.Kembalian, p.NamaPembeli,
            p.NoResep, p.DokterPenulis, p.NamaPasien, p.OlehNama,
            p.Item.Select(i => new ItemStruk(i.NamaObat, i.Kategori, i.Harga, i.Jumlah, i.Harga * i.Jumlah, i.Id, i.Racikan, i.Diretur)).ToList(),
            p.Subtotal > 0 ? p.Subtotal : p.Total, p.Diskon, p.Promo, p.BiayaRacik,
            p.Racikan.Select(r => new RacikanStruk(r.Nama, r.Bentuk, r.JumlahBungkus, r.AturanPakai, r.BiayaRacik)).ToList(),
            baris.Select(b => new BarisStruk(b.Metode, PembayaranSplit.Label(b.Metode), b.Nominal, b.Diterima, b.Kembalian, b.NoReferensi)).ToList());
    }

    private Task<ShiftKasir?> ShiftSayaAsync() => ShiftKasirService.TerbukaAsync(db, FacilityId, User.GetUserId());

    /// <summary>Isi keranjang yang sudah divalidasi: obat biasa + bahan racikan, total, promo, biaya racik.</summary>
    private sealed record Keranjang(List<ItemJual> Item, List<RacikanJual> Racikan, Dictionary<int, ObatApotek> Obat, Dictionary<int, int> Kebutuhan,
        decimal SubtotalObat, decimal BiayaRacik, decimal TarifRacik, HasilPromo Promo);

    private async Task<(Keranjang? K, string? Galat)> SiapkanAsync(List<ItemJual>? itemMasuk, List<RacikanJual>? racikanMasuk, bool cekStok)
    {
        var item = itemMasuk ?? [];
        var racikan = racikanMasuk ?? [];
        if (item.Count == 0 && racikan.Count == 0) return (null, "Keranjang masih kosong.");
        if (item.Select(i => i.ObatId).Distinct().Count() != item.Count) return (null, "Ada obat yang tercatat dua kali.");
        if (item.Any(i => i.Jumlah is < 1 or > MaksPerObat)) return (null, $"Jumlah tiap obat 1 sampai {MaksPerObat}.");
        if (racikan.Any(r => r.Bahan is null || r.Bahan.Count == 0)) return (null, "Setiap racikan minimal berisi satu bahan obat.");
        if (racikan.SelectMany(r => r.Bahan).Any(b => b.Jumlah is < 1 or > MaksPerObat)) return (null, $"Jumlah bahan racikan 1 sampai {MaksPerObat}.");
        if (racikan.Any(r => r.Bahan.Select(b => b.ObatId).Distinct().Count() != r.Bahan.Count)) return (null, "Ada bahan yang tercatat dua kali dalam satu racikan.");

        // Kebutuhan stok per obat (obat biasa + bahan racikan digabung).
        var kebutuhan = item.Concat(racikan.SelectMany(r => r.Bahan)).GroupBy(i => i.ObatId).ToDictionary(g => g.Key, g => g.Sum(i => i.Jumlah));
        var ids = kebutuhan.Keys.ToList();
        var obat = await db.ObatApotek.AsNoTracking().Where(o => o.FacilityId == FacilityId && o.Aktif && ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        if (obat.Count != ids.Count) return (null, "Ada obat yang tidak dijual di apotek ini.");
        if (cekStok)
            foreach (var (id, jumlah) in kebutuhan)
            {
                // Batch yang sudah kedaluwarsa tidak boleh dijual.
                var boleh = await StokBatchService.BolehDijualAsync(db, FacilityId, null, id, obat[id].Stok);
                if (boleh < jumlah) return (null, $"Stok {obat[id].Nama} yang belum kedaluwarsa tidak cukup (tersedia {boleh}, dibutuhkan {jumlah}).");
            }

        decimal tarif = 0, biayaRacik = 0;
        if (racikan.Count > 0)
        {
            tarif = await db.PengaturanApotek.Where(p => p.FacilityId == FacilityId).Select(p => p.TarifRacik).FirstOrDefaultAsync();
            if (tarif <= 0) return (null, "Tarif jasa racik belum ada dari pusat (Master Tarif). Peracikan belum bisa dilakukan.");
            biayaRacik = racikan.Sum(r => r.JumlahBungkus * tarif);
        }
        var baris = item.Concat(racikan.SelectMany(r => r.Bahan)).ToList();
        var subtotalObat = baris.Sum(i => obat[i.ObatId].Harga * i.Jumlah);
        // Promo pusat hanya untuk harga obat (jasa racik tidak didiskon). Dihitung di server.
        var promo = PromoService.Hitung(await PromoService.BerlakuAsync(db, FacilityId, DateOnly.FromDateTime(DateTime.Now)),
            baris.Select(i => new BarisPromo(obat[i.ObatId].KodePusat, obat[i.ObatId].KategoriPusat, obat[i.ObatId].Harga, i.Jumlah)).ToList());
        return (new Keranjang(item, racikan, obat, kebutuhan, subtotalObat, biayaRacik, tarif, promo), null);
    }

    // POST /api/apotek/kasir/jual  -> catat penjualan (wajib dalam shift), kurangi stok per batch FEFO, kembalikan struk
    [HttpPost("jual")]
    public async Task<ActionResult<StrukDto>> Jual(JualRequest input)
    {
        var shift = await ShiftSayaAsync();
        if (shift is null) return Conflict("Buka shift kasir dulu (modal awal) sebelum mencatat penjualan.");
        var (k, galat) = await SiapkanAsync(input.Item, input.Racikan, cekStok: true);
        if (k is null) return BadRequest(galat);
        var obat = k.Obat;

        var r = input.Resep;
        var semuaObat = k.Kebutuhan.Keys.Select(id => obat[id]).ToList();
        // Racikan selalu dari resep.
        var perluResep = semuaObat.Any(o => o.PerluResep) || k.Racikan.Count > 0;
        var adaTerkendali = semuaObat.Any(o => o.Terkendali);
        if (perluResep && (string.IsNullOrWhiteSpace(r?.NoResep) || string.IsNullOrWhiteSpace(r?.Dokter) || string.IsNullOrWhiteSpace(r?.NamaPasien)))
            return BadRequest(k.Racikan.Count > 0 ? "Racikan wajib dari resep: isi nomor resep, nama dokter, dan nama pasien."
                : "Ada obat keras/narkotika/psikotropika: isi nomor resep, nama dokter, dan nama pasien.");
        if (adaTerkendali && string.IsNullOrWhiteSpace(r?.AlamatPasien))
            return BadRequest("Narkotika/psikotropika: alamat pasien wajib dicatat di buku register.");

        var subtotal = k.SubtotalObat + k.BiayaRacik;
        var total = subtotal - k.Promo.Diskon;
        // Split payment: beberapa metode untuk satu penjualan (tervalidasi server); tanpa baris = alur lama satu metode.
        HasilSplit split;
        try { split = PembayaranSplit.Dari(total, input.Pembayaran, input.MetodeBayar, input.MetodeBayar == "TUNAI" ? input.Dibayar ?? 0 : null); }
        catch (AturanException e) { return BadRequest(e.Message); }
        decimal dibayar = split.UangDiterima, kembalian = split.Kembalian;
        // Metode di transaksi: kode tunggal (TUNAI/QRIS/DEBIT/...) atau gabungan "TUNAI+QRIS" untuk split; rinciannya di baris pembayaran.
        var metodeJual = string.Join("+", split.Baris.Select(b => b.Metode).Distinct());
        if (metodeJual.Length == 0) metodeJual = input.MetodeBayar ?? PembayaranSplit.Tunai;

        await using var tx = await db.Database.BeginTransactionAsync();
        // Nomor transaksi harian: TRX-yyMMdd-0001
        var awalan = $"TRX-{DateTime.Now:yyMMdd}-";
        var urut = await db.PenjualanApotek.CountAsync(p => p.FacilityId == FacilityId && p.Nomor.StartsWith(awalan)) + 1;
        var jual = new PenjualanApotek
        {
            FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", Subtotal = subtotal, Diskon = k.Promo.Diskon, Promo = k.Promo.Keterangan, Total = total,
            BiayaRacik = k.BiayaRacik, ShiftId = shift.Id, MetodeBayar = metodeJual, Dibayar = dibayar, Kembalian = kembalian,
            NamaPembeli = input.NamaPembeli?.Trim(), NoResep = perluResep ? r!.NoResep!.Trim() : null, DokterPenulis = perluResep ? r!.Dokter!.Trim() : null,
            NamaPasien = perluResep ? r!.NamaPasien!.Trim() : null, AlamatPasien = adaTerkendali ? r!.AlamatPasien!.Trim() : null,
            OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        };

        async Task<string?> KeluarkanAsync(ObatApotek o, int jumlah, string jenis, string keterangan, string? namaRacikan)
        {
            // Syarat stok cukup dicek di database dalam satu perintah, aman walau ada pesanan online bersamaan.
            var berubah = await db.ObatApotek.Where(x => x.Id == o.Id && x.Stok >= jumlah)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Stok, x => x.Stok - jumlah));
            if (berubah == 0) return $"Stok {o.Nama} tidak cukup.";
            var batch = await StokBatchService.KurangiAsync(db, FacilityId, null, o.Id, jumlah, lewatiKedaluwarsa: true);
            var saldo = await db.ObatApotek.Where(x => x.Id == o.Id).Select(x => x.Stok).FirstAsync();
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = jenis, Jumlah = -jumlah, NoBatch = batch, StokSesudah = saldo,
                Keterangan = keterangan, OlehUserId = jual.OlehUserId, OlehNama = NamaSaya,
            });
            jual.Item.Add(new PenjualanApotekItem { ObatId = o.Id, NamaObat = o.Nama, Kategori = o.Kategori, Harga = o.Harga, Jumlah = jumlah, NoBatch = batch, Racikan = namaRacikan });
            if (o.Terkendali)
                db.RegisterNarkotika.Add(new RegisterNarkotika
                {
                    FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = JenisRegister.Keluar, Jumlah = -jumlah, Saldo = saldo,
                    NoDokumen = jual.NoResep, Dokter = jual.DokterPenulis, NamaPasien = jual.NamaPasien, AlamatPasien = jual.AlamatPasien,
                    Keterangan = keterangan, OlehUserId = jual.OlehUserId, OlehNama = NamaSaya,
                });
            return null;
        }

        foreach (var i in k.Item)
            if (await KeluarkanAsync(obat[i.ObatId], i.Jumlah, JenisMutasi.KeluarJual, $"Penjualan {jual.Nomor}", null) is { } g1) return Conflict(g1);
        foreach (var rc in k.Racikan)
        {
            var nama = rc.Nama.Trim();
            foreach (var b in rc.Bahan)
                if (await KeluarkanAsync(obat[b.ObatId], b.Jumlah, JenisMutasi.Racik, $"Racikan {nama} ({rc.JumlahBungkus} {rc.Bentuk.ToLowerInvariant()}) · {jual.Nomor}", nama) is { } g2)
                    return Conflict(g2);
            jual.Racikan.Add(new PenjualanRacikan
            {
                Nama = nama, Bentuk = rc.Bentuk, JumlahBungkus = rc.JumlahBungkus, TarifPerBungkus = k.TarifRacik, BiayaRacik = rc.JumlahBungkus * k.TarifRacik,
                AturanPakai = string.IsNullOrWhiteSpace(rc.AturanPakai) ? null : rc.AturanPakai.Trim(),
            });
        }
        db.PenjualanApotek.Add(jual);
        if (k.Promo.Promo is { } dipakai)
            Outlet.Kiriman.CatatData(db, Outlet.Kiriman.PemakaianPromo, $"Promo {dipakai.Kode} di {jual.Nomor}",
                new { promoId = dipakai.KodePusat, transaksi = jual.Nomor, diskon = k.Promo.Diskon });
        // Cloud ERP: "Penjualan" dihitung sebagai transaksi outlet dan dijurnal sebagai pendapatan apotek.
        Outlet.Kiriman.Catat(db, Outlet.Kiriman.Penjualan, $"Penjualan kasir {jual.Nomor} ({jual.MetodeBayar}{(perluResep ? ", resep" : "")}{(k.Racikan.Count > 0 ? ", racikan" : "")})", total,
            new(null, "Kasir apotek", jual.DokterPenulis, "Kasir", DateOnly.FromDateTime(jual.Waktu)));
        await db.SaveChangesAsync();
        await PembayaranSplit.SimpanAsync(db, FacilityId, "APT", jual.Id, jual.Nomor, split, shift.Id, jual.OlehUserId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return StatusCode(201, await StrukAsync(jual));
    }

    // POST /api/apotek/kasir/hitung  -> pratinjau total + promo + biaya racik (sebelum transaksi disimpan)
    [HttpPost("hitung")]
    public async Task<ActionResult<HasilHitung>> Hitung(HitungJualRequest input)
    {
        var (k, galat) = await SiapkanAsync(input.Item, input.Racikan, cekStok: false);
        if (k is null) return BadRequest(galat);
        var subtotal = k.SubtotalObat + k.BiayaRacik;
        return new HasilHitung(subtotal, k.Promo.Diskon, k.Promo.Keterangan, subtotal - k.Promo.Diskon, k.BiayaRacik, k.TarifRacik);
    }

    // ================= Shift kasir =================

    private Task<(decimal Tunai, decimal Qris, decimal Debit, int Jumlah, decimal ReturTunai)> HitungShiftAsync(int shiftId) => ShiftController.HitungAsync(db, shiftId);

    internal static ShiftDto KeDto(ShiftKasir s, List<RincianMetode>? rincian = null) => ShiftController.KeDto(s, rincian);

    // Endpoint shift lama apotek (/api/apotek/kasir/shift...) tetap ada; logikanya sama dengan /api/shift.
    [HttpGet("shift")]
    public async Task<ActionResult<ShiftDto?>> ShiftSaya() => await new ShiftController(db) { ControllerContext = ControllerContext }.Saya();

    [HttpPost("shift/buka")]
    public async Task<ActionResult<ShiftDto>> BukaShift(BukaShiftRequest input) => await new ShiftController(db) { ControllerContext = ControllerContext }.Buka(input);

    [HttpPost("shift/tutup")]
    public async Task<ActionResult<ShiftDto>> TutupShift(TutupShiftRequest input) => await new ShiftController(db) { ControllerContext = ControllerContext }.Tutup(input);

    // ================= Retur penjualan =================

    // POST /api/apotek/kasir/retur  -> retur dari pasien berdasarkan struk asal (alasan wajib). Uang dikembalikan dengan metode asal dari kas shift.
    [HttpPost("retur")]
    public async Task<ActionResult<ReturJualDto>> Retur(ReturJualRequest input)
    {
        var shift = await ShiftSayaAsync();
        if (shift is null) return Conflict("Buka shift kasir dulu: uang retur dikeluarkan dari kas shift.");
        var p = await db.PenjualanApotek.Include(x => x.Item).FirstOrDefaultAsync(x => x.Id == input.PenjualanId && x.FacilityId == FacilityId);
        if (p is null) return NotFound("Transaksi asal tidak ditemukan.");
        if (input.Item.Count == 0) return BadRequest("Pilih minimal satu obat yang diretur.");
        if (input.Item.Select(i => i.ItemId).Distinct().Count() != input.Item.Count) return BadRequest("Ada obat yang tercatat dua kali.");
        foreach (var ri in input.Item)
        {
            var it = p.Item.FirstOrDefault(x => x.Id == ri.ItemId);
            if (it is null) return BadRequest("Ada obat yang bukan bagian dari transaksi ini.");
            if (it.Racikan is not null) return BadRequest($"{it.NamaObat} adalah bahan racikan: racikan tidak bisa diretur.");
            if (KategoriObat.IsTerkendali(it.Kategori)) return BadRequest($"{it.NamaObat}: narkotika/psikotropika tidak bisa diretur.");
            if (ri.Jumlah > it.Jumlah - it.Diretur) return BadRequest($"{it.NamaObat}: maksimal {it.Jumlah - it.Diretur} yang masih bisa diretur.");
        }
        // Potongan promo dibagi rata: yang dikembalikan sebanding dengan yang dibayar pasien untuk obat (jasa racik tidak dikembalikan).
        var nilaiObat = p.Subtotal - p.BiayaRacik;
        var faktor = nilaiObat > 0 ? (nilaiObat - p.Diskon) / nilaiObat : 1m;

        await using var tx = await db.Database.BeginTransactionAsync();
        var awalan = $"RTJ-{DateTime.Now:yyMMdd}-";
        var urut = await db.ReturPenjualan.CountAsync(x => x.FacilityId == FacilityId && x.Nomor.StartsWith(awalan)) + 1;
        var retur = new ReturPenjualan
        {
            // Penjualan split: refund dari kas tunai bila ada bagian tunai, selain itu lewat metode non-tunai pertama.
            FacilityId = FacilityId, Nomor = $"{awalan}{urut:D4}", PenjualanId = p.Id, Alasan = input.Alasan.Trim(),
            MetodeBayar = p.MetodeBayar.Contains('+') ? (p.MetodeBayar.Split('+').Contains(PembayaranSplit.Tunai) ? PembayaranSplit.Tunai : p.MetodeBayar.Split('+')[0]) : p.MetodeBayar,
            ShiftId = shift.Id, OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        };
        foreach (var ri in input.Item)
        {
            var it = p.Item.First(x => x.Id == ri.ItemId);
            var refund = Math.Round(it.Harga * ri.Jumlah * faktor, 0, MidpointRounding.AwayFromZero);
            string? batch = null;
            if (ri.Kondisi == "BAIK")
            {
                // Obat kondisi baik kembali ke stok, ke batch asal (kedaluwarsanya tetap benar).
                await db.ObatApotek.Where(o => o.Id == it.ObatId).ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok + ri.Jumlah));
                batch = await StokBatchService.KembalikanAsync(db, FacilityId, null, it.ObatId, it.NoBatch, ri.Jumlah);
                db.MutasiStok.Add(new MutasiStok
                {
                    FacilityId = FacilityId, ObatApotekId = it.ObatId, Jenis = JenisMutasi.ReturJual, Jumlah = ri.Jumlah, NoBatch = batch,
                    StokSesudah = await db.ObatApotek.Where(o => o.Id == it.ObatId).Select(o => o.Stok).FirstAsync(),
                    Keterangan = $"Retur pasien {retur.Nomor} (struk {p.Nomor}): {retur.Alasan}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
                });
            }
            it.Diretur += ri.Jumlah;
            retur.Item.Add(new ReturPenjualanItem { PenjualanItemId = it.Id, ObatId = it.ObatId, NamaObat = it.NamaObat, Jumlah = ri.Jumlah, Kondisi = ri.Kondisi, Refund = refund, NoBatch = batch });
        }
        retur.TotalRefund = retur.Item.Sum(i => i.Refund);
        if (retur.MetodeBayar == "TUNAI")
        {
            var (tunai, _, _, _, returTunai) = await HitungShiftAsync(shift.Id);
            if (shift.ModalAwal + tunai - returTunai < retur.TotalRefund) return Conflict("Uang tunai di kas shift tidak cukup untuk retur ini.");
        }
        db.ReturPenjualan.Add(retur);
        // Pusat: koreksi pendapatan (nilai negatif → jurnal pembalik), tidak dihitung sebagai kunjungan.
        Outlet.Kiriman.Catat(db, Outlet.Kiriman.ReturPenjualan, $"Retur penjualan {retur.Nomor} (struk {p.Nomor})", -retur.TotalRefund,
            new(null, "Kasir apotek", null, "Kasir", DateOnly.FromDateTime(retur.Waktu)));
        Audit.Catat(db, User, "Retur Penjualan", $"Retur {retur.Nomor}", "Struk " + p.Nomor, null,
            $"{string.Join(", ", retur.Item.Select(i => $"{i.NamaObat}×{i.Jumlah} ({i.Kondisi})"))} · refund Rp{retur.TotalRefund:N0} {retur.MetodeBayar}", retur.Alasan);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return KeDto(retur, p.Nomor);
    }

    // GET /api/apotek/kasir/retur?tanggal=2026-11-30  -> retur penjualan satu hari
    [HttpGet("retur")]
    public async Task<List<ReturJualDto>> DaftarRetur([FromQuery] DateOnly? tanggal)
    {
        var hari = (tanggal ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(TimeOnly.MinValue);
        var daftar = await db.ReturPenjualan.AsNoTracking().Include(r => r.Item).Include(r => r.Penjualan)
            .Where(r => r.FacilityId == FacilityId && r.Waktu >= hari && r.Waktu < hari.AddDays(1)).OrderByDescending(r => r.Id).ToListAsync();
        return daftar.Select(r => KeDto(r, r.Penjualan?.Nomor ?? "")).ToList();
    }

    private static ReturJualDto KeDto(ReturPenjualan r, string nomorJual) => new(r.Id, r.Nomor, nomorJual, r.Waktu, r.Alasan, r.TotalRefund, r.MetodeBayar, r.OlehNama,
        r.Item.Select(i => new ReturJualItemDto(i.NamaObat, i.Jumlah, i.Kondisi, i.Refund, i.NoBatch)).ToList());

    // GET /api/apotek/kasir/penjualan?tanggal=2026-11-27  -> transaksi satu hari + rekap per metode (tutup kasir)
    [HttpGet("penjualan")]
    public async Task<RingkasanHarian> Penjualan([FromQuery] DateOnly? tanggal)
    {
        var hari = (tanggal ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(TimeOnly.MinValue);
        var daftar = await db.PenjualanApotek.AsNoTracking().Include(p => p.Item).Include(p => p.Racikan)
            .Where(p => p.FacilityId == FacilityId && p.Waktu >= hari && p.Waktu < hari.AddDays(1))
            .OrderByDescending(p => p.Waktu).ToListAsync();
        var struk = new List<StrukDto>();
        foreach (var p in daftar) struk.Add(await StrukAsync(p));
        return new RingkasanHarian(daftar.Count, daftar.Sum(p => p.Total),
            daftar.GroupBy(p => p.MetodeBayar).ToDictionary(g => g.Key, g => g.Sum(p => p.Total)), struk);
    }

    // GET /api/apotek/kasir/penjualan/12  -> struk untuk dicetak ulang
    [HttpGet("penjualan/{id:int}")]
    public async Task<ActionResult<StrukDto>> Struk(int id)
    {
        var p = await db.PenjualanApotek.AsNoTracking().Include(x => x.Item).Include(x => x.Racikan).FirstOrDefaultAsync(x => x.Id == id && x.FacilityId == FacilityId);
        return p is null ? NotFound("Transaksi tidak ditemukan.") : await StrukAsync(p);
    }

    // ================= Buku register narkotika / psikotropika =================

    // GET /api/apotek/kasir/terkendali  -> daftar narkotika/psikotropika dengan stok dan saldo register (harus sama)
    [HttpGet("terkendali")]
    public async Task<List<ObatTerkendaliDto>> Terkendali()
    {
        var obat = await db.ObatApotek.AsNoTracking()
            .Where(o => o.FacilityId == FacilityId && (o.Kategori == KategoriObat.Narkotika || o.Kategori == KategoriObat.Psikotropika))
            .OrderBy(o => o.Kategori).ThenBy(o => o.Nama).ToListAsync();
        var saldo = await db.RegisterNarkotika.AsNoTracking().Where(r => r.FacilityId == FacilityId)
            .GroupBy(r => r.ObatApotekId).Select(g => new { g.Key, Id = g.Max(r => r.Id) }).ToListAsync();
        var terakhir = await db.RegisterNarkotika.AsNoTracking().Where(r => saldo.Select(s => s.Id).Contains(r.Id))
            .ToDictionaryAsync(r => r.ObatApotekId, r => r.Saldo);
        return obat.Select(o => new ObatTerkendaliDto(o.Id, o.Nama, o.Kategori, o.Satuan, o.Stok, terakhir.GetValueOrDefault(o.Id))).ToList();
    }

    // GET /api/apotek/kasir/register?obatId=3&bulan=2026-11  -> catatan register (terbaru di atas)
    [HttpGet("register")]
    public async Task<List<RegisterDto>> Register([FromQuery] int? obatId, [FromQuery] string? bulan)
    {
        var q = db.RegisterNarkotika.AsNoTracking().Include(r => r.Obat).Where(r => r.FacilityId == FacilityId);
        if (obatId is int id) q = q.Where(r => r.ObatApotekId == id);
        if (DateTime.TryParse($"{bulan}-01", out var awal)) q = q.Where(r => r.Waktu >= awal && r.Waktu < awal.AddMonths(1));
        return await q.OrderByDescending(r => r.Id).Take(500)
            .Select(r => new RegisterDto(r.Id, r.ObatApotekId, r.Obat!.Nama, r.Obat.Kategori, r.Waktu, r.Jenis, r.Jumlah, r.Saldo, r.NoDokumen,
                r.Dokter, r.NamaPasien, r.AlamatPasien, r.Keterangan, r.OlehNama)).ToListAsync();
    }

    // POST /api/apotek/kasir/register/terima  -> penerimaan narkotika/psikotropika dari PBF (stok & register bertambah)
    [HttpPost("register/terima")]
    public async Task<IActionResult> TerimaTerkendali(TerimaTerkendaliRequest input)
    {
        var o = await db.ObatApotek.FirstOrDefaultAsync(x => x.Id == input.ObatId && x.FacilityId == FacilityId);
        if (o is null) return NotFound("Obat tidak ditemukan.");
        if (!o.Terkendali) return BadRequest("Obat ini bukan narkotika/psikotropika.");

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.ObatApotek.Where(x => x.Id == o.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.Stok, x => x.Stok + input.Jumlah));
        var saldo = await db.ObatApotek.Where(x => x.Id == o.Id).Select(x => x.Stok).FirstAsync();
        var noBatch = input.NoBatch.Trim();
        if (StokBatchService.SudahKedaluwarsa(input.Kedaluwarsa, DateOnly.FromDateTime(DateTime.Now))) return BadRequest("Obat yang sudah kedaluwarsa tidak boleh diterima.");
        await StokBatchService.TambahAsync(db, FacilityId, null, o.Id, noBatch, input.Kedaluwarsa, input.Jumlah, "PENERIMAAN");
        db.MutasiStok.Add(new MutasiStok
        {
            FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = JenisMutasi.Masuk, Jumlah = input.Jumlah, StokSesudah = saldo, NoBatch = $"{noBatch}×{input.Jumlah}",
            Keterangan = $"Penerimaan {input.Pemasok.Trim()} ({input.NoFaktur.Trim()})", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        db.RegisterNarkotika.Add(new RegisterNarkotika
        {
            FacilityId = FacilityId, ObatApotekId = o.Id, Jenis = JenisRegister.Masuk, Jumlah = input.Jumlah, Saldo = saldo,
            NoDokumen = input.NoFaktur.Trim(), Keterangan = $"{input.Pemasok.Trim()} · batch {noBatch} ED {input.Kedaluwarsa}", OlehUserId = User.GetUserId(), OlehNama = NamaSaya,
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // GET /api/apotek/kasir/register/rekap?bulan=2026-11  -> rekap bulanan per obat (bahan laporan SIPNAP)
    [HttpGet("register/rekap")]
    public async Task<ActionResult<List<RekapBulanan>>> Rekap([FromQuery] string bulan)
    {
        var hasil = await SipnapService.RekapAsync(db, FacilityId, bulan);
        return hasil is null ? BadRequest("Format bulan YYYY-MM.") : hasil;
    }

    // POST /api/apotek/kasir/register/rekap/kirim?bulan=2026-11  -> kirim rekap SIPNAP ke pusat sekarang (manual / kirim ulang).
    // Tanpa tombol ini pun SIPNAP bulan lalu dikirim otomatis (SipnapOtomatisService). Kirim ulang = laporan pusat diperbarui, bukan dobel.
    [HttpPost("register/rekap/kirim")]
    public async Task<IActionResult> KirimSipnap([FromQuery] string bulan)
    {
        var jumlah = await SipnapService.KirimAsync(db, FacilityId, bulan, NamaSaya, otomatis: false);
        if (jumlah is null) return BadRequest("Format bulan YYYY-MM.");
        Audit.Catat(db, User, "SIPNAP", $"Rekap {bulan}", "Dikirim ke pusat", null, $"{jumlah} obat");
        await db.SaveChangesAsync();
        return Accepted(new { bulan, jumlahObat = jumlah, pesan = "Laporan masuk antrean kiriman dan terkirim ke pusat saat online." });
    }

    // GET /api/apotek/kasir/register/sipnap-terkirim  -> riwayat pengiriman SIPNAP (otomatis / manual)
    [HttpGet("register/sipnap-terkirim")]
    public async Task<List<SipnapTerkirim>> SipnapTerkirim() =>
        await db.SipnapTerkirim.AsNoTracking().Where(x => x.FacilityId == FacilityId).OrderByDescending(x => x.Id).Take(36).ToListAsync();
}
