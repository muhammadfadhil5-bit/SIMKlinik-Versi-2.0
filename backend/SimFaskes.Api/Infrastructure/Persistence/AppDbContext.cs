using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace SimFaskes.Api.Data;

// IdentityDbContext otomatis nambahin tabel user, role, dan relasinya (AspNetUsers, AspNetRoles, dst).
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Facility> Facility => Set<Facility>();
    public DbSet<Poli> Poli => Set<Poli>();
    public DbSet<Dokter> Dokter => Set<Dokter>();
    public DbSet<JadwalPraktik> JadwalPraktik => Set<JadwalPraktik>();
    public DbSet<PengaturanCetak> PengaturanCetak => Set<PengaturanCetak>();
    public DbSet<Pasien> Pasien => Set<Pasien>();
    public DbSet<Kunjungan> Kunjungan => Set<Kunjungan>();
    public DbSet<KunjunganRiwayat> KunjunganRiwayat => Set<KunjunganRiwayat>();
    public DbSet<AntreanCounter> AntreanCounter => Set<AntreanCounter>();
    public DbSet<ObatApotek> ObatApotek => Set<ObatApotek>();
    public DbSet<ObatKlinik> ObatKlinik => Set<ObatKlinik>();
    public DbSet<PemeriksaanLab> PemeriksaanLab => Set<PemeriksaanLab>();
    public DbSet<TindakanMedis> TindakanMedis => Set<TindakanMedis>();
    public DbSet<KunjunganDetail> KunjunganDetail => Set<KunjunganDetail>();
    public DbSet<Pembayaran> Pembayaran => Set<Pembayaran>();
    public DbSet<PembayaranItem> PembayaranItem => Set<PembayaranItem>();
    public DbSet<PesananApotek> PesananApotek => Set<PesananApotek>();
    public DbSet<PesananApotekItem> PesananApotekItem => Set<PesananApotekItem>();
    public DbSet<PesananApotekRiwayat> PesananApotekRiwayat => Set<PesananApotekRiwayat>();
    /// <summary>Antrean kiriman ke cloud ERP (hanya terisi di mode outlet).</summary>
    public DbSet<Outlet.SinkronAntrean> SinkronAntrean => Set<Outlet.SinkronAntrean>();
    // Layanan lanjutan (lihat LayananLanjutan.cs)
    public DbSet<MutasiStok> MutasiStok => Set<MutasiStok>();
    public DbSet<InformedConsent> InformedConsent => Set<InformedConsent>();
    public DbSet<KunjunganIgd> KunjunganIgd => Set<KunjunganIgd>();
    public DbSet<Kamar> Kamar => Set<Kamar>();
    public DbSet<RawatInap> RawatInap => Set<RawatInap>();
    public DbSet<CatatanInap> CatatanInap => Set<CatatanInap>();
    public DbSet<CatatanIgd> CatatanIgd => Set<CatatanIgd>();
    public DbSet<ResepLayanan> ResepLayanan => Set<ResepLayanan>();
    public DbSet<KoreksiPembayaran> KoreksiPembayaran => Set<KoreksiPembayaran>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();
    // Sinkron dua arah dengan cloud pusat
    public DbSet<StatusSinkronLokal> StatusSinkronLokal => Set<StatusSinkronLokal>();
    public DbSet<LogSinkron> LogSinkron => Set<LogSinkron>();
    public DbSet<PromoPusat> PromoPusat => Set<PromoPusat>();
    public DbSet<TransferMasuk> TransferMasuk => Set<TransferMasuk>();
    public DbSet<TransferMasukItem> TransferMasukItem => Set<TransferMasukItem>();
    public DbSet<StokBatch> StokBatch => Set<StokBatch>();
    public DbSet<PermintaanStok> PermintaanStok => Set<PermintaanStok>();
    // Apotek lanjutan
    public DbSet<ShiftKasir> ShiftKasir => Set<ShiftKasir>();
    public DbSet<ReturPenjualan> ReturPenjualan => Set<ReturPenjualan>();
    public DbSet<ReturPenjualanItem> ReturPenjualanItem => Set<ReturPenjualanItem>();
    public DbSet<ReturPusat> ReturPusat => Set<ReturPusat>();
    public DbSet<ReturPusatItem> ReturPusatItem => Set<ReturPusatItem>();
    public DbSet<PenjualanRacikan> PenjualanRacikan => Set<PenjualanRacikan>();
    public DbSet<PengaturanApotek> PengaturanApotek => Set<PengaturanApotek>();
    public DbSet<SipnapTerkirim> SipnapTerkirim => Set<SipnapTerkirim>();
    public DbSet<TarifPusat> TarifPusat => Set<TarifPusat>();
    public DbSet<SegmenKamar> SegmenKamar => Set<SegmenKamar>();
    public DbSet<TindakanPasien> TindakanPasien => Set<TindakanPasien>();
    public DbSet<TindakanPetugas> TindakanPetugas => Set<TindakanPetugas>();
    public DbSet<TindakanBhp> TindakanBhp => Set<TindakanBhp>();
    public DbSet<LabLayanan> LabLayanan => Set<LabLayanan>();
    public DbSet<TindakanPoli> TindakanPoli => Set<TindakanPoli>();
    public DbSet<Rujukan> Rujukan => Set<Rujukan>();
    public DbSet<SuratKeterangan> SuratKeterangan => Set<SuratKeterangan>();
    public DbSet<SubstitusiObat> SubstitusiObat => Set<SubstitusiObat>();
    public DbSet<PenjaminPasien> PenjaminPasien => Set<PenjaminPasien>();
    public DbSet<PeriodePenjaminInap> PeriodePenjaminInap => Set<PeriodePenjaminInap>();
    public DbSet<ItemPribadi> ItemPribadi => Set<ItemPribadi>();
    public DbSet<PenilaianKunjungan> PenilaianKunjungan => Set<PenilaianKunjungan>();
    public DbSet<BarisPembayaran> BarisPembayaran => Set<BarisPembayaran>();
    public DbSet<PembayaranLab> PembayaranLab => Set<PembayaranLab>();
    public DbSet<ItemTambahanTagihan> ItemTambahanTagihan => Set<ItemTambahanTagihan>();
    public DbSet<RiwayatHasilLab> RiwayatHasilLab => Set<RiwayatHasilLab>();
    // Apotek: kasir penjualan langsung dan buku register narkotika/psikotropika
    public DbSet<PenjualanApotek> PenjualanApotek => Set<PenjualanApotek>();
    public DbSet<PenjualanApotekItem> PenjualanApotekItem => Set<PenjualanApotekItem>();
    public DbSet<RegisterNarkotika> RegisterNarkotika => Set<RegisterNarkotika>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // wajib, buat tabel-tabel Identity

        modelBuilder.Entity<Facility>(e =>
        {
            e.Property(f => f.Telepon).HasMaxLength(30);
            e.ToTable("facility");
            e.Property(f => f.Kode).HasMaxLength(20).IsRequired();
            e.Property(f => f.Nama).HasMaxLength(150).IsRequired();
            e.Property(f => f.Alamat).HasMaxLength(500);
            e.HasIndex(f => f.Kode).IsUnique();

            e.HasData(new Facility { Id = 1, Kode = "KLINIK01", Nama = "Klinik SimFaskes" });
        });

        modelBuilder.Entity<Poli>(e =>
        {
            e.ToTable("poli");
            e.Property(p => p.Kode).HasMaxLength(10).IsRequired();
            e.Property(p => p.Nama).HasMaxLength(100).IsRequired();
            e.Property(p => p.Prefix).HasMaxLength(1).IsRequired();
            e.Property(p => p.Tarif).HasPrecision(12, 2);
            e.Property(p => p.KodeTarifErp).HasMaxLength(40);
            e.Property(p => p.Deskripsi).HasMaxLength(500);
            // Kode unik per fasilitas (klinik lain boleh punya kode "UMUM" juga)
            e.HasIndex(p => new { p.FacilityId, p.Kode }).IsUnique();
            // Huruf antrean juga tidak boleh kembar, supaya nomor antrean antarpoli tidak bentrok
            e.HasIndex(p => new { p.FacilityId, p.Prefix }).IsUnique();
            e.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasData(
                new Poli { Id = 1, FacilityId = 1, Kode = "UMUM", Nama = "Poli Umum", Prefix = "A", Tarif = 75000m, Deskripsi = "Pemeriksaan keluhan sehari-hari, kontrol rutin, dan surat keterangan sehat." },
                new Poli { Id = 2, FacilityId = 1, Kode = "GIGI", Nama = "Poli Gigi", Prefix = "B", Tarif = 120000m, Deskripsi = "Pemeriksaan gigi, penambalan, pembersihan karang, dan cabut gigi." },
                new Poli { Id = 3, FacilityId = 1, Kode = "KIA",  Nama = "Poli KIA", Prefix = "C", Tarif = 90000m, Deskripsi = "Layanan ibu hamil, tumbuh kembang anak, dan imunisasi." }
            );
        });

        modelBuilder.Entity<JadwalPraktik>(e =>
        {
            e.ToTable("jadwal_praktik");
            e.Property(j => j.Hari).HasMaxLength(20).IsRequired();
            e.Property(j => j.Slot).HasMaxLength(400).IsRequired();
            e.Property(j => j.JamMulai).HasMaxLength(5).IsRequired();
            e.Property(j => j.JamSelesai).HasMaxLength(5).IsRequired();
            e.HasIndex(j => new { j.FacilityId, j.DokterId });
            e.HasOne(j => j.Dokter).WithMany(d => d.Jadwal).HasForeignKey(j => j.DokterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(j => j.Poli).WithMany().HasForeignKey(j => j.PoliId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PengaturanCetak>(e =>
        {
            e.ToTable("pengaturan_cetak");
            e.HasKey(x => x.FacilityId);
            e.Property(x => x.FacilityId).ValueGeneratedNever(); // satu baris per cabang, id = id cabang
            e.Property(x => x.UkuranLabel).HasMaxLength(20).IsRequired();
            e.Property(x => x.KopStruk).HasMaxLength(300);
            e.Property(x => x.CatatanKaki).HasMaxLength(300);
        });

        modelBuilder.Entity<Dokter>(e =>
        {
            e.ToTable("dokter");
            e.Property(d => d.Nama).HasMaxLength(150).IsRequired();
            e.Property(d => d.NomorStr).HasMaxLength(30).IsRequired();
            e.Property(d => d.Spesialisasi).HasMaxLength(100);
            e.Property(d => d.NoHp).HasMaxLength(20);
            e.Property(d => d.KodePusat).HasMaxLength(50);
            e.Property(d => d.Nik).HasMaxLength(16);
            e.Property(d => d.NomorSip).HasMaxLength(100);
            e.HasIndex(d => new { d.FacilityId, d.NomorStr }).IsUnique();
            e.HasIndex(d => new { d.FacilityId, d.KodePusat });
            e.HasOne(d => d.Facility).WithMany().HasForeignKey(d => d.FacilityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.SetNull);

            e.HasData(
                new Dokter { Id = 1, FacilityId = 1, Nama = "dr. Rania Maheswari", NomorStr = "STR-DEMO-0001", Spesialisasi = "Dokter Umum" },
                new Dokter { Id = 2, FacilityId = 1, Nama = "dr. Bagas Pratama", NomorStr = "STR-DEMO-0002", Spesialisasi = "Dokter Umum" },
                new Dokter { Id = 3, FacilityId = 1, Nama = "drg. Salsa Nirmala", NomorStr = "STR-DEMO-0003", Spesialisasi = "Dokter Gigi" },
                new Dokter { Id = 4, FacilityId = 1, Nama = "drg. Yoga Ardiansyah", NomorStr = "STR-DEMO-0004", Spesialisasi = "Dokter Gigi" },
                new Dokter { Id = 5, FacilityId = 1, Nama = "dr. Maya Kusuma, Sp.OG", NomorStr = "STR-DEMO-0005", Spesialisasi = "Spesialis Kandungan" },
                new Dokter { Id = 6, FacilityId = 1, Nama = "dr. Dimas Wicaksono, Sp.A", NomorStr = "STR-DEMO-0006", Spesialisasi = "Spesialis Anak" }
            );
        });

        modelBuilder.Entity<Pasien>(e =>
        {
            e.ToTable("pasien");
            e.Property(p => p.NoRm).HasMaxLength(20).IsRequired();
            e.Property(p => p.Nama).HasMaxLength(150).IsRequired();
            e.Property(p => p.Nik).HasMaxLength(16); // null boleh (pasien darurat), index unik tetap berlaku untuk yang terisi
            e.Property(p => p.NoHp).HasMaxLength(20).IsRequired();
            e.Property(p => p.Alergi).HasMaxLength(200);
            e.Property(p => p.JenisKelamin).HasMaxLength(1);
            e.Property(p => p.Alamat).HasMaxLength(300);
            e.Property(p => p.NoBpjs).HasMaxLength(13);
            e.Property(p => p.KontakKeluargaNama).HasMaxLength(150);
            e.Property(p => p.KontakKeluargaHp).HasMaxLength(20);
            e.Property(p => p.IhsNumber).HasMaxLength(20);
            e.HasIndex(p => new { p.FacilityId, p.NoRm }).IsUnique();
            e.HasIndex(p => new { p.FacilityId, p.Nik }).IsUnique();
            e.HasIndex(p => new { p.FacilityId, p.Nama });
            e.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Kunjungan>(e =>
        {
            e.ToTable("kunjungan");
            e.Property(k => k.NomorAntrean).HasMaxLength(10).IsRequired();
            e.Property(k => k.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(k => k.Status).HasMaxLength(30).IsRequired();
            e.Property(k => k.Keluhan).HasMaxLength(500);
            e.Property(k => k.JamJanji).HasMaxLength(5);
            e.Property(k => k.MetodeBayar).HasMaxLength(50);
            e.Property(k => k.AsalRujukan).HasMaxLength(150);
            e.Property(k => k.NoRujukan).HasMaxLength(40);
            e.Property(k => k.NoSep).HasMaxLength(30);
            e.Property(k => k.KodeBooking).HasMaxLength(10);
            e.Ignore(k => k.ReservasiBelumDatang);
            e.HasIndex(k => new { k.FacilityId, k.KodeBooking }).IsUnique();
            // Pengaman terakhir: nomor antrean tidak boleh kembar di hari yang sama.
            e.HasIndex(k => new { k.FacilityId, k.Tanggal, k.NomorAntrean }).IsUnique();
            e.HasIndex(k => new { k.FacilityId, k.Tanggal, k.Status });
            e.HasOne(k => k.Facility).WithMany().HasForeignKey(k => k.FacilityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(k => k.Pasien).WithMany().HasForeignKey(k => k.PasienId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(k => k.Poli).WithMany().HasForeignKey(k => k.PoliId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(k => k.Dokter).WithMany().HasForeignKey(k => k.DokterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<KunjunganRiwayat>(e =>
        {
            e.ToTable("kunjungan_riwayat");
            e.Property(r => r.Status).HasMaxLength(30).IsRequired();
            e.Property(r => r.OlehUserId).HasMaxLength(255);
            e.HasOne(r => r.Kunjungan).WithMany(k => k.Riwayat).HasForeignKey(r => r.KunjunganId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AntreanCounter>(e =>
        {
            e.ToTable("antrean_counter");
            e.HasKey(c => new { c.FacilityId, c.PoliId, c.Tanggal });
        });

        // ---------- Pelayanan klinik ----------
        modelBuilder.Entity<ObatKlinik>(e =>
        {
            e.Property(x => x.KodePusat).HasMaxLength(50);
            e.Property(x => x.KategoriPusat).HasMaxLength(100);
            e.ToTable("obat_klinik");
            e.Property(o => o.Nama).HasMaxLength(150).IsRequired();
            e.Property(o => o.Satuan).HasMaxLength(30).IsRequired();
            e.Property(o => o.Harga).HasPrecision(12, 2);
            e.Property(o => o.Batch).HasMaxLength(30);
            e.Property(o => o.Kedaluwarsa).HasMaxLength(7);
            e.HasIndex(o => new { o.FacilityId, o.Nama }).IsUnique();
            e.HasOne(o => o.Facility).WithMany().HasForeignKey(o => o.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TindakanMedis>(e =>
        {
            e.ToTable("tindakan_medis");
            e.Property(t => t.Kode).HasMaxLength(20);
            e.Property(t => t.Nama).HasMaxLength(150).IsRequired();
            e.Property(t => t.Harga).HasPrecision(12, 2);
            e.Property(t => t.KodeTarif).HasMaxLength(30);
            e.Property(t => t.Konteks).HasMaxLength(20).IsRequired().HasDefaultValue(KonteksTindakan.Semua);
            e.HasIndex(t => new { t.FacilityId, t.Nama }).IsUnique();
            e.HasOne(t => t.Facility).WithMany().HasForeignKey(t => t.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PemeriksaanLab>(e =>
        {
            e.ToTable("pemeriksaan_lab");
            e.Property(l => l.Nama).HasMaxLength(150).IsRequired();
            e.Property(l => l.Harga).HasPrecision(12, 2);
            e.Property(l => l.Rujukan).HasMaxLength(200);
            e.HasIndex(l => new { l.FacilityId, l.Nama }).IsUnique();
            e.HasOne(l => l.Facility).WithMany().HasForeignKey(l => l.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---- Apotek: kasir & register narkotika ----
        modelBuilder.Entity<PenjualanApotek>(e =>
        {
            e.ToTable("penjualan_apotek");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.MetodeBayar).HasMaxLength(20).IsRequired();
            foreach (var p in new[] { "Subtotal", "Diskon", "Total", "Dibayar", "Kembalian", "BiayaRacik" }) e.Property(p).HasPrecision(12, 2);
            e.Property(x => x.Promo).HasMaxLength(150);
            e.Property(x => x.NamaPembeli).HasMaxLength(150);
            e.Property(x => x.NoResep).HasMaxLength(50);
            e.Property(x => x.DokterPenulis).HasMaxLength(150);
            e.Property(x => x.NamaPasien).HasMaxLength(150);
            e.Property(x => x.AlamatPasien).HasMaxLength(300);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasIndex(x => new { x.FacilityId, x.Nomor }).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.Waktu });
        });
        modelBuilder.Entity<PenjualanApotekItem>(e =>
        {
            e.ToTable("penjualan_apotek_item");
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.NoBatch).HasMaxLength(200);
            e.Property(x => x.Racikan).HasMaxLength(60);
            e.Property(x => x.Kategori).HasMaxLength(20).IsRequired();
            e.Property(x => x.Harga).HasPrecision(12, 2);
            e.HasOne(x => x.Penjualan).WithMany(p => p.Item).HasForeignKey(x => x.PenjualanId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Obat).WithMany().HasForeignKey(x => x.ObatId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<RegisterNarkotika>(e =>
        {
            e.ToTable("register_narkotika");
            e.Property(x => x.Jenis).HasMaxLength(20).IsRequired();
            e.Property(x => x.NoDokumen).HasMaxLength(50);
            e.Property(x => x.Dokter).HasMaxLength(150);
            e.Property(x => x.NamaPasien).HasMaxLength(150);
            e.Property(x => x.AlamatPasien).HasMaxLength(300);
            e.Property(x => x.Keterangan).HasMaxLength(200);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Obat).WithMany().HasForeignKey(x => x.ObatApotekId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FacilityId, x.ObatApotekId, x.Waktu });
        });

        // ---- Layanan lanjutan ----
        modelBuilder.Entity<MutasiStok>(e =>
        {
            e.ToTable("mutasi_stok");
            e.Property(x => x.Jenis).HasMaxLength(20).IsRequired();
            e.Property(x => x.Keterangan).HasMaxLength(200);
            e.Property(x => x.OlehNama).HasMaxLength(150);
            e.HasOne(x => x.Obat).WithMany().HasForeignKey(x => x.ObatKlinikId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ObatApotek).WithMany().HasForeignKey(x => x.ObatApotekId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.NoBatch).HasMaxLength(200);
            e.HasIndex(x => new { x.FacilityId, x.Waktu });
        });

        modelBuilder.Entity<StatusSinkronLokal>(e =>
        {
            e.ToTable("status_sinkron_lokal");
            e.HasKey(x => x.FacilityId);
            e.Property(x => x.FacilityId).ValueGeneratedNever();
        });
        modelBuilder.Entity<LogSinkron>(e =>
        {
            e.ToTable("log_sinkron");
            e.Property(x => x.Arah).HasMaxLength(10).IsRequired();
            e.Property(x => x.Tingkat).HasMaxLength(12).IsRequired();
            e.Property(x => x.Pesan).HasMaxLength(300).IsRequired();
            e.Property(x => x.Detail).HasMaxLength(2000);
            e.HasIndex(x => new { x.FacilityId, x.Id });
        });
        modelBuilder.Entity<PromoPusat>(e =>
        {
            e.ToTable("promo_pusat");
            e.Property(x => x.KodePusat).HasMaxLength(50).IsRequired();
            e.Property(x => x.Kode).HasMaxLength(30).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Deskripsi).HasMaxLength(300);
            e.Property(x => x.BerlakuUntuk).HasMaxLength(10).IsRequired();
            e.Property(x => x.JenisDiskon).HasMaxLength(10).IsRequired();
            foreach (var p in new[] { "NilaiDiskon", "HargaPaket", "MinimalBelanja", "MaksimalDiskon" }) e.Property(p).HasPrecision(12, 2);
            e.Property(x => x.KodeObat).HasMaxLength(1000);
            e.Property(x => x.Kategori).HasMaxLength(500);
            e.HasIndex(x => new { x.FacilityId, x.KodePusat }).IsUnique();
        });
        modelBuilder.Entity<TransferMasuk>(e =>
        {
            e.ToTable("transfer_masuk");
            e.Property(x => x.KodePusat).HasMaxLength(60).IsRequired();
            e.Property(x => x.Nomor).HasMaxLength(30).IsRequired();
            e.Property(x => x.DibuatPusatPada).HasMaxLength(20);
            e.Property(x => x.DibuatOleh).HasMaxLength(150);
            e.Property(x => x.CatatanPusat).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.DikonfirmasiOleh).HasMaxLength(150);
            e.Property(x => x.CatatanPenerimaan).HasMaxLength(300);
            e.HasIndex(x => new { x.FacilityId, x.KodePusat }).IsUnique();
        });
        modelBuilder.Entity<TransferMasukItem>(e =>
        {
            e.ToTable("transfer_masuk_item");
            e.Property(x => x.KodeObat).HasMaxLength(50).IsRequired();
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.Satuan).HasMaxLength(30);
            e.Property(x => x.NoBatch).HasMaxLength(50).IsRequired();
            e.Property(x => x.Kedaluwarsa).HasMaxLength(10).IsRequired();
            e.Property(x => x.Catatan).HasMaxLength(200);
            e.HasOne(x => x.Transfer).WithMany(t => t.Item).HasForeignKey(x => x.TransferMasukId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ShiftKasir>(e =>
        {
            e.ToTable("shift_kasir");
            e.Property(x => x.UserId).HasMaxLength(255).IsRequired();
            e.Property(x => x.UserNama).HasMaxLength(150).IsRequired();
            foreach (var p in new[] { "ModalAwal", "UangFisik", "TotalTunai", "TotalQris", "TotalDebit", "ReturTunai", "KasSeharusnya", "Selisih" }) e.Property(p).HasPrecision(14, 2);
            e.Property(x => x.Catatan).HasMaxLength(300);
            e.Ignore(x => x.Terbuka);
            e.Property(x => x.RincianMetode).HasColumnType("longtext");
            e.HasIndex(x => new { x.FacilityId, x.UserId, x.DitutupPada });
        });
        modelBuilder.Entity<ReturPenjualan>(e =>
        {
            e.ToTable("retur_penjualan");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.TotalRefund).HasPrecision(12, 2);
            e.Property(x => x.MetodeBayar).HasMaxLength(20).IsRequired();
            e.Property(x => x.OlehNama).HasMaxLength(150);
            e.HasOne(x => x.Penjualan).WithMany().HasForeignKey(x => x.PenjualanId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FacilityId, x.Waktu });
        });
        modelBuilder.Entity<ReturPenjualanItem>(e =>
        {
            e.ToTable("retur_penjualan_item");
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.Kondisi).HasMaxLength(10).IsRequired();
            e.Property(x => x.Refund).HasPrecision(12, 2);
            e.Property(x => x.NoBatch).HasMaxLength(200);
            e.HasOne(x => x.Retur).WithMany(r => r.Item).HasForeignKey(x => x.ReturPenjualanId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ReturPusat>(e =>
        {
            e.ToTable("retur_pusat");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.OlehNama).HasMaxLength(150);
        });
        modelBuilder.Entity<ReturPusatItem>(e =>
        {
            e.ToTable("retur_pusat_item");
            e.Property(x => x.KodeObat).HasMaxLength(50).IsRequired();
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.NoBatch).HasMaxLength(50).IsRequired();
            e.Property(x => x.Kedaluwarsa).HasMaxLength(10);
            e.HasOne(x => x.Retur).WithMany(r => r.Item).HasForeignKey(x => x.ReturPusatId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PenjualanRacikan>(e =>
        {
            e.ToTable("penjualan_racikan");
            e.Property(x => x.Nama).HasMaxLength(60).IsRequired();
            e.Property(x => x.Bentuk).HasMaxLength(20).IsRequired();
            e.Property(x => x.TarifPerBungkus).HasPrecision(12, 2);
            e.Property(x => x.BiayaRacik).HasPrecision(12, 2);
            e.Property(x => x.AturanPakai).HasMaxLength(150);
            e.HasOne(x => x.Penjualan).WithMany(p => p.Racikan).HasForeignKey(x => x.PenjualanId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PengaturanApotek>(e =>
        {
            e.ToTable("pengaturan_apotek");
            e.HasKey(x => x.FacilityId);
            e.Property(x => x.FacilityId).ValueGeneratedNever();
            e.Property(x => x.TarifRacik).HasPrecision(12, 2);
            e.Property(x => x.KodeTarifRacik).HasMaxLength(30);
        });
        modelBuilder.Entity<SipnapTerkirim>(e =>
        {
            e.ToTable("sipnap_terkirim");
            e.Property(x => x.Bulan).HasMaxLength(7).IsRequired();
            e.Property(x => x.OlehNama).HasMaxLength(150);
            e.HasIndex(x => new { x.FacilityId, x.Bulan });
        });
        modelBuilder.Entity<PermintaanStok>(e =>
        {
            e.ToTable("permintaan_stok");
            e.Property(x => x.Kode).HasMaxLength(40).IsRequired();
            e.Property(x => x.KodeObat).HasMaxLength(50).IsRequired();
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.Catatan).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.Property(x => x.CatatanPusat).HasMaxLength(300);
            e.Property(x => x.OlehNama).HasMaxLength(150);
            e.HasIndex(x => new { x.FacilityId, x.Kode }).IsUnique();
        });
        modelBuilder.Entity<StokBatch>(e =>
        {
            e.ToTable("stok_batch");
            e.Property(x => x.NoBatch).HasMaxLength(50).IsRequired();
            e.Property(x => x.Kedaluwarsa).HasMaxLength(10);
            e.Property(x => x.Sumber).HasMaxLength(20).IsRequired();
            e.HasOne<ObatKlinik>().WithMany().HasForeignKey(x => x.ObatKlinikId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ObatApotek>().WithMany().HasForeignKey(x => x.ObatApotekId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.FacilityId, x.ObatKlinikId, x.NoBatch });
            e.HasIndex(x => new { x.FacilityId, x.ObatApotekId, x.NoBatch });
        });
        modelBuilder.Entity<InformedConsent>(e =>
        {
            e.ToTable("informed_consent");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Tindakan).HasMaxLength(300).IsRequired();
            e.Property(x => x.PenjelasanRisiko).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Keputusan).HasMaxLength(10).IsRequired();
            e.Property(x => x.NamaPenandatangan).HasMaxLength(150).IsRequired();
            e.Property(x => x.Hubungan).HasMaxLength(50).IsRequired();
            e.Property(x => x.Saksi).HasMaxLength(150);
            e.Property(x => x.DokterNama).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.Konteks, x.RefId });
        });
        modelBuilder.Entity<KunjunganIgd>(e =>
        {
            e.ToTable("kunjungan_igd");
            e.Property(x => x.Nomor).HasMaxLength(10).IsRequired();
            e.Property(x => x.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(x => x.CaraDatang).HasMaxLength(50);
            e.Property(x => x.KeluhanUtama).HasMaxLength(500).IsRequired();
            e.Property(x => x.Triase).HasMaxLength(10);
            foreach (var p in new[] { "Tensi", "Nadi", "Napas", "Suhu", "SpO2", "Gcs" }) e.Property(p).HasMaxLength(20);
            e.Property(x => x.Anamnesis).HasMaxLength(1000);
            e.Property(x => x.Tindakan).HasMaxLength(1000);
            e.Property(x => x.Terapi).HasMaxLength(1000);
            e.Property(x => x.DiagnosisKerja).HasMaxLength(200);
            e.Property(x => x.Disposisi).HasMaxLength(20);
            e.Property(x => x.CatatanDisposisi).HasMaxLength(500);
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Biaya).HasPrecision(12, 2);
            e.Property(x => x.BiayaObat).HasPrecision(12, 2);
            e.Property(x => x.DibayarPasien).HasPrecision(12, 2);
            e.Property(x => x.BiayaTindakan).HasPrecision(12, 2);
            e.Property(x => x.BiayaLab).HasPrecision(12, 2);
            e.Property(x => x.DitanggungPenjamin).HasPrecision(12, 2);
            e.Property(x => x.NamaPenjamin).HasMaxLength(100);
            e.Property(x => x.NoKartuPenjamin).HasMaxLength(40);
            e.Property(x => x.MetodeBayar).HasMaxLength(50);
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dokter).WithMany().HasForeignKey(x => x.DokterId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.FacilityId, x.Tanggal, x.Nomor }).IsUnique();
        });
        modelBuilder.Entity<Kamar>(e =>
        {
            e.ToTable("kamar");
            e.Property(x => x.Kode).HasMaxLength(10).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(100).IsRequired();
            e.Property(x => x.Kelas).HasMaxLength(20).IsRequired();
            e.Property(x => x.TarifPerHari).HasPrecision(12, 2);
            e.Property(x => x.KodeTarif).HasMaxLength(30);
            e.HasIndex(x => new { x.FacilityId, x.Kode }).IsUnique();
        });
        modelBuilder.Entity<RawatInap>(e =>
        {
            e.ToTable("rawat_inap");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(x => x.AsalMasuk).HasMaxLength(20).IsRequired();
            e.Property(x => x.DiagnosisMasuk).HasMaxLength(200).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.CaraPulang).HasMaxLength(50);
            e.Property(x => x.DiagnosisAkhir).HasMaxLength(200);
            e.Property(x => x.RingkasanPulang).HasMaxLength(2000);
            e.Property(x => x.InstruksiPulang).HasMaxLength(1000);
            foreach (var p in new[] { "BiayaKamar", "BiayaVisite", "BiayaObat", "BiayaTindakan", "BiayaBhp", "BiayaLab", "Total", "DibayarPasien", "DitanggungPenjamin" }) e.Property(p).HasPrecision(12, 2);
            e.Property(x => x.NamaPenjamin).HasMaxLength(100);
            e.Property(x => x.NoKartuPenjamin).HasMaxLength(40);
            e.Property(x => x.MetodeBayar).HasMaxLength(50);
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Kamar).WithMany().HasForeignKey(x => x.KamarId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dokter).WithMany().HasForeignKey(x => x.DokterId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.FacilityId, x.Nomor }).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.Status });
        });
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_log");
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Modul).HasMaxLength(30).IsRequired();
            e.Property(x => x.Objek).HasMaxLength(100).IsRequired();
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Kolom).HasMaxLength(50).IsRequired();
            e.Property(x => x.NilaiLama).HasMaxLength(200);
            e.Property(x => x.NilaiBaru).HasMaxLength(200);
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.HasIndex(x => new { x.FacilityId, x.Waktu });
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
        });

        modelBuilder.Entity<KoreksiPembayaran>(e =>
        {
            e.ToTable("koreksi_pembayaran");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Jenis).HasMaxLength(10).IsRequired();
            e.Property(x => x.MetodeBaru).HasMaxLength(50);
            e.Property(x => x.PenjaminBaru).HasMaxLength(50);
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.NamaPasien).HasMaxLength(150).IsRequired();
            e.Property(x => x.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(x => x.MetodeSebelum).HasMaxLength(50).IsRequired();
            e.Property(x => x.NilaiDibayar).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(12).IsRequired();
            e.Property(x => x.DiajukanOleh).HasMaxLength(150).IsRequired();
            e.Property(x => x.DiputuskanOleh).HasMaxLength(150);
            e.Property(x => x.CatatanKeputusan).HasMaxLength(300);
            e.HasIndex(x => new { x.FacilityId, x.Status });
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
        });

        modelBuilder.Entity<ResepLayanan>(e =>
        {
            e.ToTable("resep_layanan");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(x => x.Aturan).HasMaxLength(150).IsRequired();
            e.Property(x => x.Harga).HasPrecision(12, 2);
            e.Property(x => x.Status).HasMaxLength(15).IsRequired();
            e.Property(x => x.PeringatanAlergi).HasMaxLength(300);
            e.Property(x => x.DimintaOleh).HasMaxLength(150).IsRequired();
            e.Property(x => x.DiprosesOleh).HasMaxLength(150);
            e.Property(x => x.AlasanBatal).HasMaxLength(300);
            e.Property(x => x.Racikan).HasMaxLength(100);
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
            e.HasIndex(x => new { x.FacilityId, x.Status });
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TarifPusat>(e =>
        {
            e.ToTable("tarif_pusat");
            e.Property(x => x.Kode).HasMaxLength(30).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Kategori).HasMaxLength(30).IsRequired();
            e.Property(x => x.BerlakuDi).HasMaxLength(100).IsRequired();
            e.Property(x => x.KelasKamar).HasMaxLength(20);
            e.Property(x => x.Icd9).HasMaxLength(20);
            e.Property(x => x.FeeJenis).HasMaxLength(10);
            e.Property(x => x.FeePorsi).HasMaxLength(300);
            e.Property(x => x.Konteks).HasMaxLength(20);
            foreach (var p in new[] { "Harga", "TarifBpjs", "FeeNilai" }) e.Property(p).HasPrecision(12, 2);
            e.HasIndex(x => new { x.FacilityId, x.Kode }).IsUnique();
        });
        modelBuilder.Entity<SegmenKamar>(e =>
        {
            e.ToTable("segmen_kamar");
            e.Property(x => x.NamaKamar).HasMaxLength(100).IsRequired();
            e.Property(x => x.Kelas).HasMaxLength(20).IsRequired();
            e.Property(x => x.KodeTarif).HasMaxLength(30);
            e.Property(x => x.TarifPerHari).HasPrecision(12, 2);
            e.HasOne(x => x.RawatInap).WithMany(r => r.Segmen).HasForeignKey(x => x.RawatInapId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TindakanPasien>(e =>
        {
            e.ToTable("tindakan_pasien");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.KodeTarif).HasMaxLength(30);
            e.Property(x => x.NamaTindakan).HasMaxLength(150).IsRequired();
            foreach (var p in new[] { "Tarif", "TotalFee" }) e.Property(p).HasPrecision(12, 2);
            e.Property(x => x.AturanFee).HasMaxLength(200);
            e.Property(x => x.Catatan).HasMaxLength(500);
            e.Property(x => x.Sumber).HasMaxLength(10).IsRequired();
            e.Property(x => x.Status).HasMaxLength(10).IsRequired();
            e.Property(x => x.AlasanBatal).HasMaxLength(300);
            e.Property(x => x.DibatalkanOleh).HasMaxLength(150);
            e.Property(x => x.DicatatOlehUserId).HasMaxLength(255);
            e.Property(x => x.DicatatOleh).HasMaxLength(150).IsRequired();
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
            e.HasIndex(x => new { x.FacilityId, x.Waktu });
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<TindakanPetugas>(e =>
        {
            e.ToTable("tindakan_petugas");
            e.Property(x => x.UserId).HasMaxLength(255).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.Peran).HasMaxLength(20).IsRequired();
            e.Property(x => x.Fee).HasPrecision(12, 2);
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.Tindakan).WithMany(t => t.Petugas).HasForeignKey(x => x.TindakanPasienId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TindakanBhp>(e =>
        {
            e.ToTable("tindakan_bhp");
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Satuan).HasMaxLength(30).IsRequired();
            e.Property(x => x.Harga).HasPrecision(12, 2);
            e.Property(x => x.NoBatch).HasMaxLength(200);
            e.HasOne(x => x.Tindakan).WithMany(t => t.Bhp).HasForeignKey(x => x.TindakanPasienId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TindakanPoli>(e =>
        {
            e.ToTable("tindakan_poli");
            e.HasKey(x => new { x.TindakanMedisId, x.PoliId });
            e.HasOne(x => x.Tindakan).WithMany(t => t.Poli).HasForeignKey(x => x.TindakanMedisId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Poli).WithMany().HasForeignKey(x => x.PoliId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ObatKlinik>().Property(x => x.ZatAktif).HasMaxLength(100);
        modelBuilder.Entity<ObatKlinik>().Property(x => x.Kekuatan).HasMaxLength(40);
        modelBuilder.Entity<ObatKlinik>().Property(x => x.BentukSediaan).HasMaxLength(40);
        modelBuilder.Entity<BarisPembayaran>(e =>
        {
            e.ToTable("baris_pembayaran");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Nomor).HasMaxLength(30).IsRequired();
            e.Property(x => x.Metode).HasMaxLength(20).IsRequired();
            foreach (var p in new[] { "Nominal", "Diterima", "Kembalian" }) e.Property(p).HasPrecision(14, 2);
            e.Property(x => x.NoReferensi).HasMaxLength(60);
            e.Property(x => x.OlehUserId).HasMaxLength(255);
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
            e.HasIndex(x => x.ShiftId);
        });
        modelBuilder.Entity<PembayaranLab>(e =>
        {
            e.ToTable("pembayaran_lab");
            e.Property(x => x.Nomor).HasMaxLength(30).IsRequired();
            e.Property(x => x.LabIds).HasMaxLength(500).IsRequired();
            e.Property(x => x.Rincian).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Penjamin).HasMaxLength(60).IsRequired();
            e.Property(x => x.MetodeBayar).HasMaxLength(60).IsRequired();
            e.Property(x => x.Total).HasPrecision(14, 2);
            e.Property(x => x.OlehUserId).HasMaxLength(255);
            e.HasIndex(x => new { x.FacilityId, x.KunjunganId });
        });
        modelBuilder.Entity<ItemTambahanTagihan>(e =>
        {
            e.ToTable("item_tambahan_tagihan");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.KodeTarif).HasMaxLength(40).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Harga).HasPrecision(14, 2);
            e.Property(x => x.OlehUserId).HasMaxLength(255);
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
        });
        modelBuilder.Entity<RiwayatHasilLab>(e =>
        {
            e.ToTable("riwayat_hasil_lab");
            e.Property(x => x.NamaPemeriksaan).HasMaxLength(150).IsRequired();
            e.Property(x => x.HasilLama).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.Property(x => x.OlehUserId).HasMaxLength(255);
            e.HasIndex(x => new { x.FacilityId, x.KunjunganId });
        });
        modelBuilder.Entity<PenilaianKunjungan>(e =>
        {
            e.ToTable("penilaian_kunjungan");
            e.Property(x => x.Token).HasMaxLength(40).IsRequired();
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Layanan).HasMaxLength(200).IsRequired();
            e.Property(x => x.Komentar).HasMaxLength(1000);
            e.Property(x => x.Kanal).HasMaxLength(10);
            e.HasIndex(x => x.Token).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId }).IsUnique();   // 1 kunjungan = 1 penilaian
            e.HasIndex(x => new { x.FacilityId, x.DiisiPada });
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<PenjaminPasien>(e =>
        {
            e.ToTable("penjamin_pasien");
            e.Property(x => x.Kategori).HasMaxLength(30).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(100).IsRequired();
            e.Property(x => x.NomorKartu).HasMaxLength(40);
            e.Property(x => x.Keterangan).HasMaxLength(100);
            e.HasIndex(x => new { x.FacilityId, x.PasienId });
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<PeriodePenjaminInap>(e =>
        {
            e.ToTable("periode_penjamin_inap");
            e.Property(x => x.Kategori).HasMaxLength(30).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(100).IsRequired();
            e.Property(x => x.NomorKartu).HasMaxLength(40);
            e.Property(x => x.Alasan).HasMaxLength(300);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.RawatInap).WithMany(r => r.PeriodePenjamin).HasForeignKey(x => x.RawatInapId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ItemPribadi>(e =>
        {
            e.ToTable("item_pribadi");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Kunci).HasMaxLength(60).IsRequired();
            e.Property(x => x.NamaItem).HasMaxLength(200).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
        });
        modelBuilder.Entity<SubstitusiObat>(e =>
        {
            e.ToTable("substitusi_obat");
            e.Property(x => x.NamaAsal).HasMaxLength(150).IsRequired();
            e.Property(x => x.NamaBaru).HasMaxLength(150).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(300).IsRequired();
            e.Property(x => x.OlehUserId).HasMaxLength(255);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            foreach (var p in new[] { "HargaAsal", "HargaBaru" }) e.Property(p).HasPrecision(12, 2);
            e.HasIndex(x => new { x.FacilityId, x.KunjunganId });
        });
        modelBuilder.Entity<SuratKeterangan>(e =>
        {
            e.ToTable("surat_keterangan");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.Jenis).HasMaxLength(10).IsRequired();
            e.Property(x => x.Status).HasMaxLength(15).IsRequired();
            e.Property(x => x.Diagnosis).HasMaxLength(200);
            e.Property(x => x.Keperluan).HasMaxLength(150);
            e.Property(x => x.Hasil).HasMaxLength(15);
            e.Property(x => x.Catatan).HasMaxLength(200);
            e.Property(x => x.DokterNama).HasMaxLength(150).IsRequired();
            e.Property(x => x.DokterUserId).HasMaxLength(255);
            e.Property(x => x.CatatanKembali).HasMaxLength(300);
            e.Property(x => x.DikembalikanOleh).HasMaxLength(150);
            e.Property(x => x.DicetakOleh).HasMaxLength(150);
            e.Property(x => x.AlasanBatal).HasMaxLength(300);
            e.HasIndex(x => new { x.FacilityId, x.Nomor }).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.Status });
            e.HasIndex(x => x.KunjunganId);
            e.HasOne(x => x.Kunjungan).WithMany().HasForeignKey(x => x.KunjunganId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Rujukan>(e =>
        {
            e.ToTable("rujukan");
            e.Property(x => x.Nomor).HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasMaxLength(15).IsRequired();
            e.Property(x => x.Diagnosis).HasMaxLength(200).IsRequired();
            e.Property(x => x.Alasan).HasMaxLength(500).IsRequired();
            e.Property(x => x.RingkasanKlinis).HasMaxLength(1000);
            e.Property(x => x.TerapiDiberikan).HasMaxLength(500);
            e.Property(x => x.Kondisi).HasMaxLength(200);
            e.Property(x => x.DokterNama).HasMaxLength(150).IsRequired();
            e.Property(x => x.DokterUserId).HasMaxLength(255);
            e.Property(x => x.FaskesTujuan).HasMaxLength(150).IsRequired();
            e.Property(x => x.PoliTujuan).HasMaxLength(100);
            e.Property(x => x.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(x => x.NoKartu).HasMaxLength(30);
            e.Property(x => x.NoRujukanBpjs).HasMaxLength(30);
            e.Property(x => x.CatatanKembali).HasMaxLength(300);
            foreach (var p in new[] { "DikembalikanOleh", "DipanggilOleh", "DifinalkanOleh", "DicetakOleh", "DibatalkanOleh" }) e.Property(p).HasMaxLength(150);
            e.Property(x => x.AlasanBatal).HasMaxLength(300);
            e.HasIndex(x => new { x.FacilityId, x.Nomor }).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.Status });
            e.HasIndex(x => x.KunjunganId);
            e.HasOne(x => x.Kunjungan).WithMany().HasForeignKey(x => x.KunjunganId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<LabLayanan>(e =>
        {
            e.ToTable("lab_layanan");
            e.Property(x => x.Konteks).HasMaxLength(5).IsRequired();
            e.Property(x => x.Nama).HasMaxLength(150).IsRequired();
            e.Property(x => x.Harga).HasPrecision(12, 2);
            e.Property(x => x.Rujukan).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(10).IsRequired();
            e.Property(x => x.Hasil).HasMaxLength(1000);
            e.Property(x => x.Catatan).HasMaxLength(300);
            e.Property(x => x.DimintaOleh).HasMaxLength(150).IsRequired();
            e.Property(x => x.DiprosesOleh).HasMaxLength(150);
            e.Property(x => x.AlasanBatal).HasMaxLength(300);
            e.HasIndex(x => new { x.FacilityId, x.Konteks, x.RefId });
            e.HasIndex(x => new { x.FacilityId, x.Status });
            e.HasOne(x => x.Pasien).WithMany().HasForeignKey(x => x.PasienId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatatanIgd>(e =>
        {
            e.ToTable("catatan_igd");
            e.Property(x => x.Profesi).HasMaxLength(20).IsRequired();
            foreach (var p in new[] { "Tensi", "Nadi", "Napas", "Suhu", "SpO2", "Gcs" }) e.Property(p).HasMaxLength(20);
            e.Property(x => x.Tindakan).HasMaxLength(500);
            e.Property(x => x.Keterangan).HasMaxLength(1000);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.KunjunganIgd).WithMany(k => k.Catatan).HasForeignKey(x => x.KunjunganIgdId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CatatanInap>(e =>
        {
            e.ToTable("catatan_inap");
            e.Property(x => x.Jenis).HasMaxLength(10).IsRequired();
            e.Property(x => x.Profesi).HasMaxLength(20).IsRequired();
            foreach (var p in new[] { "Subjektif", "Objektif", "Asesmen", "Rencana", "Instruksi" }) e.Property(p).HasMaxLength(1000);
            e.Property(x => x.Keterangan).HasMaxLength(300);
            e.Property(x => x.Tarif).HasPrecision(12, 2);
            e.Property(x => x.OlehNama).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.RawatInap).WithMany(r => r.Catatan).HasForeignKey(x => x.RawatInapId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<KunjunganDetail>(e =>
        {
            e.ToTable("kunjungan_detail");
            e.HasKey(d => d.KunjunganId);
            e.Property(d => d.Data).HasColumnType("longtext").IsRequired();
            e.Property(d => d.OlehUserId).HasMaxLength(255);
            e.HasOne(d => d.Kunjungan).WithOne().HasForeignKey<KunjunganDetail>(d => d.KunjunganId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Pembayaran>(e =>
        {
            e.ToTable("pembayaran");
            e.Property(p => p.Diskon).HasPrecision(12, 2);
            e.Property(p => p.Promo).HasMaxLength(150);
            e.Property(p => p.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(p => p.MetodeBayar).HasMaxLength(50).IsRequired();
            e.Property(p => p.Konsultasi).HasPrecision(12, 2);
            e.Property(p => p.Lab).HasPrecision(12, 2);
            e.Property(p => p.Obat).HasPrecision(12, 2);
            e.Property(p => p.Tindakan).HasPrecision(12, 2);
            e.Property(p => p.Administrasi).HasPrecision(12, 2);
            e.Property(p => p.TotalLayanan).HasPrecision(12, 2);
            e.Property(p => p.DibayarPasien).HasPrecision(12, 2);
            e.Property(p => p.DitanggungPenjamin).HasPrecision(12, 2);
            e.Property(p => p.OlehUserId).HasMaxLength(255);
            e.HasIndex(p => p.KunjunganId).IsUnique(); // satu kunjungan hanya dibayar sekali
            e.HasIndex(p => new { p.FacilityId, p.Tanggal });
            e.HasOne(p => p.Kunjungan).WithMany().HasForeignKey(p => p.KunjunganId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PembayaranItem>(e =>
        {
            e.ToTable("pembayaran_item");
            e.Property(i => i.Jenis).HasMaxLength(20).IsRequired();
            e.Property(i => i.Nama).HasMaxLength(150).IsRequired();
            e.Property(i => i.Harga).HasPrecision(12, 2);
            e.HasOne(i => i.Pembayaran).WithMany(p => p.Item).HasForeignKey(i => i.PembayaranId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Apotek ----------
        modelBuilder.Entity<ObatApotek>(e =>
        {
            e.Property(x => x.KodePusat).HasMaxLength(50);
            e.Property(x => x.KategoriPusat).HasMaxLength(100);
            e.ToTable("obat_apotek");
            e.Property(o => o.Nama).HasMaxLength(150).IsRequired();
            e.Property(o => o.Kategori).HasMaxLength(20).IsRequired();
            e.Property(o => o.Satuan).HasMaxLength(30).IsRequired();
            e.Property(o => o.Harga).HasPrecision(12, 2);
            e.Property(o => o.Deskripsi).HasMaxLength(500);
            e.Ignore(o => o.PerluResep);
            e.Ignore(o => o.Terkendali);
            e.HasIndex(o => new { o.FacilityId, o.Nama }).IsUnique();
            e.HasOne(o => o.Facility).WithMany().HasForeignKey(o => o.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PesananApotek>(e =>
        {
            e.ToTable("pesanan_apotek");
            e.Property(p => p.Kode).HasMaxLength(20).IsRequired();
            e.Property(p => p.NamaPembeli).HasMaxLength(150).IsRequired();
            e.Property(p => p.NoHp).HasMaxLength(20).IsRequired();
            e.Property(p => p.Metode).HasMaxLength(10).IsRequired();
            e.Property(p => p.Alamat).HasMaxLength(500);
            e.Property(p => p.Kecamatan).HasMaxLength(100);
            e.Property(p => p.JarakKm).HasPrecision(6, 1);
            e.Property(p => p.Subtotal).HasPrecision(12, 2);
            e.Property(p => p.Ongkir).HasPrecision(12, 2);
            e.Property(p => p.Total).HasPrecision(12, 2);
            e.Property(p => p.MetodeBayar).HasMaxLength(50).IsRequired();
            e.Property(p => p.Status).HasMaxLength(20).IsRequired();
            e.Property(p => p.FileResep).HasMaxLength(255);
            e.Property(p => p.Catatan).HasMaxLength(500);
            e.Property(p => p.CatatanApoteker).HasMaxLength(500);
            e.HasIndex(p => p.Kode).IsUnique();
            e.HasIndex(p => new { p.FacilityId, p.Status });
            e.HasOne(p => p.Facility).WithMany().HasForeignKey(p => p.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PesananApotekItem>(e =>
        {
            e.ToTable("pesanan_apotek_item");
            e.Property(i => i.NamaObat).HasMaxLength(150).IsRequired();
            e.Property(i => i.NoBatch).HasMaxLength(200);
            e.Property(i => i.Harga).HasPrecision(12, 2);
            e.HasOne(i => i.Pesanan).WithMany(p => p.Item).HasForeignKey(i => i.PesananId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Obat).WithMany().HasForeignKey(i => i.ObatId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PesananApotekRiwayat>(e =>
        {
            e.ToTable("pesanan_apotek_riwayat");
            e.Property(r => r.Status).HasMaxLength(20).IsRequired();
            e.Property(r => r.OlehUserId).HasMaxLength(255);
            e.HasOne(r => r.Pesanan).WithMany(p => p.Riwayat).HasForeignKey(r => r.PesananId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Outlet.SinkronAntrean>(e =>
        {
            e.ToTable("sinkron_antrean");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasMaxLength(32);
            e.Property(x => x.Jenis).HasMaxLength(40).IsRequired();
            e.Property(x => x.Ringkasan).HasMaxLength(200).IsRequired();
            e.Property(x => x.NilaiJuta).HasPrecision(14, 4);
            e.Property(x => x.Penjamin).HasMaxLength(50);
            e.Property(x => x.Poli).HasMaxLength(100);
            e.Property(x => x.Dokter).HasMaxLength(150);
            e.Property(x => x.Kanal).HasMaxLength(20);
            e.Property(x => x.Payload).HasColumnType("longtext");
            e.HasIndex(x => new { x.TerkirimPada, x.DibuatPada });
        });

        modelBuilder.Entity<AppUser>(e =>
        {
            e.Property(u => u.NamaLengkap).HasMaxLength(150).IsRequired();
            e.Property(u => u.ErpUserId).HasMaxLength(40);
            e.HasIndex(u => u.ErpUserId).IsUnique();
            e.HasOne(u => u.Facility).WithMany().HasForeignKey(u => u.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
