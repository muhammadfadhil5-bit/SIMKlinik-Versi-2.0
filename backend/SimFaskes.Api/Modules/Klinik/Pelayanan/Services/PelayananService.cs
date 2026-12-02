using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

// Logika detail pelayanan, pembayaran kasir, dan penyerahan obat farmasi.
// Harga SELALU dihitung di server dari tarif poli dan master obat/lab, bukan dari angka yang dikirim browser.
public class PelayananService(AppDbContext db, KunjunganService kunjungan, TindakanService tindakanLayanan)
{
    public const string PenjaminBpjs = "BPJS Kesehatan";
    public const int BatasUkuranDetail = 64 * 1024;

    /// <summary>Kunci yang hanya boleh diisi server (lewat pembayaran dan penyerahan obat).</summary>
    public static readonly string[] KunciServer = ["dibayar", "metode", "total", "obatDiserahkan", "catatanKasir", "labLunas"];

    /// <summary>Id pemeriksaan lab rawat jalan yang sudah dibayar dulu di kasir (kunci server "labLunas").</summary>
    public static HashSet<int> LabLunas(JsonObject detail) =>
        (detail["labLunas"] as JsonArray ?? []).Select(x => x is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0).Where(i => i > 0).ToHashSet();

    public async Task<JsonObject> BacaDetailAsync(int kunjunganId)
    {
        var data = await db.KunjunganDetail.AsNoTracking().Where(d => d.KunjunganId == kunjunganId).Select(d => d.Data).FirstOrDefaultAsync();
        return data is null ? new JsonObject() : JsonNode.Parse(data)?.AsObject() ?? new JsonObject();
    }

    /// <summary>Gabungkan perubahan ke detail tersimpan (per kunci paling atas).</summary>
    public async Task SimpanDetailAsync(int kunjunganId, JsonObject perubahan, string userId, bool dariServer = false)
    {
        var detail = await BacaDetailAsync(kunjunganId);
        // Order lab dari petugas/dokter: hasil hanya boleh diisi bila sudah dibayar (pasien umum) atau ditanggung penjamin;
        // hasil yang sudah divalidasi hanya bisa diulang lewat "Periksa ulang"; pemeriksaan yang sudah dibayar tidak bisa dihapus.
        if (!dariServer && perubahan["labOrders"] is JsonArray labBaru) await CekOrderLabAsync(kunjunganId, detail, labBaru);
        foreach (var (kunci, nilai) in perubahan)
        {
            if (!dariServer && KunciServer.Contains(kunci)) continue;
            detail[kunci] = nilai?.DeepClone();
        }
        var json = detail.ToJsonString();
        if (json.Length > BatasUkuranDetail) throw new AturanException(400, "Detail pelayanan terlalu besar.");

        var baris = await db.KunjunganDetail.FirstOrDefaultAsync(d => d.KunjunganId == kunjunganId);
        if (baris is null) db.KunjunganDetail.Add(new KunjunganDetail { KunjunganId = kunjunganId, Data = json, OlehUserId = userId });
        else { baris.Data = json; baris.DiubahPada = DateTime.Now; baris.OlehUserId = userId; }

        // Alergi dari triase disalin ke data pasien, supaya ikut tampil di kunjungan berikutnya, IGD, rawat inap, dan farmasi.
        if ((perubahan["vital"] as JsonObject)?["alergi"] is JsonValue nilaiAlergi && nilaiAlergi.TryGetValue<string>(out var teksAlergi)
            && Pasien.RapikanAlergi(teksAlergi) is { } alergi)
        {
            var pasien = await db.Kunjungan.Where(k => k.Id == kunjunganId).Select(k => k.Pasien).FirstOrDefaultAsync();
            if (pasien is not null) { db.Pasien.Attach(pasien); pasien.Alergi = alergi; }
        }
        await db.SaveChangesAsync();
    }

