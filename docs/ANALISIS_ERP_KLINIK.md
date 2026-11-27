# Analisis ERP Klinik dari Pembimbing vs SimFaskes

Dibuat 27 November 2026 dari arsip `ERPKLINIK.rar` (dibaca saja, tidak dijalankan).

## 1. Isi ERP

| Bagian | Folder | Port | Isi |
|---|---|---|---|
| Server pusat (VPS) | `servercloud/backend` + `frontend` | 5180 | Panel admin semua outlet |
| Server lokal Klinik Utama | `serverlocal/klinikutama` | 5181-5183 | Panel outlet klinik (rawat inap aktif) |
| Server lokal Klinik Pratama | `serverlocal/klinikpratama` | 5181-5183 | Sama dengan Klinik Utama, menu BPJS versi P-Care |
| Server lokal Apotek | `serverlocal/apotek` | 5181-5183 | Panel outlet apotek |
| Desain | `Admin Panel Klinik Multi-Cabang.html`, `Infografis Cloud ERP Klinik Multi-Cabang.png` | - | Mockup panel admin dan diagram arsitektur |

**Teknologi:** .NET 10 minimal API (tanpa controller), Angular 19, CSS biasa.

**Keadaan:** ini **prototipe tampilan dan kerangka arsitektur**, belum sistem yang berjalan dengan data:

- Tidak ada database: semua data (outlet, user, angka dashboard) ditulis langsung di kode dan hilang saat server dimatikan.
- Tidak ada login atau hak akses, dan CORS mengizinkan semua asal.
- Endpoint hanya `cloud-info`/`outlet-info`, `menu`, `dashboard`, `users`, `outlets`.
- Frontend satu halaman: menu samping dari API, isi halaman baru untuk Dashboard, Buat user, dan Tambah outlet.
- Klinik Utama dan Klinik Pratama adalah salinan proyek yang hampir sama.

Yang paling berharga dari ERP: **struktur menu lengkap per jenis outlet** (lingkup sistem yang diinginkan) dan **arsitektur server pusat + server lokal per outlet**. Arsitekturnya sama dengan konsep SimFaskes (bahan 01).

## 2. Pemetaan Menu ERP ke SimFaskes

Status: **Ada** = sudah berjalan dengan database; **Sebagian**; **Belum**.

### 2.1 Server lokal klinik

| Menu ERP | Item | SimFaskes |
|---|---|---|
| Dashboard Outlet | Ringkasan Hari Ini | Ada (`/staff/dashboard`) |
| | Status Koneksi, Antrean Sinkronisasi | Belum |
| Pendaftaran | Pasien Baru/Lama | Ada |
| | Antrean Online | Ada (buat janji, cek antrean, layar TV) |
| | Verifikasi BPJS, Validasi NIK & IHS, Rujukan Masuk, Admisi & SEP | Belum |
| Rawat Jalan | Antrean Poli, Pemeriksaan SOAP, Resep Elektronik | Ada |
| | Diagnosa & Tindakan | Sebagian (diagnosis ada, tindakan belum) |
| | Order Lab/Radiologi | Sebagian (lab ada, radiologi belum) |
| | Rujukan Keluar | Belum |
| Rawat Inap, IGD | semua | Belum (triase perawat rawat jalan sudah ada) |
| Rekam Medis | RME | Sebagian (detail per kunjungan, masih JSON) |
| | Riwayat Pasien, Pengkodean, Resume, Informed Consent | Belum |
| Penunjang Medis | Laboratorium | Ada |
| | Radiologi, Fisioterapi | Belum |
| Farmasi | Resep Masuk, Penyerahan Obat | Ada |
| | Stok Farmasi | Sebagian (stok ada, mutasi belum) |
| | Retur & Expired | Sebagian (peringatan kedaluwarsa di owner) |
| Kasir | Tagihan Pasien, Pembayaran | Ada |
| | Deposit, Tutup Kasir, Refund | Belum |
| BPJS Kesehatan | Cek Kepesertaan, SEP, VClaim, P-Care, Mobile JKN, Aplicares, Log | Belum |
| SATUSEHAT | semua | Belum |
| Inventory Outlet | semua | Belum |
| Laporan Outlet | Kunjungan, Pendapatan | Sebagian (ada di owner + Excel) |
| | Laporan BPJS, Regulasi | Belum |
| Sinkronisasi | semua | Belum |
| Pengguna Outlet | semua | Belum (akun dari seeder) |
| Pengaturan Lokal | semua | Belum |

### 2.2 Server lokal apotek

| Menu ERP | Item | SimFaskes |
|---|---|---|
| Penjualan | Resep | Ada (pesanan online dengan unggah resep) |
| | Penjualan Bebas (OTC) | Sebagian (online ada, kasir langsung di toko belum) |
| | Cek Stok Cepat | Ada (halaman petugas apotek) |
| | Retur Penjualan | Belum |
| Kasir | Transaksi, Tutup Kasir | Belum |
| Pelayanan Farmasi | Telaah Resep | Ada (cek resep, terima/tolak) |
| | Peracikan, Etiket, Narkotika/Psikotropika | Belum |
| Stok Obat | Stok | Sebagian (stok ada, batch apotek dan penerimaan belum) |
| | Penerimaan, Permintaan ke Pusat, Mutasi, Opname, Rusak/Expired | Belum |
| Integrasi | SATUSEHAT Medication, BPJS PRB | Belum |
| Laporan Apotek | Penjualan, Obat Terlaris | Sebagian (di owner) |
| | Stok, Laba, Narkotika | Belum |
| Sinkronisasi, Pengguna, Pengaturan | semua | Belum |

### 2.3 Server pusat

| Menu ERP | SimFaskes |
|---|---|
| Dashboard: Ringkasan, Kinerja per Outlet, Notifikasi | Ada (`/staff/owner`, peringatan otomatis) |
| Dashboard: Status Sinkronisasi, Status Integrasi | Belum |
| Manajemen Outlet | Sebagian (tabel `facility`, belum ada halaman) |
| HR: Manajemen User, Role & Permission | Sebagian (10 peran, akun dari seeder, belum ada halaman) |
| HR lain, Keuangan, Akunting, Purchasing, GA, Marketing | Belum |
| Inventory pusat | Belum |
| Integrasi SATUSEHAT/BPJS | Belum |
| Laporan Konsolidasi: Kunjungan & Pendapatan | Ada (+ ekspor Excel) |
| Laporan lain | Belum |
| Pengaturan: Master Tarif | Sebagian (master poli) |
| Pengaturan: Audit Trail | Sebagian (riwayat status kunjungan dan pesanan) |
| Pengaturan: 2FA, Backup, Manajemen Server Lokal | Belum |

## 3. Perbedaan yang Perlu Diputuskan

| Hal | ERP | SimFaskes |
|---|---|---|
| Susunan proyek | 4 proyek terpisah (1 pusat + 3 outlet), kode klinik digandakan | 1 proyek, rencana "satu kode tiga mode" |
| Angular | 19 | 21 |
| Database | Belum ada | MariaDB, 16 tabel + Identity |
| Login | Belum ada | Identity + JWT, 10 peran |
| Bentuk API | Minimal API di `Program.cs` | Controller + service |
| Tampilan | Panel admin dengan menu samping kelompok | Halaman per peran, portal pasien, 3D |
