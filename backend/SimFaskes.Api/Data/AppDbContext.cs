using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace SimFaskes.Api.Data;

// IdentityDbContext otomatis nambahin tabel user, role, dan relasinya (AspNetUsers, AspNetRoles, dst).
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Facility> Facility => Set<Facility>();
    public DbSet<Poli> Poli => Set<Poli>();
    public DbSet<Dokter> Dokter => Set<Dokter>();
    public DbSet<Pasien> Pasien => Set<Pasien>();
    public DbSet<Kunjungan> Kunjungan => Set<Kunjungan>();
    public DbSet<KunjunganRiwayat> KunjunganRiwayat => Set<KunjunganRiwayat>();
    public DbSet<AntreanCounter> AntreanCounter => Set<AntreanCounter>();
    public DbSet<ObatApotek> ObatApotek => Set<ObatApotek>();
    public DbSet<ObatKlinik> ObatKlinik => Set<ObatKlinik>();
    public DbSet<PemeriksaanLab> PemeriksaanLab => Set<PemeriksaanLab>();
    public DbSet<KunjunganDetail> KunjunganDetail => Set<KunjunganDetail>();
    public DbSet<Pembayaran> Pembayaran => Set<Pembayaran>();
    public DbSet<PembayaranItem> PembayaranItem => Set<PembayaranItem>();
    public DbSet<PesananApotek> PesananApotek => Set<PesananApotek>();
    public DbSet<PesananApotekItem> PesananApotekItem => Set<PesananApotekItem>();
    public DbSet<PesananApotekRiwayat> PesananApotekRiwayat => Set<PesananApotekRiwayat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder); // wajib, buat tabel-tabel Identity

        modelBuilder.Entity<Facility>(e =>
        {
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

        modelBuilder.Entity<Dokter>(e =>
        {
            e.ToTable("dokter");
            e.Property(d => d.Nama).HasMaxLength(150).IsRequired();
            e.Property(d => d.NomorStr).HasMaxLength(30).IsRequired();
            e.Property(d => d.Spesialisasi).HasMaxLength(100);
            e.Property(d => d.NoHp).HasMaxLength(20);
            e.Property(d => d.HariPraktik).HasMaxLength(20).IsRequired();
            e.Property(d => d.JamPraktik).HasMaxLength(200).IsRequired();
            e.HasIndex(d => new { d.FacilityId, d.NomorStr }).IsUnique();
            e.HasOne(d => d.Facility).WithMany().HasForeignKey(d => d.FacilityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.Poli).WithMany().HasForeignKey(d => d.PoliId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.SetNull);

            e.HasData(
                new Dokter { Id = 1, FacilityId = 1, PoliId = 1, Nama = "dr. Rania Maheswari", NomorStr = "STR-DEMO-0001", Spesialisasi = "Dokter Umum", HariPraktik = "1,2,3,4,5", JamPraktik = "08.00,08.30,09.00,09.30,10.00,10.30,11.00" },
                new Dokter { Id = 2, FacilityId = 1, PoliId = 1, Nama = "dr. Bagas Pratama", NomorStr = "STR-DEMO-0002", Spesialisasi = "Dokter Umum", HariPraktik = "1,3,5,6", JamPraktik = "13.00,13.30,14.00,14.30,15.00,15.30" },
                new Dokter { Id = 3, FacilityId = 1, PoliId = 2, Nama = "drg. Salsa Nirmala", NomorStr = "STR-DEMO-0003", Spesialisasi = "Dokter Gigi", HariPraktik = "1,2,4,6", JamPraktik = "09.00,09.45,10.30,11.15,13.00,13.45" },
                new Dokter { Id = 4, FacilityId = 1, PoliId = 2, Nama = "drg. Yoga Ardiansyah", NomorStr = "STR-DEMO-0004", Spesialisasi = "Dokter Gigi", HariPraktik = "3,5", JamPraktik = "14.00,14.45,15.30,16.15" },
                new Dokter { Id = 5, FacilityId = 1, PoliId = 3, Nama = "dr. Maya Kusuma, Sp.OG", NomorStr = "STR-DEMO-0005", Spesialisasi = "Spesialis Kandungan", HariPraktik = "2,4", JamPraktik = "09.00,09.30,10.00,10.30,11.00" },
                new Dokter { Id = 6, FacilityId = 1, PoliId = 3, Nama = "dr. Dimas Wicaksono, Sp.A", NomorStr = "STR-DEMO-0006", Spesialisasi = "Spesialis Anak", HariPraktik = "1,3,5", JamPraktik = "10.00,10.30,11.00,11.30,13.00" }
            );
        });

        modelBuilder.Entity<Pasien>(e =>
        {
            e.ToTable("pasien");
            e.Property(p => p.NoRm).HasMaxLength(20).IsRequired();
            e.Property(p => p.Nama).HasMaxLength(150).IsRequired();
            e.Property(p => p.Nik).HasMaxLength(16).IsRequired();
            e.Property(p => p.NoHp).HasMaxLength(20).IsRequired();
            e.Property(p => p.Alergi).HasMaxLength(200);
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
            e.ToTable("obat_klinik");
            e.Property(o => o.Nama).HasMaxLength(150).IsRequired();
            e.Property(o => o.Satuan).HasMaxLength(30).IsRequired();
            e.Property(o => o.Harga).HasPrecision(12, 2);
            e.Property(o => o.Batch).HasMaxLength(30);
            e.Property(o => o.Kedaluwarsa).HasMaxLength(7);
            e.HasIndex(o => new { o.FacilityId, o.Nama }).IsUnique();
            e.HasOne(o => o.Facility).WithMany().HasForeignKey(o => o.FacilityId).OnDelete(DeleteBehavior.Restrict);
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
            e.Property(p => p.Penjamin).HasMaxLength(50).IsRequired();
            e.Property(p => p.MetodeBayar).HasMaxLength(50).IsRequired();
            e.Property(p => p.Konsultasi).HasPrecision(12, 2);
            e.Property(p => p.Lab).HasPrecision(12, 2);
            e.Property(p => p.Obat).HasPrecision(12, 2);
            e.Property(p => p.TotalLayanan).HasPrecision(12, 2);
            e.Property(p => p.DibayarPasien).HasPrecision(12, 2);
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
            e.ToTable("obat_apotek");
            e.Property(o => o.Nama).HasMaxLength(150).IsRequired();
            e.Property(o => o.Kategori).HasMaxLength(20).IsRequired();
            e.Property(o => o.Satuan).HasMaxLength(30).IsRequired();
            e.Property(o => o.Harga).HasPrecision(12, 2);
            e.Property(o => o.Deskripsi).HasMaxLength(500);
            e.Ignore(o => o.PerluResep);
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

        modelBuilder.Entity<AppUser>(e =>
        {
            e.Property(u => u.NamaLengkap).HasMaxLength(150).IsRequired();
            e.HasOne(u => u.Facility).WithMany().HasForeignKey(u => u.FacilityId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