    private static string Teks(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
    private static bool Benar(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    private static int IdLab(JsonNode? n) => n?["id"] is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;

    /// <summary>Aturan "bayar dulu → periksa → hasil" untuk lab rawat jalan (pasien Umum).</summary>
    private async Task CekOrderLabAsync(int kunjunganId, JsonObject detailLama, JsonArray labBaru)
    {
        var lama = (detailLama["labOrders"] as JsonArray ?? []).Where(x => IdLab(x) > 0).ToDictionary(IdLab, x => x!);
        var baru = labBaru.Where(x => IdLab(x) > 0).ToDictionary(IdLab, x => x!);
        var lunas = LabLunas(detailLama);
        foreach (var (id, l) in lama)
        {
            if (lunas.Contains(id) && !baru.ContainsKey(id))
                throw new AturanException(409, $"Pemeriksaan {Teks(l["nama"])} sudah dibayar, tidak bisa dihapus dari order.");
            if (Benar(l["valid"]) && (!baru.TryGetValue(id, out var b) || !Benar(b["valid"]) || Teks(b["hasil"]) != Teks(l["hasil"])))
                throw new AturanException(409, $"Hasil {Teks(l["nama"])} sudah divalidasi. Untuk mengubahnya pakai \"Periksa ulang\".");
        }
        var perluBayar = baru.Where(x => (Benar(x.Value["valid"]) || Teks(x.Value["hasil"]).Trim() != "")
            && !(lama.TryGetValue(x.Key, out var l) && Benar(l["valid"])) && !lunas.Contains(x.Key)).ToList();
        if (perluBayar.Count == 0) return;
        var penjamin = await db.Kunjungan.Where(k => k.Id == kunjunganId).Select(k => k.Penjamin).FirstAsync();
        if (KategoriPenjamin.Menanggung(penjamin)) return;   // BPJS / asuransi menanggung lab: boleh langsung diperiksa
        throw new AturanException(409, $"Biaya lab ({string.Join(", ", perluBayar.Select(x => Teks(x.Value["nama"])))}) belum dibayar. " +
            "Pasien umum bayar lab dulu di kasir sebelum hasil diisi.");
    }

    /// <summary>Lab rawat jalan yang belum dibayar (pasien umum) beserta harganya dari master.</summary>
    public async Task<(List<PemeriksaanLab> Lab, string Penjamin)> LabBelumDibayarAsync(int facilityId, int kunjunganId)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        var (_, lab, _) = BacaPesanan(await BacaDetailAsync(kunjunganId));   // sudah tanpa lab yang lunas
        var master = await db.PemeriksaanLab.AsNoTracking().Where(l => l.FacilityId == facilityId && lab.Contains(l.Id)).ToListAsync();
        return (master.OrderBy(l => lab.IndexOf(l.Id)).ToList(), k.Penjamin);
    }

    /// <summary>
    /// Bayar lab DULU di kasir (rawat jalan, pasien umum), sebelum lab memeriksa. Split payment & shift kasir sama dengan tagihan biasa.
    /// Lab yang lunas dicatat di detail (kunci server "labLunas") dan tidak ditagih lagi di tagihan akhir.
    /// </summary>
    public async Task<(PembayaranLab Bayar, HasilSplit Split)> BayarLabAsync(int facilityId, int kunjunganId, string? metode, List<BarisBayarInput>? baris, string userId)
    {
        var k = await db.Kunjungan.Include(x => x.Poli).AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status is not (StatusKunjungan.SupportingService or StatusKunjungan.InConsultation))
            throw new AturanException(409, k.Status == StatusKunjungan.Billing
                ? "Kunjungan sudah di kasir untuk tagihan akhir; biaya lab ikut tagihan itu."
                : "Bayar lab dulu hanya untuk pasien yang sedang dirujuk ke laboratorium.");
        if (KategoriPenjamin.Menanggung(k.Penjamin)) throw new AturanException(409, $"Lab pasien {k.Penjamin} ditanggung penjamin, tidak perlu dibayar dulu.");
        var (lab, _) = await LabBelumDibayarAsync(facilityId, kunjunganId);
        if (lab.Count == 0) throw new AturanException(409, "Tidak ada biaya lab yang belum dibayar.");
        var total = lab.Sum(l => l.Harga);
        var split = PembayaranSplit.Dari(total, baris, metode);
        var shift = await ShiftKasirService.TerbukaAsync(db, facilityId, userId);
        if (total > 0 && shift is null) throw new AturanException(409, "Buka shift kasir dulu (modal awal) sebelum menerima pembayaran.");
        var ke = await db.PembayaranLab.CountAsync(p => p.FacilityId == facilityId && p.KunjunganId == kunjunganId) + 1;
        var bayar = new PembayaranLab
        {
            FacilityId = facilityId, KunjunganId = kunjunganId, Nomor = $"LAB-{k.NomorAntrean}-{ke}", Penjamin = k.Penjamin,
            LabIds = string.Join(",", lab.Select(l => l.Id)), Rincian = string.Join("\n", lab.Select(l => $"{l.Nama} · {l.Harga:0}")),
            Total = total, MetodeBayar = total == 0 ? "-" : split.Label, ShiftId = total > 0 ? shift?.Id : null, OlehUserId = userId,
        };
        await using var tx = await db.Database.BeginTransactionAsync();
        db.PembayaranLab.Add(bayar);
        await db.SaveChangesAsync();
        await PembayaranSplit.SimpanAsync(db, facilityId, "LAB", bayar.Id, bayar.Nomor, split, bayar.ShiftId, userId);
        Outlet.Kiriman.Catat(db, Outlet.Kiriman.PembayaranLab, $"Pembayaran lab {k.NomorAntrean} ({bayar.MetodeBayar})", total,
            new(k.Penjamin, k.Poli?.Nama, null, Tanggal: k.Tanggal));
        await db.SaveChangesAsync();
        var detail = await BacaDetailAsync(kunjunganId);
        var lunas = LabLunas(detail);
        lunas.UnionWith(lab.Select(l => l.Id));
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["labLunas"] = new JsonArray(lunas.Select(i => (JsonNode)i).ToArray()) }, userId, true);
        await tx.CommitAsync();
        return (bayar, split);
    }

    /// <summary>
    /// Periksa ulang (retest) satu hasil lab rawat jalan, tanpa biaya: hasil lama disimpan di riwayat, hasil dikosongkan,
    /// dan pasien kembali ke antrean laboratorium. Hanya sebelum kunjungan masuk kasir.
    /// </summary>
    public async Task<(string Nama, string HasilLama)> PeriksaUlangAsync(int facilityId, int kunjunganId, int labId, string alasan, string userId, string namaUser)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status is not (StatusKunjungan.InConsultation or StatusKunjungan.SupportingService))
            throw new AturanException(409, "Periksa ulang hanya bisa sebelum pasien masuk kasir.");
        if (string.IsNullOrWhiteSpace(alasan) || alasan.Trim().Length < 3) throw new AturanException(400, "Tulis alasan periksa ulang (mis. sampel hemolisis).");
        var detail = await BacaDetailAsync(kunjunganId);
        var orders = detail["labOrders"] as JsonArray ?? [];
        var order = orders.FirstOrDefault(x => IdLab(x) == labId) as JsonObject ?? throw new AturanException(404, "Pemeriksaan tidak ada di order kunjungan ini.");
        if (!Benar(order["valid"])) throw new AturanException(409, "Hasil pemeriksaan ini belum divalidasi; isi saja hasilnya.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var hasilLama = Teks(order["hasil"]);
        db.RiwayatHasilLab.Add(new RiwayatHasilLab
        {
            FacilityId = facilityId, KunjunganId = kunjunganId, PemeriksaanLabId = labId, NamaPemeriksaan = Teks(order["nama"]),
            HasilLama = Teks(order["hasil"]), Alasan = alasan.Trim()[..Math.Min(300, alasan.Trim().Length)], OlehNama = namaUser, OlehUserId = userId,
        });
        order["valid"] = false;
        order["hasil"] = "";
        order["periksaUlang"] = (order["periksaUlang"] is JsonValue v && v.TryGetValue<int>(out var n) ? n : 0) + 1;
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["labOrders"] = orders.DeepClone() }, userId, true);
        // Kembali ke antrean lab (dari dokter); bila pasien masih di lab, status tetap.
        if (k.Status == StatusKunjungan.InConsultation)
            await kunjungan.PindahStatusAsync(facilityId, kunjunganId, StatusKunjungan.SupportingService, [SimFaskes.Api.Auth.Roles.Dokter], userId);
        await tx.CommitAsync();
        return (Teks(order["nama"]), hasilLama);
    }

    /// <summary>
    /// Baca resep (obatId, jumlah), order lab (id), dan tindakan (id, jumlah) dari detail.
    /// Racikan (obatId negatif) dipecah menjadi obat penyusunnya, karena stok dan harga dihitung per obat.
    /// </summary>
    private static (List<(int ObatId, int Jumlah)> Resep, List<int> Lab, List<(int Id, int Jumlah)> Tindakan) BacaPesanan(JsonObject detail)
    {
        static int Angka(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
        var resep = new List<(int ObatId, int Jumlah)>();
        foreach (var r in detail["resep"] as JsonArray ?? [])
        {
            if (r?["racikan"]?["komponen"] is JsonArray komponen)
                resep.AddRange(komponen.Select(c => (Angka(c?["obatId"]), Angka(c?["jumlah"]))));
            else resep.Add((Angka(r?["obatId"]), Angka(r?["jumlah"])));
        }
        // Obat yang sama di resep biasa dan racikan dijumlahkan.
        resep = resep.Where(r => r.ObatId > 0 && r.Jumlah > 0).GroupBy(r => r.ObatId).Select(g => (g.Key, g.Sum(x => x.Jumlah))).ToList();
        var lunas = LabLunas(detail);
        var lab = (detail["labOrders"] as JsonArray ?? [])
            .Select(l => Angka(l?["id"])).Where(id => id > 0 && !lunas.Contains(id)).ToList();
        var tindakan = (detail["tindakan"] as JsonArray ?? [])
            .Select(t => (Id: Angka(t?["id"]), Jumlah: Math.Max(1, Angka(t?["jumlah"])))).Where(t => t.Id > 0).ToList();
        return (resep, lab, tindakan);
    }

    /// <summary>Catat pembayaran di kasir. Bila tidak ada resep, kunjungan langsung selesai.</summary>
    public async Task<Pembayaran> BayarAsync(int facilityId, int kunjunganId, string? metode, string userId, IEnumerable<string> roles, List<BarisBayarInput>? baris = null)
    {
        var k = await db.Kunjungan.Include(x => x.Poli).Include(x => x.Dokter).AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing) throw new AturanException(409, "Kunjungan ini belum atau sudah tidak di kasir.");
        if (await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId)) throw new AturanException(409, "Kunjungan ini sudah dibayar.");

        var detail = await BacaDetailAsync(kunjunganId);
        var (resep, lab, tindakan) = BacaPesanan(detail);
        var bpjs = k.Penjamin == PenjaminBpjs;

        var obat = await db.ObatKlinik.Where(o => o.FacilityId == facilityId && resep.Select(r => r.ObatId).Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var labMaster = await db.PemeriksaanLab.Where(l => l.FacilityId == facilityId && lab.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
        if (resep.Any(r => !obat.ContainsKey(r.ObatId))) throw new AturanException(400, "Ada obat di resep yang tidak terdaftar di farmasi klinik ini.");
        // Resep baru diteruskan ke farmasi setelah dibayar: stok tiap obat (yang belum kedaluwarsa) harus cukup. Bila kurang, kasir
        // mengganti dengan obat setara (zat aktif, kekuatan, bentuk sama) atau mengembalikan resep ke dokter. Bayar ulang setelah obat
        // diserahkan (koreksi kasir) tidak dicek lagi.
        if (!(detail["obatDiserahkan"] is JsonValue sudahDiserahkan && sudahDiserahkan.TryGetValue<bool>(out var diserahkan) && diserahkan))
            foreach (var (obatId, jumlahResep) in resep)
            {
                var tersedia = await StokBatchService.BolehDijualAsync(db, facilityId, obatId, null, obat[obatId].Stok);
                if (tersedia < jumlahResep)
                    throw new AturanException(409, $"Stok {obat[obatId].Nama} tidak cukup (tersedia {tersedia}, resep {jumlahResep}). " +
                        "Ganti dengan obat setara atau kembalikan resep ke dokter.");
            }
        if (lab.Any(id => !labMaster.ContainsKey(id))) throw new AturanException(400, "Ada pemeriksaan lab yang tidak terdaftar di klinik ini.");
        var tindakanMaster = await db.TindakanMedis.Where(t => t.FacilityId == facilityId && tindakan.Select(x => x.Id).Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        if (tindakan.Any(t => !tindakanMaster.ContainsKey(t.Id))) throw new AturanException(400, "Ada tindakan yang tidak terdaftar di klinik ini.");

        var item = new List<PembayaranItem> { new() { Jenis = JenisTagihan.Konsultasi, Nama = $"Konsultasi {k.Poli!.Nama}", Harga = k.Poli.Tarif, Jumlah = 1 } };
        item.AddRange(tindakan.Select(t => new PembayaranItem { Jenis = JenisTagihan.Tindakan, Nama = tindakanMaster[t.Id].Nama, Harga = tindakanMaster[t.Id].Harga, Jumlah = t.Jumlah }));
        item.AddRange(lab.Select(id => new PembayaranItem { Jenis = JenisTagihan.Lab, Nama = labMaster[id].Nama, Harga = labMaster[id].Harga, Jumlah = 1 }));
        item.AddRange(resep.Select(r => new PembayaranItem { Jenis = JenisTagihan.Obat, Nama = obat[r.ObatId].Nama, Harga = obat[r.ObatId].Harga, Jumlah = r.Jumlah }));
        // Tindakan yang dicatat petugas langsung (mis. perawat ganti balut, kontrol pasca operasi) + BHP yang dipakai, tarif snapshot.
        var tindakanManual = await db.TindakanPasien.AsNoTracking().Include(t => t.Bhp)
            .Where(t => t.FacilityId == facilityId && t.Konteks == "RJ" && t.RefId == kunjunganId && t.Sumber == "MANUAL" && t.Status == StatusTindakan.Aktif).ToListAsync();
        foreach (var t in tindakanManual)
        {
            item.Add(new PembayaranItem { Jenis = JenisTagihan.Tindakan, Nama = t.NamaTindakan, Harga = t.Tarif, Jumlah = t.Jumlah });
            item.AddRange(t.Bhp.Select(b => new PembayaranItem { Jenis = JenisTagihan.Tindakan, Nama = $"BHP {b.Nama}", Harga = b.Harga, Jumlah = b.Jumlah }));
        }
        // Item non-medis yang ditambahkan kasir (biaya administrasi, materai): selalu dibayar pasien.
        item.AddRange((await db.ItemTambahanTagihan.AsNoTracking().Where(t => t.FacilityId == facilityId && t.Konteks == "RJ" && t.RefId == kunjunganId).ToListAsync())
            .Select(t => new PembayaranItem { Jenis = JenisTagihan.Administrasi, Nama = t.Nama, Harga = t.Harga, Jumlah = t.Jumlah }));
        decimal Jumlah(string jenis) => item.Where(i => i.Jenis == jenis).Sum(i => i.Harga * i.Jumlah);

        var bayar = new Pembayaran
        {
            KunjunganId = kunjunganId, FacilityId = facilityId, Tanggal = k.Tanggal, Penjamin = k.Penjamin,
            Konsultasi = Jumlah(JenisTagihan.Konsultasi), Lab = Jumlah(JenisTagihan.Lab), Obat = Jumlah(JenisTagihan.Obat),
            Tindakan = Jumlah(JenisTagihan.Tindakan), Administrasi = Jumlah(JenisTagihan.Administrasi), Item = item, OlehUserId = userId,
        };
        // Promo obat dari pusat: otomatis untuk pasien umum/asuransi (bukan BPJS), dihitung dari master obat di server.
        var promo = bpjs ? new HasilPromo(0, null, null) : PromoService.Hitung(await PromoService.BerlakuAsync(db, facilityId, DateOnly.FromDateTime(DateTime.Now)),
            resep.Select(r => new BarisPromo(obat[r.ObatId].KodePusat, obat[r.ObatId].KategoriPusat, obat[r.ObatId].Harga, r.Jumlah)).ToList());
        bayar.Diskon = promo.Diskon;
        bayar.Promo = promo.Keterangan;
        bayar.TotalLayanan = bayar.Konsultasi + bayar.Tindakan + bayar.Lab + bayar.Obat + bayar.Administrasi - bayar.Diskon;
        // Multi-penjamin: BPJS / asuransi swasta menanggung tagihan (pasien Rp0) kecuali item yang dipindah kasir ke tagihan pribadi.
        var rincian = await TagihanLayanan.RawatJalanAsync(db, k, await BarisRawatJalanAsync(facilityId, kunjunganId));
        bayar.DibayarPasien = KategoriPenjamin.Menanggung(k.Penjamin) ? rincian.TotalPasien : bayar.TotalLayanan;
        bayar.DitanggungPenjamin = bayar.TotalLayanan - bayar.DibayarPasien;
        // Split payment: satu tagihan bisa dibayar beberapa metode; tervalidasi di server (lunas tepat, kembalian hanya dari tunai).
        var split = PembayaranSplit.Dari(bayar.DibayarPasien, baris, metode);
        var metodeBayar = bayar.DibayarPasien == 0 ? k.Penjamin : split.Label;
        // Uang pasien hanya boleh diterima di dalam shift kasir yang terbuka (tagihan Rp0 untuk pasien tidak memakai laci kas).
        var shift = await ShiftKasirService.TerbukaAsync(db, facilityId, userId);
        if (bayar.DibayarPasien > 0 && shift is null) throw new AturanException(409, "Buka shift kasir dulu (modal awal) sebelum menerima pembayaran.");
        bayar.MetodeBayar = metodeBayar;
        bayar.ShiftId = bayar.DibayarPasien > 0 ? shift?.Id : null;

        await using var tx = await db.Database.BeginTransactionAsync();
        db.Pembayaran.Add(bayar);
        // Kunjungan selesai dibayar: undangan penilaian kepuasan (link + QR di slip, atau diisi di tablet kasir).
        await PenilaianService.UndangAsync(db, facilityId, "RJ", kunjunganId, k.PasienId, $"{k.Poli!.Nama}{(k.Dokter is null ? "" : " · " + k.Dokter.Nama)}");
        await PembayaranSplit.SimpanAsync(db, facilityId, "RJ", kunjunganId, k.NomorAntrean, split, bayar.ShiftId, userId);
        bayar.Kembalian = split.Kembalian;
        // Tindakan pilihan dokter dicatat sebagai tindakan pasien (jasa medis dokter pemeriksa) saat dibayar.
        await tindakanLayanan.CatatDariRawatJalanAsync(facilityId, k, tindakan.Select(t => (tindakanMaster[t.Id], t.Jumlah)), userId, "Kasir");
        if (promo.Promo is { } dipakai)
            Outlet.Kiriman.CatatData(db, Outlet.Kiriman.PemakaianPromo, $"Promo {dipakai.Kode} di {k.NomorAntrean}",
                new { promoId = dipakai.KodePusat, transaksi = k.NomorAntrean, diskon = promo.Diskon });
        // Uang yang diterima kasir dikirim ke cloud ERP (cloud membuat jurnal pendapatan otomatis).
        Outlet.Kiriman.Catat(db, Outlet.Kiriman.PembayaranRawatJalan,
            $"Pembayaran {k.NomorAntrean} {k.Poli!.Nama} ({metodeBayar})", bayar.DibayarPasien,
            new(k.Penjamin, k.Poli.Nama, k.Dokter?.Nama, Tanggal: k.Tanggal));
        await db.SaveChangesAsync();
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["dibayar"] = true, ["metode"] = metodeBayar, ["total"] = bayar.DibayarPasien }, userId, true);
        // Tanpa resep, atau obat sudah diserahkan sebelumnya (bayar ulang setelah koreksi): kunjungan langsung selesai.
        var obatSudahDiserahkan = detail["obatDiserahkan"] is JsonValue sudah && sudah.TryGetValue<bool>(out var ya) && ya;
        if (resep.Count == 0 || obatSudahDiserahkan) await kunjungan.PindahStatusAsync(facilityId, kunjunganId, StatusKunjungan.Completed, roles, userId);
        await tx.CommitAsync();
        return bayar;
    }

    /// <summary>
    /// Baris tagihan rawat jalan dengan kunci item (untuk pengelompokan per penjamin & pemindahan ke tagihan pribadi): konsultasi, tindakan
    /// pilihan dokter, tindakan yang dicatat petugas + BHP, lab, obat. Harga dari master (sama dengan hitungan pembayaran).
    /// </summary>
    public async Task<List<BarisTagihan>> BarisRawatJalanAsync(int facilityId, int kunjunganId)
    {
        var k = await db.Kunjungan.Include(x => x.Poli).AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        var (resep, lab, tindakan) = BacaPesanan(await BacaDetailAsync(kunjunganId));
        var obat = await db.ObatKlinik.AsNoTracking().Where(o => resep.Select(r => r.ObatId).Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var labM = await db.PemeriksaanLab.AsNoTracking().Where(l => lab.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
        var tndM = await db.TindakanMedis.AsNoTracking().Where(t => tindakan.Select(x => x.Id).Contains(t.Id)).ToDictionaryAsync(t => t.Id);
        var baris = new List<BarisTagihan> { new(JenisTagihan.Konsultasi, $"Konsultasi {k.Poli?.Nama}", null, 1, k.Poli?.Tarif ?? 0, k.Poli?.Tarif ?? 0, Kunci: "KONSULTASI") };
        baris.AddRange(tindakan.Where(t => tndM.ContainsKey(t.Id)).Select(t => new BarisTagihan(JenisTagihan.Tindakan, tndM[t.Id].Nama, "dokter pemeriksa", t.Jumlah,
            tndM[t.Id].Harga, tndM[t.Id].Harga * t.Jumlah, Kunci: $"TND:{t.Id}")));
        foreach (var t in await db.TindakanPasien.AsNoTracking().Include(t => t.Bhp)
                     .Where(t => t.FacilityId == facilityId && t.Konteks == "RJ" && t.RefId == kunjunganId && t.Sumber == "MANUAL" && t.Status == StatusTindakan.Aktif).ToListAsync())
        {
            baris.Add(new BarisTagihan(JenisTagihan.Tindakan, t.NamaTindakan, null, t.Jumlah, t.Tarif, t.Tarif * t.Jumlah, t.Waktu, Kunci: $"TINDAKAN:{t.Id}"));
            baris.AddRange(t.Bhp.Select(b => new BarisTagihan(JenisTagihan.Tindakan, $"BHP {b.Nama}", null, b.Jumlah, b.Harga, b.Harga * b.Jumlah, t.Waktu, Kunci: $"TBHP:{b.Id}")));
        }
        baris.AddRange(lab.Where(labM.ContainsKey).Select(id => new BarisTagihan(JenisTagihan.Lab, labM[id].Nama, null, 1, labM[id].Harga, labM[id].Harga, Kunci: $"LAB:{id}")));
        baris.AddRange(resep.Where(r => obat.ContainsKey(r.ObatId)).Select(r => new BarisTagihan(JenisTagihan.Obat, obat[r.ObatId].Nama, null, r.Jumlah,
            obat[r.ObatId].Harga, obat[r.ObatId].Harga * r.Jumlah, Kunci: $"OBAT:{r.ObatId}")));
        return baris;
    }

    /// <summary>Pratinjau promo obat untuk tagihan kunjungan (layar kasir), sebelum dibayar.</summary>
    public async Task<HasilPromo> PratinjauPromoAsync(int facilityId, int kunjunganId)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Penjamin == PenjaminBpjs) return new HasilPromo(0, null, null);
        var (resep, _, _) = BacaPesanan(await BacaDetailAsync(kunjunganId));
        var ids = resep.Select(r => r.ObatId).ToList();
        var obat = await db.ObatKlinik.AsNoTracking().Where(o => o.FacilityId == facilityId && ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        return PromoService.Hitung(await PromoService.BerlakuAsync(db, facilityId, DateOnly.FromDateTime(DateTime.Now)),
            resep.Where(r => obat.ContainsKey(r.ObatId)).Select(r => new BarisPromo(obat[r.ObatId].KodePusat, obat[r.ObatId].KategoriPusat, obat[r.ObatId].Harga, r.Jumlah)).ToList());
    }

    /// <summary>Farmasi menyerahkan obat: stok dikurangi di server, lalu kunjungan selesai.</summary>
    public async Task SerahkanObatAsync(int facilityId, int kunjunganId, string userId, IEnumerable<string> roles)
    {
        var k = await db.Kunjungan.AsNoTracking().FirstOrDefaultAsync(x => x.Id == kunjunganId && x.FacilityId == facilityId)
            ?? throw new AturanException(404, "Kunjungan tidak ditemukan.");
        if (k.Status != StatusKunjungan.Billing) throw new AturanException(409, "Kunjungan ini tidak sedang menunggu obat.");
        if (!await db.Pembayaran.AnyAsync(p => p.KunjunganId == kunjunganId)) throw new AturanException(409, "Tagihan belum dibayar di kasir.");
        var detail = await BacaDetailAsync(kunjunganId);
        if (detail["obatDiserahkan"]?.GetValue<bool>() == true) throw new AturanException(409, "Obat sudah diserahkan.");
        var (resep, _, _) = BacaPesanan(detail);

        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var (obatId, jumlah) in resep)
        {
            // Obat dari batch yang sudah kedaluwarsa tidak boleh diserahkan ke pasien.
            var stokObat = await db.ObatKlinik.Where(o => o.Id == obatId && o.FacilityId == facilityId).Select(o => new { o.Nama, o.Stok }).FirstOrDefaultAsync();
            if (stokObat is not null && await StokBatchService.BolehDijualAsync(db, facilityId, obatId, null, stokObat.Stok) < jumlah)
                throw new AturanException(409, $"Stok {stokObat.Nama} yang belum kedaluwarsa tidak cukup. Pisahkan batch kedaluwarsa (retur ke pusat) dan minta stok baru.");
            // Syarat stok cukup dicek di database dalam satu perintah, aman walau dua petugas menekan bersamaan.
            var berubah = await db.ObatKlinik.Where(o => o.Id == obatId && o.FacilityId == facilityId && o.Stok >= jumlah)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Stok, o => o.Stok - jumlah));
            if (berubah == 0)
            {
                var nama = await db.ObatKlinik.Where(o => o.Id == obatId).Select(o => o.Nama).FirstOrDefaultAsync() ?? "obat";
                throw new AturanException(409, $"Stok {nama} tidak cukup.");
            }
            // Riwayat mutasi stok (kartu stok): obat keluar karena resep.
            var sisa = await db.ObatKlinik.Where(o => o.Id == obatId).Select(o => o.Stok).FirstAsync();
            var batch = await StokBatchService.KurangiAsync(db, facilityId, obatId, null, jumlah, lewatiKedaluwarsa: true);
            db.MutasiStok.Add(new MutasiStok
            {
                FacilityId = facilityId, ObatKlinikId = obatId, Jenis = JenisMutasi.KeluarResep, Jumlah = -jumlah, StokSesudah = sisa, NoBatch = batch,
                Keterangan = $"Resep {k.NomorAntrean}", OlehUserId = userId,
            });
        }
        await db.SaveChangesAsync();
        await SimpanDetailAsync(kunjunganId, new JsonObject { ["obatDiserahkan"] = true }, userId, true);
        await kunjungan.PindahStatusAsync(facilityId, kunjunganId, StatusKunjungan.Completed, roles, userId);
        await tx.CommitAsync();
    }
}
