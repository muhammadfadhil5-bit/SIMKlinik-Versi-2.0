using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Outlet;

/// <summary>Tarif dari Master Tarif cloud ERP (disimpan di memori, ditampilkan di Master Poli).</summary>
public record TarifCloud(string Kode, string Nama, string Kategori, decimal Harga, decimal TarifBpjs, string BerlakuDi);

/// <summary>
/// Data cloud → lokal dengan cara "lokal rutin bertanya" (polling): setiap beberapa detik server lokal memanggil
/// GET {cloud}/sync/pull. Cloud adalah pemilik data master (akun petugas dari HR, tarif, master obat, master dokter);
/// server lokal pemilik transaksi. Cabang tidak bisa menambah/mengubah obat dan dokter sendiri.
/// Data hanya diproses ulang saat masterVersion cloud berubah (atau sekali saat server baru menyala).
/// Saat internet mati, server lokal tetap memakai salinan terakhir, jadi petugas tetap bisa login dan bekerja.
/// </summary>
public class SinkronMasterService(IServiceScopeFactory scopes, IHttpClientFactory http, IOptions<OutletOptions> opsi,
    StatusSinkron status, ILogger<SinkronMasterService> logger) : BackgroundService
{
    private readonly SemaphoreSlim kunci = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (OutletAktif.Gabungan || OutletAktif.Portal || string.IsNullOrWhiteSpace(opsi.Value.CloudUrl)) return;
        await Task.Delay(TimeSpan.FromSeconds(5), stop); // beri waktu migrasi & seeder selesai
        await MuatStatusTersimpanAsync(stop);
        while (!stop.IsCancellationRequested)
        {
            await TarikAsync(paksa: false, stop);
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, opsi.Value.JedaTarikDetik)), stop);
        }
    }

    /// <summary>
    /// Satu putaran tarik. Dipanggil berkala (fallback polling), saat WebSocket memberi tahu ada perubahan, dan dari tombol "Tarik data pusat".
    /// Tarikan pertama sejak server menyala = penuh; berikutnya hanya jenis data yang berubah sejak versi terakhir yang diterapkan
    /// (?sejakVersi=N), jadi perubahan yang terlewat saat offline ikut tertarik tanpa menarik ulang semuanya. paksa = tarik penuh.
    /// </summary>
    public async Task TarikAsync(bool paksa, CancellationToken stop = default)
    {
        if (status.SimulasiOffline) return;
        if (!await kunci.WaitAsync(0, stop)) { tarikLagi = true; return; }
        try
        {
            do
            {
                tarikLagi = false;
                await TarikSekaliAsync(paksa, stop);
                paksa = false;
            } while (tarikLagi && !stop.IsCancellationRequested);
        }
        finally
        {
            kunci.Release();
        }
    }

    /// <summary>Tampilkan waktu sinkron terakhir yang tersimpan (sebelum server restart) selagi tarikan pertama berjalan.</summary>
    private async Task MuatStatusTersimpanAsync(CancellationToken stop)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var s = await db.StatusSinkronLokal.AsNoTracking().Join(db.Facility.Where(f => f.Kode == opsi.Value.Kode), x => x.FacilityId, f => f.Id, (x, f) => x)
                .FirstOrDefaultAsync(stop);
            if (s is null) return;
            status.MasterTerakhirTarik ??= s.TerakhirTarik;
            status.TerakhirBerhasil ??= s.TerakhirKirim;
            status.VersiTersimpan = s.MasterVersion;
        }
        catch { /* tabel belum ada / database belum siap: abaikan */ }
    }

    /// <summary>Ada pemberitahuan baru saat tarikan sedang berjalan: ulangi sekali lagi setelah selesai supaya tidak ada yang terlewat.</summary>
    private volatile bool tarikLagi;

    private async Task TarikSekaliAsync(bool paksa, CancellationToken stop)
    {
        try
        {
            var o = opsi.Value;
            var sejak = paksa || status.MasterVersion <= 0 ? 0 : status.MasterVersion;
            var url = $"{o.CloudUrl}/sync/pull?outletId={Uri.EscapeDataString(o.ErpId ?? "")}&outletName={Uri.EscapeDataString(o.ErpNama ?? "")}&sejakVersi={sejak}";
            var data = await http.CreateClient("cloud").GetFromJsonAsync<PaketPull>(url, stop);
            status.MasterTerakhirTarik = DateTime.Now;
            status.TarikTerakhirGalat = null;
            CatatanSinkron.Pulih(CatatanSinkron.Tarik);
            if (data is null || (!paksa && data.MasterVersion == status.MasterVersion)) return;

            if (data.Tariffs is not null)
                status.TarifCloud = data.Tariffs.Where(t => t.Status == "Aktif" && !string.IsNullOrWhiteSpace(t.Code))
                    .Select(t => new TarifCloud(t.Code!, t.Name ?? t.Code!, t.Category ?? "", t.BasePriceRp, t.BpjsTariffRp, t.ApplicableTo ?? "")).ToList();

            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var facilityId = await db.Facility.Where(f => f.Kode == opsi.Value.Kode).Select(f => f.Id).FirstAsync(stop);
            var ringkas = new List<string>();
            // Tiap bagian null = tidak berubah sejak versi terakhir (atau pusat versi lama tidak mengirimnya): data cabang tidak disentuh.
            if (data.OutletUsers is not null)
            {
                var (baru, ubah, nonaktif) = await TerapkanAkunAsync(db, users, data.OutletUsers, stop);
                var reset = await TerapkanResetPasswordAsync(db, users, data.OutletUsers, stop);
                ringkas.Add($"akun +{baru}/~{ubah}/-{nonaktif}, reset password {reset}");
            }
            if (data.Tariffs is not null) ringkas.Add($"tarif poli berubah {await TerapkanTarifAsync(db, status.TarifCloud, stop)}");
            if (data.Tariffs is not null && OutletAktif.Apotek) ringkas.Add(await TerapkanTarifRacikAsync(db, facilityId, data.Tariffs, stop));
            if (data.Tariffs is not null && !OutletAktif.Apotek) ringkas.Add(await TerapkanTarifPusatAsync(db, facilityId, data.Tariffs, stop));
            if (data.Inventory is not null) ringkas.Add($"obat diperbarui {await TerapkanObatAsync(db, facilityId, data.Inventory, stop)}");
            if (data.Doctors is not null && !OutletAktif.Apotek) ringkas.Add($"dokter diperbarui {await TerapkanDokterAsync(db, facilityId, data.Doctors, stop)}");
            if (data.Schedules is not null && !OutletAktif.Apotek) ringkas.Add($"jadwal praktik diperbarui {await TerapkanJadwalPraktikAsync(db, facilityId, data.Schedules, stop)}");
            if (data.Promos is not null) ringkas.Add($"promo {await TerapkanPromoAsync(db, facilityId, data.Promos, stop)}");
            if (data.Transfers is not null) ringkas.Add($"transfer stok {await TerapkanTransferAsync(db, facilityId, data.Transfers, stop)}");
            if (data.StockRequests is not null) { var n = await TerapkanStatusPermintaanAsync(db, facilityId, data.StockRequests, stop); if (n > 0) ringkas.Add($"status permintaan stok {n}"); }
            if (data.Outlet?.Name is { Length: > 0 } namaPusat)
            {
                // Nama cabang mengikuti data cabang di pusat (dikelola SuperAdmin).
                var fasilitas = await db.Facility.FirstAsync(f => f.Id == facilityId, stop);
                if (fasilitas.Nama != namaPusat) { fasilitas.Nama = namaPusat; await db.SaveChangesAsync(stop); }
            }

            status.MasterVersion = data.MasterVersion;
            // Versi & waktu tarik disimpan di database supaya terlihat walau server restart.
            var s = await db.StatusSinkronLokal.FindAsync([facilityId], stop);
            if (s is null) { s = new StatusSinkronLokal { FacilityId = facilityId }; db.StatusSinkronLokal.Add(s); }
            s.MasterVersion = data.MasterVersion;
            s.TerakhirTarik = DateTime.Now;
            await db.SaveChangesAsync(stop);

            var teks = $"Data pusat v{data.MasterVersion} ({(data.Full == false ? $"perubahan sejak v{sejak}: {string.Join(", ", data.Sections ?? [])}" : "penuh")}): "
                + (ringkas.Count > 0 ? string.Join("; ", ringkas) : "tidak ada yang perlu diubah") + ".";
            status.Catat(teks);
            await CatatanSinkron.TulisAsync(scopes, opsi.Value, CatatanSinkron.Tarik, CatatanSinkron.Info, teks);
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            // Jangan sampai data cloud yang aneh atau internet putus mematikan server lokal: catat, lalu coba lagi di putaran berikutnya.
            var pesan = CatatanSinkron.Jelaskan(e);
            var jaringan = e is HttpRequestException { StatusCode: null } or TaskCanceledException;
            if (jaringan) logger.LogDebug(e, "Cloud tidak bisa dihubungi untuk tarik data master");
            else logger.LogWarning(e, "Tarik data master dari cloud gagal");
            if (status.TarikTerakhirGalat != pesan) status.Catat($"Tarik data pusat gagal: {pesan}");
            status.TarikTerakhirGalat = pesan;
            await CatatanSinkron.TulisAsync(scopes, opsi.Value, CatatanSinkron.Tarik, jaringan ? CatatanSinkron.Peringatan : CatatanSinkron.Error,
                $"Tarik data pusat gagal: {pesan}", jaringan ? null : e.ToString());
        }
    }

    /// <summary>
    /// Promo pusat → promo cabang (hanya dibaca). Daftar dari pusat = semua promo yang berlaku untuk cabang ini, jadi promo yang
    /// tidak dikirim lagi (dinonaktifkan/berakhir/dicabut dari cabang ini) dinonaktifkan. Upsert per id pusat (idempoten).
    /// </summary>
    private static async Task<string> TerapkanPromoAsync(AppDbContext db, int facilityId, List<PromoErp> pusat, CancellationToken stop)
    {
        var lokal = await db.PromoPusat.Where(p => p.FacilityId == facilityId).ToListAsync(stop);
        int baru = 0, ubah = 0, mati = 0;
        static DateOnly? Tgl(string? t) => DateOnly.TryParse(t, out var d) ? d : null;
        foreach (var p in pusat.Where(p => !string.IsNullOrWhiteSpace(p.Id)))
        {
            var x = lokal.FirstOrDefault(l => l.KodePusat == p.Id);
            if (x is null) { x = new PromoPusat { FacilityId = facilityId, KodePusat = Potong(p.Id!, 50) }; db.PromoPusat.Add(x); baru++; } else ubah++;
            x.Kode = Potong(p.Code ?? p.Id!, 30); x.Nama = Potong(p.Name ?? p.Code ?? "Promo", 150); x.Deskripsi = p.Description is { Length: > 0 } d ? Potong(d, 300) : null;
            x.BerlakuUntuk = p.AppliesTo == "Layanan" ? "Layanan" : "Obat";
            x.JenisDiskon = p.DiscountType == "Nominal" ? "Nominal" : "Persen";
            x.NilaiDiskon = p.DiscountValue; x.HargaPaket = p.FinalPriceRp; x.MinimalBelanja = p.MinPurchaseRp; x.MaksimalDiskon = p.MaxDiscountRp;
            x.Mulai = Tgl(p.StartDate); x.Selesai = Tgl(p.ValidUntil);
            x.KodeObat = Potong(string.Join(",", p.ItemCodes ?? []), 1000); x.Kategori = Potong(string.Join(",", p.Categories ?? []), 500);
            x.Aktif = true; x.DiperbaruiPada = DateTime.Now;
        }
        var adaDiPusat = pusat.Select(p => p.Id).ToHashSet();
        foreach (var x in lokal.Where(l => l.Aktif && !adaDiPusat.Contains(l.KodePusat))) { x.Aktif = false; mati++; }
        await db.SaveChangesAsync(stop);
        return $"+{baru}/~{ubah}/-{mati}";
    }

    /// <summary>
    /// Tarif jasa racik apotek dari Master Tarif pusat (kategori "Racik", berlaku Apotek/Semua). Disimpan di database supaya kasir tetap
    /// bisa meracik saat offline. Tarif dihapus/nonaktif di pusat → 0 (peracikan ditolak sampai pusat menetapkan tarif lagi).
    /// </summary>
    private static async Task<string> TerapkanTarifRacikAsync(AppDbContext db, int facilityId, List<TarifErp> pusat, CancellationToken stop)
    {
        var t = pusat.Where(x => x.Status == "Aktif" && (x.Category ?? "").Contains("racik", StringComparison.OrdinalIgnoreCase)
                && ((x.ApplicableTo ?? "").Contains("apotek", StringComparison.OrdinalIgnoreCase) || (x.ApplicableTo ?? "").Contains("semua", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.Code).FirstOrDefault();
        var p = await db.PengaturanApotek.FirstOrDefaultAsync(x => x.FacilityId == facilityId, stop);
        if (p is null) { p = new PengaturanApotek { FacilityId = facilityId }; db.PengaturanApotek.Add(p); }
        var tarif = t?.BasePriceRp ?? 0;
        var berubah = p.TarifRacik != tarif || p.KodeTarifRacik != t?.Code;
        p.TarifRacik = tarif;
        p.KodeTarifRacik = t?.Code;
        await db.SaveChangesAsync(stop);
        return berubah ? $"tarif racik Rp{tarif:N0}" : "tarif racik tetap";
    }

    /// <summary>
    /// Master Tarif pusat yang berlaku di cabang ini disimpan di tabel tarif_pusat (IGD, visite, kamar per kelas, tindakan + aturan jasa medis),
    /// lalu Master Tindakan dan kamar ditautkan. Tagihan lama tidak berubah karena tarif disalin saat transaksi.
    /// </summary>
    private async Task<string> TerapkanTarifPusatAsync(AppDbContext db, int facilityId, List<TarifErp> pusat, CancellationToken stop)
    {
        var nama = opsi.Value.ErpNama ?? "";
        bool Berlaku(string? b) => !string.IsNullOrWhiteSpace(b) && (b.Contains("semua", StringComparison.OrdinalIgnoreCase)
            || (nama.Length > 0 && (b.Contains(nama, StringComparison.OrdinalIgnoreCase) || nama.Contains(b.Trim(), StringComparison.OrdinalIgnoreCase))));
        var lokal = await db.TarifPusat.Where(t => t.FacilityId == facilityId).ToDictionaryAsync(t => t.Kode, stop);
        var masuk = pusat.Where(t => !string.IsNullOrWhiteSpace(t.Code) && Berlaku(t.ApplicableTo)).GroupBy(t => t.Code!).Select(g => g.First()).ToList();
        foreach (var t in masuk)
        {
            if (!lokal.TryGetValue(t.Code!, out var x)) { x = new TarifPusat { FacilityId = facilityId, Kode = Potong(t.Code!, 30) }; db.TarifPusat.Add(x); lokal[t.Code!] = x; }
            x.Nama = Potong(t.Name ?? t.Code!, 150); x.Kategori = Potong(t.Category ?? "", 30); x.Harga = t.BasePriceRp; x.TarifBpjs = t.BpjsTariffRp;
            x.BerlakuDi = Potong(t.ApplicableTo ?? "", 100); x.KelasKamar = t.RoomClass is { Length: > 0 } k ? Potong(k, 20) : null;
            x.Icd9 = t.Icd9 is { Length: > 0 } i ? Potong(i, 20) : null;
            x.FeeJenis = t.FeeType is "NOMINAL" or "PERSEN" ? t.FeeType : null; x.FeeNilai = t.FeeValue ?? 0;
            x.FeePorsi = t.FeeShares is { Count: > 0 } p ? JsonSerializer.Serialize(p) : null;
            x.Konteks = t.Contexts is { Count: > 0 } kt ? string.Join(",", kt.Where(k => k is "RJ" or "IGD" or "RI").Distinct()) : null;
            x.Aktif = t.Status == "Aktif"; x.DiperbaruiPada = DateTime.Now;
        }
        var kode = masuk.Select(t => t.Code!).ToHashSet();
        foreach (var x in lokal.Values.Where(x => !kode.Contains(x.Kode))) x.Aktif = false;
        await db.SaveChangesAsync(stop);
        var tertaut = await TarifPusatLokal.TautkanAsync(db, facilityId, stop);
        return $"tarif layanan {masuk.Count} (tindakan/kamar berubah {tertaut})";
    }

    /// <summary>Status permintaan stok cabang dari pusat (pusat pemilik keputusan; cabang hanya mencatat).</summary>
    private static async Task<int> TerapkanStatusPermintaanAsync(AppDbContext db, int facilityId, List<PermintaanErp> pusat, CancellationToken stop)
    {
        var kode = pusat.Where(p => p.ReqId is not null).Select(p => p.ReqId!).ToList();
        var lokal = await db.PermintaanStok.Where(p => p.FacilityId == facilityId && kode.Contains(p.Kode)).ToListAsync(stop);
        var berubah = 0;
        foreach (var x in lokal)
        {
            var p = pusat.First(q => q.ReqId == x.Kode);
            var status = Potong(p.Status ?? x.Status, 30);
            if (x.Status == status && x.CatatanPusat == p.Note) continue;
            x.Status = status;
            x.CatatanPusat = p.Note is { Length: > 0 } n ? Potong(n, 300) : null;
            x.DiperbaruiPada = DateTime.Now;
            berubah++;
        }
        await db.SaveChangesAsync(stop);
        return berubah;
    }

    /// <summary>
    /// Dokumen transfer stok pusat → cabang. Dokumen baru disimpan (idempoten per id pusat) dengan status Dikirim, menunggu konfirmasi petugas.
    /// Pembatalan dari pusat diterapkan hanya bila cabang belum mengonfirmasi. Status yang sudah dikonfirmasi cabang tidak ditimpa pusat.
    /// </summary>
    private static async Task<string> TerapkanTransferAsync(AppDbContext db, int facilityId, List<TransferErp> pusat, CancellationToken stop)
    {
        var id = pusat.Select(t => t.Id).Where(x => x is not null).ToList();
        var lokal = await db.TransferMasuk.Where(t => t.FacilityId == facilityId && id.Contains(t.KodePusat)).ToDictionaryAsync(t => t.KodePusat, stop);
        int baru = 0, batal = 0;
        foreach (var t in pusat.Where(t => !string.IsNullOrWhiteSpace(t.Id) && t.Items is { Count: > 0 }))
        {
            if (lokal.TryGetValue(t.Id!, out var ada))
            {
                if (ada.Status == StatusTransfer.Dikirim && t.Status == StatusTransfer.Dibatalkan) { ada.Status = StatusTransfer.Dibatalkan; ada.CatatanPenerimaan = t.ReceiveNote; batal++; }
                continue;
            }
            if (t.Status != StatusTransfer.Dikirim) continue; // dokumen lama yang sudah selesai/batal tidak perlu dibuat di cabang
            db.TransferMasuk.Add(new TransferMasuk
            {
                FacilityId = facilityId, KodePusat = Potong(t.Id!, 60), Nomor = Potong(t.Number ?? t.Id!, 30), DibuatPusatPada = t.CreatedAt,
                DibuatOleh = t.CreatedBy, CatatanPusat = t.Note is { Length: > 0 } c ? Potong(c, 300) : null, Status = StatusTransfer.Dikirim,
                Item = t.Items!.Select(i => new TransferMasukItem
                {
                    KodeObat = Potong(i.ItemCode ?? "", 50), NamaObat = Potong(i.ItemName ?? i.ItemCode ?? "", 150), Satuan = i.Unit,
                    NoBatch = Potong(i.BatchNo ?? "", 50), Kedaluwarsa = Potong(i.ExpiredDate ?? "", 10), JumlahKirim = i.Qty,
                }).ToList(),
            });
            baru++;
        }
        await db.SaveChangesAsync(stop);
        return $"baru {baru}, dibatalkan pusat {batal}";
    }

    /// <summary>
    /// Peran ERP → semua peran SimFaskes. HR boleh menulis lebih dari satu peran dengan pemisah koma, garis miring, "+", "&amp;",
    /// atau "dan" (mis. "Kepala Klinik, Dokter"). Satu akun lalu punya beberapa peran dan haknya digabung (union).
    /// </summary>
    private static List<string> PetakanSemuaPeran(string peranErp) =>
        System.Text.RegularExpressions.Regex.Split(peranErp ?? "", @"\s*(?:,|/|\+|&|\bdan\b)\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            .Select(PetakanPeran).OfType<string>().Distinct().ToList();

    /// <summary>Peran ERP → peran SimFaskes. Peran manajemen pusat (owner, HR, keuangan, ...) tidak dibuat di server lokal.</summary>
    private static string? PetakanPeran(string peranErp)
    {
        var p = peranErp.ToLowerInvariant();
        if (p.Contains("owner") || p.Contains("direktur")) return null;
        if (p.Contains("dokter")) return Roles.Dokter;
        if (p.Contains("perawat") || p.Contains("bidan")) return Roles.Perawat;
        if (p.Contains("pendaftaran") || p.Contains("registrasi")) return Roles.Pendaftaran;
        if (p.Contains("kasir")) return Roles.Kasir;
        if (p.Contains("lab") || p.Contains("analis")) return Roles.Laboratorium;
        if (p.Contains("apoteker") || p.Contains("farmasi") || p.Contains("ttk")) return OutletAktif.Apotek ? Roles.Apotek : Roles.Farmasi;
        if (p.Contains("kepala")) return Roles.KepalaKlinik;
        // Admin cabang (satu per cabang). "Super Admin" adalah peran pusat: tidak dibuat di server cabang.
        if (p.Contains("super")) return null;
        if (p.Contains("admin outlet") || p.Contains("admin cabang") || p.Contains("admin klinik") || p.Contains("admin apotek")) return Roles.Admin;
        return null;
    }

    private async Task<(int Baru, int Ubah, int Nonaktif)> TerapkanAkunAsync(AppDbContext db, UserManager<AppUser> users, List<UserErp> akunCloud, CancellationToken stop)
    {
        var o = opsi.Value;
        var facilityId = await db.Facility.Where(f => f.Kode == o.Kode).Select(f => f.Id).FirstAsync(stop);
        var namaOutlet = (o.ErpNama ?? "").ToLowerInvariant();
        int baru = 0, ubah = 0, nonaktif = 0;
        var dipakai = new HashSet<string>();

        foreach (var u in akunCloud)
        {
            // Hanya akun yang bertugas di outlet ini (akun "Semua" = manajemen pusat, tidak login di server lokal).
            var diOutletIni = u.Outlet.Equals(o.ErpNama, StringComparison.OrdinalIgnoreCase)
                || (u.Outlet != "Semua" && u.AllowedOutlets.Any(a => a.ToLowerInvariant() == namaOutlet));
            var peran = PetakanSemuaPeran(u.Role);
            if (!diOutletIni || peran.Count == 0 || string.IsNullOrWhiteSpace(u.Email) || string.IsNullOrWhiteSpace(u.Id)) continue;
            dipakai.Add(u.Id);

            var aktif = u.Status == "Aktif";
            var akun = await users.Users.FirstOrDefaultAsync(x => x.ErpUserId == u.Id, stop)
                ?? await users.FindByNameAsync(u.Email);
            if (akun is null)
            {
                akun = new AppUser
                {
                    UserName = u.Email, Email = u.Email, NamaLengkap = u.Name, FacilityId = facilityId,
                    Aktif = aktif, ErpUserId = u.Id, WajibGantiPassword = true,
                };
                // Akun dari HR dibuat TANPA password: HR tidak boleh tahu password pegawai. Saat pegawai datang,
                // Admin cabang membuat password sementara (Akun Pegawai → Reset password), wajib diganti saat login pertama.
                var hasil = await users.CreateAsync(akun);
                if (!hasil.Succeeded) { logger.LogWarning("Akun cloud {Email} gagal dibuat: {Galat}", u.Email, string.Join("; ", hasil.Errors.Select(e => e.Description))); continue; }
                await users.AddToRolesAsync(akun, peran);
                baru++;
                continue;
            }

            if (akun.ErpUserId is not null && akun.ErpUserId != u.Id) continue; // username sudah dipakai akun cloud lain
            var berubah = akun.ErpUserId != u.Id || akun.NamaLengkap != u.Name || akun.Aktif != aktif;
            // Akun lama dari HR yang masih memakai password bawaan (belum pernah login & belum pernah direset): password dicabut,
            // supaya tidak bisa dipakai orang yang tahu password bawaan. Admin cabang membuat password sementara saat dibutuhkan.
            if (akun.PasswordHash is not null && akun.WajibGantiPassword && akun.PasswordDiresetPada is null && akun.ResetPusatTerakhir is null
                && await users.CheckPasswordAsync(akun, o.PasswordAwalAkunCloud))
            {
                akun.PasswordHash = null;
                berubah = true;
            }
            akun.ErpUserId = u.Id;
            akun.NamaLengkap = u.Name;
            akun.Aktif = aktif;
            // Peran akun mengikuti HR persis (bisa lebih dari satu, mis. Kepala Klinik + Dokter: haknya digabung).
            var peranSekarang = await users.GetRolesAsync(akun);
            if (!peranSekarang.ToHashSet().SetEquals(peran))
            {
                await users.RemoveFromRolesAsync(akun, peranSekarang);
                await users.AddToRolesAsync(akun, peran);
                berubah = true;
            }
            if (berubah) { await users.UpdateAsync(akun); ubah++; }
        }

        // Akun dari cloud yang dihapus / dipindah ke outlet lain: dinonaktifkan (tidak dihapus, riwayat kerjanya tetap ada).
        var hilang = await users.Users.Where(x => x.ErpUserId != null && x.Aktif).ToListAsync(stop);
        foreach (var akun in hilang.Where(a => !dipakai.Contains(a.ErpUserId!)))
        {
            akun.Aktif = false;
            await users.UpdateAsync(akun);
            nonaktif++;
        }
        return (baru, ubah, nonaktif);
    }

    /// <summary>Poli yang ditautkan ke kode tarif pusat (KodeTarifErp) mengikuti harga tarif itu.</summary>
    private static async Task<int> TerapkanTarifAsync(AppDbContext db, List<TarifCloud> tarif, CancellationToken stop)
    {
        var harga = tarif.ToDictionary(t => t.Kode, t => t.Harga);
        var poli = await db.Poli.Where(p => p.KodeTarifErp != null).ToListAsync(stop);
        var berubah = 0;
        foreach (var p in poli)
            if (harga.TryGetValue(p.KodeTarifErp!, out var h) && p.Tarif != h) { p.Tarif = h; berubah++; }
        await db.SaveChangesAsync(stop);
        return berubah;
    }

    /// <summary>
    /// Master obat pusat → obat cabang (farmasi klinik atau apotek). Nama, satuan, harga (dan golongan untuk apotek) mengikuti pusat;
    /// stok tetap milik cabang (obat baru masuk dengan stok 0). Obat yang hilang dari pusat dan obat lama tanpa kode pusat dinonaktifkan.
    /// </summary>
    private static async Task<int> TerapkanObatAsync(AppDbContext db, int facilityId, List<ObatErp> pusat, CancellationToken stop)
    {
        var daftar = pusat.Where(o => !string.IsNullOrWhiteSpace(o.Code) && !string.IsNullOrWhiteSpace(o.Name)).ToList();
        if (daftar.Count == 0) return 0; // pusat belum mengirim master obat: jangan sentuh data cabang
        var kode = daftar.Select(o => o.Code!).ToHashSet();
        var berubah = 0;
        if (OutletAktif.Apotek)
        {
            var lokal = await db.ObatApotek.Where(o => o.FacilityId == facilityId).ToListAsync(stop);
            foreach (var o in daftar)
            {
                var x = lokal.FirstOrDefault(l => l.KodePusat == o.Code);
                if (x is null) { x = new ObatApotek { FacilityId = facilityId, KodePusat = o.Code, Stok = 0, Aktif = true }; db.ObatApotek.Add(x); berubah++; }
                var (nama, satuan, harga, gol) = (o.Name!.Trim(), Potong(o.Unit ?? "pcs", 30), o.Harga, GolonganApotek(o.Category));
                if (x.Nama != nama || x.Satuan != satuan || x.Harga != harga || x.Kategori != gol) { x.Nama = nama; x.Satuan = satuan; x.Harga = harga; x.Kategori = gol; berubah++; }
                x.KategoriPusat = o.Category is { Length: > 0 } kat ? Potong(kat, 100) : null;
            }
            foreach (var x in lokal.Where(l => l.Aktif && (l.KodePusat is null || !kode.Contains(l.KodePusat)))) { x.Aktif = false; berubah++; }
        }
        else
        {
            var lokal = await db.ObatKlinik.Where(o => o.FacilityId == facilityId).ToListAsync(stop);
            foreach (var o in daftar)
            {
                var x = lokal.FirstOrDefault(l => l.KodePusat == o.Code);
                // Umumnya master baru masuk dengan stok nol dan kemudian diisi lewat transfer pusat.
                // `StokAwalOutlet` hanya dipakai master demo untuk alternatif obat yang memang sudah tersedia di cabang.
                var stokAwal = Math.Max(0, o.StokAwalOutlet);
                if (x is null) { x = new ObatKlinik { FacilityId = facilityId, KodePusat = o.Code, Stok = stokAwal }; db.ObatKlinik.Add(x); berubah++; }
                // Pemulihan satu kali untuk alternatif demo yang telah tersinkron sebelum stok awal ditetapkan.
                // Batch penanda mencegah stok terisi ulang sesudah obat benar-benar terjual.
                else if (stokAwal > 0 && x.Stok == 0 && !await db.StokBatch.AnyAsync(b => b.FacilityId == facilityId && b.ObatKlinikId == x.Id, stop))
                {
                    x.Stok = stokAwal;
                    await StokBatchService.TambahAsync(db, facilityId, x.Id, null, "DEMO-SETARA-AWAL", null, stokAwal, "STOK AWAL DEMO");
                    berubah++;
                }
                var (nama, satuan, harga) = (o.Name!.Trim(), Potong(o.Unit ?? "pcs", 30), o.Harga);
                if (x.Nama != nama || x.Satuan != satuan || x.Harga != harga || !x.Aktif) { x.Nama = nama; x.Satuan = satuan; x.Harga = harga; x.Aktif = true; berubah++; }
                x.KategoriPusat = o.Category is { Length: > 0 } kat ? Potong(kat, 100) : null;
                // Zat aktif, kekuatan, bentuk sediaan dari master pusat (dasar substitusi obat setara di kasir); kosong → diurai dari nama.
                var urai = ObatSetara.Urai(nama, o.DosageForm);
                x.ZatAktif = Potong(o.ActiveIngredient is { Length: > 0 } za ? za.Trim() : urai.Zat ?? "", 100) is { Length: > 0 } z ? z : null;
                x.Kekuatan = Potong(o.Strength is { Length: > 0 } st ? st.Trim() : urai.Kekuatan ?? "", 40) is { Length: > 0 } k ? k : null;
                x.BentukSediaan = ObatSetara.BakuBentuk(o.DosageForm) ?? urai.Bentuk;
            }
            foreach (var x in lokal.Where(l => l.Aktif && (l.KodePusat is null || !kode.Contains(l.KodePusat)))) { x.Aktif = false; berubah++; }
        }
        await db.SaveChangesAsync(stop);
        return berubah;
    }

    /// <summary>Golongan obat apotek dari kategori master pusat. Kategori tak dikenal dianggap obat keras (paling aman: wajib resep).</summary>
    private static string GolonganApotek(string? kategori)
    {
        var k = (kategori ?? "").ToLowerInvariant();
        if (k.Contains("narkotika")) return KategoriObat.Narkotika;
        if (k.Contains("psikotropika")) return KategoriObat.Psikotropika;
        if (k.Contains("bebas terbatas")) return KategoriObat.BebasTerbatas;
        if (k.Contains("bebas") || k.Contains("otc")) return KategoriObat.Bebas;
        if (k.Contains("vitamin") || k.Contains("suplemen")) return KategoriObat.Vitamin;
        if (k.Contains("alkes") || k.Contains("alat kesehatan")) return KategoriObat.AlatKesehatan;
        return KategoriObat.Keras;
    }

    /// <summary>
    /// Master dokter pusat → dokter cabang. Identitas (nama, NIK, STR, SIP, spesialisasi, status) mengikuti pusat.
    /// Dokter nonaktif di pusat → nonaktif di cabang (jadwalnya tidak tampil, tidak bisa dipilih untuk kunjungan baru).
    /// Dokter lama tanpa kode pusat (data contoh) dinonaktifkan begitu pusat mengirim dokter untuk cabang ini.
    /// </summary>
    /// <summary>Nama dokter tanpa gelar depan (dr./drg.) dan gelar belakang (", Sp.A"), huruf kecil: kunci pencocokan dengan HR pusat.</summary>
    private static string KunciNamaDokter(string nama)
    {
        var n = nama.Split(',')[0].ToLowerInvariant();
        n = System.Text.RegularExpressions.Regex.Replace(n, @"^\s*(drg|dr)(\.|\s)", " ");
        return System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(n, "[^a-z ]", " "), @"\s+", " ").Trim();
    }

    private async Task<int> TerapkanDokterAsync(AppDbContext db, int facilityId, List<DokterErp> pusat, CancellationToken stop)
    {
        var nama = (opsi.Value.ErpNama ?? "").ToLowerInvariant();
        var daftar = pusat.Where(d => !string.IsNullOrWhiteSpace(d.Id) && !string.IsNullOrWhiteSpace(d.Name)
            && (string.Equals(d.Outlet, "Semua", StringComparison.OrdinalIgnoreCase) || (d.Outlet ?? "").ToLowerInvariant() == nama
                || (d.Outlets ?? []).Any(o => o.ToLowerInvariant() == nama))).ToList();
        if (daftar.Count == 0) return 0;
        var lokal = await db.Dokter.Where(d => d.FacilityId == facilityId).ToListAsync(stop);
        var berubah = 0;
        foreach (var d in daftar)
        {
            // Dokter lama di cabang (tanpa kode pusat) yang namanya sama dengan data HR pusat ditautkan, supaya jadwal praktik
            // dan riwayat kunjungannya tetap dipakai (tidak dibuat dokter baru lalu yang lama dinonaktifkan).
            var x = lokal.FirstOrDefault(l => l.KodePusat == d.Id)
                ?? lokal.FirstOrDefault(l => l.KodePusat is null && KunciNamaDokter(l.Nama) == KunciNamaDokter(d.Name!));
            if (x is null) { x = new Dokter { FacilityId = facilityId, KodePusat = d.Id }; db.Dokter.Add(x); lokal.Add(x); berubah++; }
            else if (x.KodePusat is null) { x.KodePusat = d.Id; berubah++; }
            var aktif = d.Active;
            var (n, nik, str, sip, sp) = (Potong(d.Name!.Trim(), 150), d.Nik is { Length: > 0 } nikPusat ? Potong(nikPusat, 16) : null, Potong(string.IsNullOrWhiteSpace(d.StrNo) ? $"PUSAT-{d.Id}" : d.StrNo!, 30), d.SipNo, d.Specialization);
            if (x.Nama != n || x.Nik != nik || x.NomorStr != str || x.NomorSip != sip || x.Spesialisasi != sp || x.Aktif != aktif)
            { x.Nama = n; x.Nik = nik; x.NomorStr = str; x.NomorSip = sip; x.Spesialisasi = sp; x.Aktif = aktif; berubah++; }
        }
        var kode = daftar.Select(d => d.Id!).ToHashSet();
        foreach (var x in lokal.Where(l => l.Aktif && (l.KodePusat is null || !kode.Contains(l.KodePusat)))) { x.Aktif = false; berubah++; }
        await db.SaveChangesAsync(stop);
        return berubah;
    }

    // Jadwal HR pusat menjadi sumber tambahan untuk cabang. Baris dokter+poli yang sama
    // diperbarui, baris lokal lain dibiarkan agar konfigurasi cabang tidak hilang.
    private static async Task<int> TerapkanJadwalPraktikAsync(AppDbContext db, int facilityId, List<JadwalErp> pusat, CancellationToken stop)
    {
        var dokter = await db.Dokter.Where(x => x.FacilityId == facilityId).ToListAsync(stop);
        var poli = await db.Poli.Where(x => x.FacilityId == facilityId).ToListAsync(stop);
        var jadwal = await db.JadwalPraktik.Where(x => x.FacilityId == facilityId).ToListAsync(stop);
        var berubah = 0;
        foreach (var sumber in pusat.Where(x => x.Aktif && !string.IsNullOrWhiteSpace(x.StaffName) && !string.IsNullOrWhiteSpace(x.Poli)))
        {
            var d = dokter.FirstOrDefault(x => KunciNamaDokter(x.Nama) == KunciNamaDokter(sumber.StaffName!));
            var p = poli.FirstOrDefault(x => string.Equals(x.Nama, sumber.Poli, StringComparison.OrdinalIgnoreCase));
            if (d is null || p is null) continue;
            var hari = HariPraktik(sumber.Day);
            var (mulai, selesai) = JamPraktik(sumber.Shift);
            var slot = SlotJam.Buat(mulai, selesai, 30);
            if (hari.Length == 0 || slot.Count == 0) continue;
            var x = jadwal.FirstOrDefault(x => x.DokterId == d.Id && x.PoliId == p.Id);
            if (x is null)
            {
                x = new JadwalPraktik { FacilityId = facilityId, DokterId = d.Id, PoliId = p.Id };
                db.JadwalPraktik.Add(x); jadwal.Add(x);
            }
            var hariTeks = string.Join(',', hari);
            var slotTeks = string.Join(',', slot);
            if (x.Hari == hariTeks && x.Slot == slotTeks && x.JamMulai == mulai && x.JamSelesai == selesai && x.Aktif) continue;
            x.Hari = hariTeks; x.Slot = slotTeks; x.JamMulai = mulai; x.JamSelesai = selesai; x.LamaSlotMenit = 30; x.Aktif = true;
            berubah++;
        }
        if (berubah > 0) await db.SaveChangesAsync(stop);
        return berubah;
    }

    private static int[] HariPraktik(string? hari)
    {
        var teks = (hari ?? "").ToLowerInvariant();
        var nama = new Dictionary<string, int> { ["minggu"] = 0, ["senin"] = 1, ["selasa"] = 2, ["rabu"] = 3, ["kamis"] = 4, ["jumat"] = 5, ["sabtu"] = 6 };
        var cocok = nama.Where(x => teks.Contains(x.Key)).Select(x => x.Value).Order().ToArray();
        if (cocok.Length == 2 && teks.Contains('-')) return Enumerable.Range(cocok[0], cocok[1] - cocok[0] + 1).ToArray();
        return cocok;
    }

    private static (string Mulai, string Selesai) JamPraktik(string? shift)
    {
        var waktu = System.Text.RegularExpressions.Regex.Matches(shift ?? "", @"\b\d{1,2}:\d{2}\b").Select(x => x.Value.Replace(':', '.')).ToArray();
        return waktu.Length >= 2 ? (waktu[0], waktu[1]) : ("08.00", "12.00");
    }

    /// <summary>
    /// Reset password oleh SuperAdmin pusat untuk akun dari HR (termasuk Admin cabang). Pusat mengirim HASH password sementara
    /// (format ASP.NET Identity v3), bukan password asli; akun wajib ganti password saat login berikutnya. Tiap perintah diterapkan sekali.
    /// </summary>
    private static async Task<int> TerapkanResetPasswordAsync(AppDbContext db, UserManager<AppUser> users, List<UserErp> akunCloud, CancellationToken stop)
    {
        var jumlah = 0;
        foreach (var u in akunCloud.Where(u => u.ResetPassword is { Id.Length: > 0, Hash.Length: > 0 }))
        {
            var akun = await users.Users.FirstOrDefaultAsync(x => x.ErpUserId == u.Id, stop);
            if (akun is null || akun.ResetPusatTerakhir == u.ResetPassword!.Id) continue;
            akun.PasswordHash = u.ResetPassword.Hash;
            akun.WajibGantiPassword = true;
            akun.ResetPusatTerakhir = u.ResetPassword.Id;
            akun.PasswordDiresetOleh = $"SuperAdmin pusat ({u.ResetPassword.By})";
            akun.PasswordDiresetPada = DateTime.Now;
            akun.LockoutEnd = null;
            akun.AccessFailedCount = 0;
            // UserManager memakai DbContext yang sama, jadi baris audit ikut tersimpan saat UpdateAsync.
            Services.Audit.CatatSistem(db, akun.FacilityId, $"SuperAdmin pusat ({u.ResetPassword.By})", "Akun", $"Akun {akun.UserName}", "Password",
                "(lama)", "Password sementara (wajib ganti)", "Reset password oleh SuperAdmin pusat lewat sinkron");
            await users.UpdateSecurityStampAsync(akun);
            await users.UpdateAsync(akun);
            jumlah++;
        }
        return jumlah;
    }

    private static string Potong(string s, int n) => s.Length > n ? s[..n] : s;

    // ---- Bentuk jawaban GET /api/sync/pull dari cloud ERP (hanya bagian yang dipakai) ----
    private record PaketPull(
        [property: JsonPropertyName("masterVersion")] int MasterVersion,
        [property: JsonPropertyName("outlet")] OutletErp? Outlet,
        [property: JsonPropertyName("outletUsers")] List<UserErp>? OutletUsers,
        [property: JsonPropertyName("tariffs")] List<TarifErp>? Tariffs,
        [property: JsonPropertyName("inventory")] List<ObatErp>? Inventory,
        [property: JsonPropertyName("doctors")] List<DokterErp>? Doctors,
        [property: JsonPropertyName("schedules")] List<JadwalErp>? Schedules,
        [property: JsonPropertyName("promos")] List<PromoErp>? Promos = null,
        [property: JsonPropertyName("transfers")] List<TransferErp>? Transfers = null,
        [property: JsonPropertyName("stockRequests")] List<PermintaanErp>? StockRequests = null,
        [property: JsonPropertyName("full")] bool? Full = null,
        [property: JsonPropertyName("sections")] List<string>? Sections = null);

    private record PromoErp(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("description")] string? Description,
        [property: JsonPropertyName("appliesTo")] string? AppliesTo,
        [property: JsonPropertyName("discountType")] string? DiscountType,
        [property: JsonPropertyName("discountValue")] decimal DiscountValue,
        [property: JsonPropertyName("finalPriceRp")] decimal FinalPriceRp,
        [property: JsonPropertyName("minPurchaseRp")] decimal MinPurchaseRp,
        [property: JsonPropertyName("maxDiscountRp")] decimal MaxDiscountRp,
        [property: JsonPropertyName("startDate")] string? StartDate,
        [property: JsonPropertyName("validUntil")] string? ValidUntil,
        [property: JsonPropertyName("itemCodes")] List<string>? ItemCodes,
        [property: JsonPropertyName("categories")] List<string>? Categories);

    private record PermintaanErp(
        [property: JsonPropertyName("reqId")] string? ReqId,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("note")] string? Note);

    private record TransferErp(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("number")] string? Number,
        [property: JsonPropertyName("createdAt")] string? CreatedAt,
        [property: JsonPropertyName("createdBy")] string? CreatedBy,
        [property: JsonPropertyName("note")] string? Note,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("receiveNote")] string? ReceiveNote,
        [property: JsonPropertyName("items")] List<TransferItemErp>? Items);

    private record TransferItemErp(
        [property: JsonPropertyName("itemCode")] string? ItemCode,
        [property: JsonPropertyName("itemName")] string? ItemName,
        [property: JsonPropertyName("unit")] string? Unit,
        [property: JsonPropertyName("batchNo")] string? BatchNo,
        [property: JsonPropertyName("expiredDate")] string? ExpiredDate,
        [property: JsonPropertyName("qty")] int Qty);

    private record OutletErp([property: JsonPropertyName("name")] string? Name);

    private record ObatErp(
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("category")] string? Category,
        [property: JsonPropertyName("unit")] string? Unit,
        [property: JsonPropertyName("price")] JsonElement Price,
        [property: JsonPropertyName("dosageForm")] string? DosageForm = null,
        [property: JsonPropertyName("activeIngredient")] string? ActiveIngredient = null,
        [property: JsonPropertyName("strength")] string? Strength = null,
        [property: JsonPropertyName("stokAwalOutlet")] int StokAwalOutlet = 0)
    {
        /// <summary>Harga pusat bisa angka (1500) atau teks ("Rp 1.500").</summary>
        [JsonIgnore] public decimal Harga => Price.ValueKind switch
        {
            JsonValueKind.Number => Price.GetDecimal(),
            JsonValueKind.String => decimal.TryParse(new string((Price.GetString() ?? "").Where(char.IsDigit).ToArray()), out var h) ? h : 0,
            _ => 0,
        };
    }

    private record DokterErp(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("nik")] string? Nik,
        [property: JsonPropertyName("strNo")] string? StrNo,
        [property: JsonPropertyName("sipNo")] string? SipNo,
        [property: JsonPropertyName("specialization")] string? Specialization,
        [property: JsonPropertyName("outlet")] string? Outlet,
        [property: JsonPropertyName("outlets")] List<string>? Outlets,
        [property: JsonPropertyName("active")] bool Active);

    private record JadwalErp(
        [property: JsonPropertyName("staffName")] string? StaffName,
        [property: JsonPropertyName("poli")] string? Poli,
        [property: JsonPropertyName("day")] string? Day,
        [property: JsonPropertyName("shift")] string? Shift,
        [property: JsonPropertyName("status")] string? Status)
    {
        [JsonIgnore] public bool Aktif => !string.Equals(Status, "Nonaktif", StringComparison.OrdinalIgnoreCase);
    }

    private record ResetErp(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("hash")] string? Hash,
        [property: JsonPropertyName("by")] string? By);

    // Semua kolom dibuat boleh kosong: data cloud ditulis manusia lewat form HR, jadi jangan sampai satu baris rusak menghentikan semuanya.
    private record UserErp(
        [property: JsonPropertyName("id")] string? IdRaw,
        [property: JsonPropertyName("name")] string? NameRaw,
        [property: JsonPropertyName("role")] string? RoleRaw,
        [property: JsonPropertyName("outlet")] string? OutletRaw,
        [property: JsonPropertyName("allowedOutlets")] List<string>? AllowedOutletsRaw,
        [property: JsonPropertyName("status")] string? StatusRaw,
        [property: JsonPropertyName("email")] string? EmailRaw,
        [property: JsonPropertyName("cabangPasswordReset")] ResetErp? ResetPassword = null)
    {
        [JsonIgnore] public string Id => IdRaw ?? "";
        [JsonIgnore] public string Name => string.IsNullOrWhiteSpace(NameRaw) ? EmailRaw ?? "" : NameRaw.Trim();
        [JsonIgnore] public string Role => RoleRaw ?? "";
        [JsonIgnore] public string Outlet => OutletRaw ?? "";
        [JsonIgnore] public List<string> AllowedOutlets => AllowedOutletsRaw ?? [];
        [JsonIgnore] public string Status => StatusRaw ?? "";
        [JsonIgnore] public string Email => EmailRaw?.Trim().ToLowerInvariant() ?? "";
    }

    private record TarifErp(
        [property: JsonPropertyName("code")] string? Code,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("category")] string? Category,
        [property: JsonPropertyName("basePriceRp")] decimal BasePriceRp,
        [property: JsonPropertyName("bpjsTariffRp")] decimal BpjsTariffRp,
        [property: JsonPropertyName("applicableTo")] string? ApplicableTo,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("roomClass")] string? RoomClass = null,
        [property: JsonPropertyName("icd9")] string? Icd9 = null,
        [property: JsonPropertyName("feeType")] string? FeeType = null,
        [property: JsonPropertyName("feeValue")] decimal? FeeValue = null,
        [property: JsonPropertyName("feeShares")] Dictionary<string, decimal>? FeeShares = null,
        [property: JsonPropertyName("contexts")] List<string>? Contexts = null);
}
