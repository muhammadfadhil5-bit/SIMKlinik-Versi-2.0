# Catatan Keputusan & Asumsi

Setiap keputusan teknis atau asumsi yang tidak dijelaskan dokumen dicatat di sini (tanggal + alasan).
Acuan: `docs/IMPLEMENTATION_PLAN_SIM_FASKES.md` dan `docs/Rancangan SIM Faskes dengan Peta Antrean 3D.pdf`.

## 2026-11-17

### D-001 Stack mengikuti pembimbing, bukan dokumen
- Dokumen menyebut Laravel 13 + SQL Server. Pembimbing menetapkan **.NET + MariaDB**, frontend bebas.
- Dipakai: ASP.NET Core Web API, EF Core + Pomelo (MariaDB), ASP.NET Core Identity + JWT.
- Frontend: React + Vite + Tailwind 4 + DaisyUI 5 (belum dibuat). **Sudah diganti Angular, lihat D-012 dan D-014.**

### D-002 Versi .NET 10 dengan EF Core 9
- SDK terpasang .NET 10, tetapi Pomelo (provider MariaDB) baru mendukung EF Core 9.
- EF Core 9 tetap jalan di runtime .NET 10. Sudah diuji: build, migration, dan API berjalan normal.
- Paket EF Core/Identity.EntityFrameworkCore dikunci di versi 9.0.x. Jangan naikkan ke 10 sebelum Pomelo mendukung.

### D-003 MariaDB 12.3.4 (Laragon)
- Versi server ditulis manual di `Program.cs` (`MariaDbServerVersion(12,3,4)`) supaya `dotnet ef migrations` tidak butuh DB menyala.
- Rancangan meminta versi LTS. Perlu dicek versi MariaDB di tempat magang; kalau beda, ubah angka versi itu saja.

### D-004 Siap multi-cabang dari awal
- Tabel `facility` dibuat sekarang, isinya 1 klinik (`KLINIK01`).
- Data utama (`poli`, user) punya `FacilityId`. Kode poli unik **per fasilitas**.
- `FacilityId` tidak pernah diterima dari client; selalu diambil dari token user yang login.

### D-005 Login: Identity + JWT
- Endpoint: `POST /api/auth/login`, `GET /api/auth/me`.
- Token berlaku 8 jam (satu shift). Isi token: id user, username, nama, `facility_id`, role.
- Password minimal 8 karakter. Salah 5x → akun dikunci 5 menit.
- Pesan gagal login disamakan ("Username atau password salah") supaya username tidak bisa ditebak.

### D-006 Sembilan role staf
- SuperAdmin, Owner, KepalaKlinik, Pendaftaran, Perawat, Dokter, Farmasi, Laboratorium, Kasir.
- Akuntan, Admin BPJS, dan Pasien ditunda bersama modulnya.
- Satu user boleh punya lebih dari satu role (bawaan Identity, many-to-many).
- Mode Development: seeder membuat 1 akun test per role (username = nama role huruf kecil, `lab` untuk Laboratorium). Password ada di `appsettings.Development.json`. **Hanya untuk development.**

### D-007 Hak akses master Poli
- Lihat: semua role yang login. Tambah/ubah/hapus: SuperAdmin.
- Asumsi: master data dikelola SuperAdmin (rancangan bagian 8). Bisa dibuka untuk Kepala Klinik kalau pembimbing setuju.

### D-008 Database dev dibuat ulang
- Migration awal dibuat ulang dari nol saat menambah `facility_id`, karena isi DB masih data contoh saja. Setelah ada data asli, perubahan struktur wajib lewat migration baru.

## 2026-11-18

### D-009 Tampilan statis dibuat lebih dulu
- Frontend memakai React + Vite + Tailwind 4 + DaisyUI 5 dengan JavaScript biasa, sesuai rancangan. **Sudah diganti Angular, lihat D-012.**
- Data masih contoh dan disimpan di localStorage browser, supaya alur bisa didemokan sebelum API selesai.
- Urutan layanan mengikuti asumsi rancangan: bayar di kasir, lalu obat diserahkan. Masih perlu dikonfirmasi ke pembimbing.
- Bagian testimoni diganti pertanyaan umum, karena belum ada testimoni asli.

### D-010 Frontend mulai tersambung ke API
- Yang tersambung: login, cek sesi, hak akses per role, dan master poli. Modul lain tetap memakai data contoh sampai API-nya dibuat.
- Frontend memanggil `/api` lewat proxy ke `http://localhost:5052`, sehingga belum perlu pengaturan CORS. Di Angular, proxy diatur di `frontend-angular/proxy.conf.json`.
- Token disimpan di `sessionStorage`, jadi hilang saat tab ditutup dan tiap tab bisa login dengan peran berbeda.
- Tabel `poli` ditambah kolom `Prefix`, `Tarif`, dan `Deskripsi` karena dibutuhkan nomor antrean, tagihan, dan portal pasien.
- `GET /api/poli/publik` tanpa login dipakai portal pasien. Karena portal belum punya login, endpoint ini memakai fasilitas utama (Id 1).

## 2026-11-19

### D-011 API pasien, dokter, kunjungan, dan antrean
- Nomor antrean memakai tabel `antrean_counter` per poli per hari di dalam transaksi database, ditambah unique index sebagai pengaman. Sudah diuji dengan 20 pendaftaran bersamaan tanpa nomor kembar.
- Perpindahan status divalidasi di server berdasarkan status asal, status tujuan, dan role. Setiap perubahan dicatat di `kunjungan_riwayat`.
- Endpoint publik hanya mengembalikan nomor antrean, tanpa nama atau data medis.
- Owner dan SuperAdmin melihat kunjungan tanpa identitas pasien.
- Jadwal dokter sementara disimpan sebagai teks di tabel `dokter` (`HariPraktik`, `JamPraktik`). Kuota dan tabel jadwal terpisah menyusul.
- Asumsi: dokter masih melihat semua antrean pemeriksaan. Pembatasan pasien sesuai penugasan menyusul setelah akun dokter dihubungkan ke tabel `dokter`.
- Detail pelayanan (tanda vital, SOAP, resep, lab, pembayaran) masih disimpan di browser sampai API-nya dibuat.
- Booking portal belum memiliki pembatasan jumlah permintaan (rate limit). Wajib ditambahkan sebelum dipakai di internet.

## 2026-11-22

### D-012 Frontend pindah ke Angular
- Standar kantor memakai Angular, jadi seluruh frontend React di `frontend/` ditulis ulang ke Angular di `frontend-angular/`: portal pasien, cek antrean, layar ruang tunggu, login, dan 9 halaman petugas.
- Memakai Angular 21, bukan 22, karena Angular 22 butuh Node.js 24.15 ke atas sedangkan mesin pengembangan memakai 24.11. Naik versi cukup dengan `ng update` setelah Node.js diperbarui.
- Tampilan tetap Tailwind 4 + DaisyUI 5 dengan tema yang sama. Ikon memakai `lucide-angular`, kode QR memakai paket `qrcode`.
- State memakai signal Angular. Token login tetap di `sessionStorage` dan ditempelkan lewat HTTP interceptor.
- Beranda sekarang untuk jaringan cabang (Klinik Utama, Klinik Pratama, Apotek). Data cabang sementara ditulis di `src/app/data/cabang.ts` dan baru Klinik Utama yang tersambung ke API.

### D-013 Pesan obat online di apotek
- Apotek adalah unit usaha terpisah dari farmasi klinik: punya tabel obat sendiri (`obat_apotek`), pesanan (`pesanan_apotek`, `_item`, `_riwayat`), dan peran baru `Apotek`. Cabang apotek di database berkode `APOTEK01`.
- Pembeli memilih **ambil sendiri** (gratis, bayar di apotek) atau **diantar ojol**. Ongkir dihitung di server meniru tarif ojol: Rp10.000 untuk 4 km pertama, lalu Rp2.500 per km, dibulatkan ke Rp500. Jarak diambil dari daftar kecamatan di `appsettings.json` bagian `Apotek:Ongkir`. Ongkir masuk ke total tagihan pembeli.
- Belum tersambung ke API ojol. Petugas memesan kurir lewat aplikasi ojol secara manual. Kalau nanti tersambung, cukup ganti `ApotekService.HitungOngkir`.
- Obat keras wajib unggah foto resep (JPG/PNG/PDF, maks 5 MB, isi file ikut dicek). Pesanan masuk dengan status `MENUNGGU_RESEP` sampai apoteker memeriksa. Penolakan wajib disertai alasan.
- File resep disimpan di `App_Data/resep` (di luar wwwroot, masuk `.gitignore`) dengan nama acak, dan hanya bisa dibuka petugas apotek lewat endpoint yang butuh login.
- Stok langsung dikurangi saat pesanan dibuat (dicek di database dalam satu perintah supaya aman saat pesanan bersamaan), dan dikembalikan saat pesanan ditolak atau dibatalkan.
- Lacak pesanan wajib kode pesanan + nomor HP. Nomor HP tidak ditaruh di URL.
- Pembayaran online (payment gateway) belum ada: tunai atau QRIS saat ambil, tunai ke kurir, atau QRIS dikirim apoteker lewat WhatsApp.
- Harga, stok, alamat apotek, dan daftar kecamatan masih CONTOH. Ganti dengan data asli dari klien.
- Endpoint pesan belum punya rate limit. Wajib ditambahkan sebelum dipakai di internet.

### D-014 React dihapus total
- Folder `frontend/` (React + Vite) dihapus permanen. Mulai sekarang frontend hanya `frontend-angular/` (Angular 21).
- Catatan: Angular CLI memakai Vite/esbuild di dalam dev server-nya, dan unit test bawaan Angular memakai Vitest. Itu bagian dari Angular, bukan sisa React, jadi tidak perlu dihapus.
- PDF lama yang membahas React (`Laporan_File_Proyek_SimFaskes_19-11-2026.pdf`, `Modul_Fundamental_Fullstack_19-11-2026.pdf`) dibuat ulang versi Angular dengan tanggal 22-11-2026. Versi 19-11 disimpan sebagai arsip.

### D-015 Sementara pembeli memesan ojol sendiri
- Permintaan: untuk pesanan yang diantar, **pembeli memesan ojol sendiri** (GoSend/GrabExpress) untuk menjemput obat di apotek. Ini menggantikan cara di D-013 yang menagihkan ongkir lewat apotek.
- Apotek tidak menagih ongkir dan tidak meminta alamat atau kecamatan. Kolom `Ongkir` selalu 0, dan ongkir dibayar pembeli langsung di aplikasi ojol.
- Pesanan yang dijemput ojol **wajib dibayar QRIS** sebelum obat diserahkan, karena kurir ojol tidak menerima uang obat. Ditolak di server jika memilih tunai.
- Alur status: `DIPROSES` -> `SIAP_DIAMBIL` (tampil "Siap dijemput ojol") -> `SELESAI` (tampil "Diserahkan ke kurir"). Status `DIKIRIM` tidak dipakai lagi untuk pesanan baru, tetapi pesanan lama berstatus `DIKIRIM` masih bisa diselesaikan.
- Petugas hanya menyerahkan obat ke kurir yang menyebutkan kode pesanan.
- Rumus ongkir (`ApotekService.HitungOngkir`, `Apotek:Ongkir`, dan `GET /api/apotek/ongkir`) **disimpan tetapi belum dipakai**, untuk saat apotek nanti memesankan kurir sendiri.

### D-016 Hero halaman klinik: tur 3D alur pelayanan dengan data antrean asli
- **Ralat:** tur ini dipasang di halaman tiap klinik (`/cabang/klinik-utama`, `/cabang/klinik-pratama`), bukan di beranda jaringan. Beranda utama kembali ke hero teks semula.
- Satu pasien contoh (pemandu) berbaju oranye dengan label "Pasien contoh" selalu berjalan ke ruangan sesuai bar langkah, seperti di video referensi. Pasien sungguhan tampil di sekitarnya.
- Hero halaman klinik menjadi scene 3D layar penuh (Three.js) dengan kamera tur 6 langkah: ikhtisar, pendaftaran, triage, dokter, laboratorium, kasir & farmasi. Gaya mengikuti video referensi dari pengguna, tetapi teks, merek, dan model milik SimFaskes sendiri.
- Setiap pasien yang sedang berada di klinik hari ini menjadi satu karakter tanpa nama, dan berjalan ke ruangan berikutnya saat statusnya berubah. Datanya dari `GET /api/antrean/peta?fasilitas=`, yang hanya berisi kunci acak, status, dan poli (tanpa nomor tiket, nama, atau data medis).
- Pengunjung yang mengetik nomor tiketnya sendiri (`?tiket=`) mendapat penanda `milik`, sehingga karakternya disorot dan kamera menuju ruangannya. Nomor tiket orang lain tidak pernah dikirim.
- Saat klinik sepi atau server tidak terjangkau, tampil mode contoh dengan label jelas, dan teks kartu tidak menampilkan angka contoh sebagai data asli.
- Tiga tingkat tampilan: 3D penuh, 3D ringan (HP), dan denah 2D (HP lemah, hemat data, tanpa WebGL, atau kurangi gerakan). Denah 2D tampil lebih dulu dan 3D menyusul, jadi tidak ada layar loading. Animasi berhenti saat hero tidak terlihat atau tab disembunyikan.
- Model 3D sementara dibuat dari bentuk dasar di kode. Model asli cukup ditaruh di `frontend-angular/public/3d/` sesuai `docs/MODEL_3D.md`.

### D-017 Model ruangan klinik dibuat dengan script Blender
- `aset-3d/buat_klinik.py` menyusun lantai, dinding, perabot, dan petugas di Blender 5.3 (mode latar belakang), lalu mengekspor `frontend-angular/public/3d/klinik.glb` dan menyimpan `aset-3d/klinik.blend`.
- Ukuran dan posisi diambil dari denah yang sama dengan `src/app/data/alur.ts`, jadi model selalu pas dengan posisi pasien di website.
- File dikompres meshopt (`@gltf-transform/cli`), dari 1,6 MB menjadi ±290 KB, dan data UV dibuang karena tidak memakai tekstur.
- Saat `klinik.glb` dimuat, seluruh bangunan bawaan dari kode disembunyikan. Lantai `ruang_*` dari model dipakai untuk klik dan sorot ruangan.
- Karakter pasien bergerak (`orang.glb`) belum dibuat. Saran: aset CC0 atau Mixamo, sesuai `docs/TUTORIAL_MODEL_3D.md`.

### D-018 Data pelayanan klinik pindah ke database, dan halaman owner diperluas
- **Hasil pemeriksaan, resep, lab, dan pembayaran tidak lagi disimpan di browser (localStorage).** Sekarang disimpan di tabel `kunjungan_detail`, `pembayaran`, dan `pembayaran_item`. Master obat dan lab klinik ada di `obat_klinik` dan `pemeriksaan_lab` (migrasi `PelayananKeDatabase`).
- **Harga dihitung di server** (`PelayananService.BayarAsync`), dari tarif poli dan master obat atau lab. Harga yang dikirim browser diabaikan. Pasien BPJS membayar Rp0, dan nilai layanannya dicatat sebagai tagihan ke BPJS. Satu kunjungan hanya bisa dibayar satu kali.
- **Stok obat klinik berkurang saat farmasi menyerahkan obat** (`POST /api/pelayanan/{id}/serahkan-obat`). Pengurangan dilakukan sekaligus dengan syarat `Stok >= jumlah`, jadi stok tidak bisa minus walaupun dua petugas menekan tombol bersamaan.
- **Hak akses:**
  - Detail medis hanya untuk Perawat, Dokter, Laboratorium, Kasir, Farmasi, dan KepalaKlinik. **Owner tidak bisa membuka detail medis (403).**
  - Hanya Perawat, Dokter, dan Laboratorium yang boleh mengubah detail.
  - Hanya Kasir yang boleh menerima pembayaran.
- **Halaman owner (`/staff/owner`, `GET /api/owner/ringkasan`)** berisi:
  - Pendapatan klinik yang diambil dari pembayaran di kasir, dirinci per konsultasi, lab, dan obat.
  - Nilai BPJS dan metode bayar.
  - Perbandingan dengan periode sebelumnya yang sama panjang.
  - Rata-rata waktu tunggu dan waktu layanan.
  - Peta jam sibuk per hari dan jam.
  - Peringatan otomatis: stok menipis atau habis, obat kedaluwarsa dalam 3 bulan, antrean ≥10 orang, dan resep menunggu lebih dari 30 menit.
- **Ekspor Excel (`GET /api/owner/ekspor`)** berisi 4 sheet: ringkasan, harian, pembayaran klinik, dan pesanan apotek. Isinya hanya angka, tanpa nama atau nomor HP pasien.
- **Menu "Layar ruang tunggu" disembunyikan untuk owner.** Layar itu untuk TV di klinik, bukan alat pantau. Layar bisa dibuka per cabang dengan `/layar?cabang=`.
- **Belum ada:** performa per dokter, pelacakan klaim BPJS, dan laporan PDF. Ketiganya menunggu keputusan Pak Dede.

### D-019 Bergabung dengan ERP Klinik Multi-Cabang (cloud + server lokal per outlet)
- **Arahan pembimbing:** ERP `juraganjengkol99/ERPKLINIKV1` menjadi kode dasar. Owner memakai server **cloud** (VPS), setiap klinik dan apotek memakai **server lokal** sendiri.
- **Cloud:** dipakai apa adanya dari repo ERP (backend Node `sync-hub.mjs` di port 5180 dengan MySQL `erpklinik_cloud`, panel Angular di port 4280). Repo ERP sengaja tidak dimasukkan ke repo SimFaskes; nanti dibuat repo terpisah.
- **Server lokal:** memakai SimFaskes dalam **mode outlet** (`Outlet:Kode`): Klinik Utama 5181 (`erp_klinikutama`), Klinik Pratama 5182 (`erp_klinikpratama`), Apotek 5183 (`erp_apotek`). Kodenya satu, dijalankan tiga kali dengan pengaturan berbeda; setiap server menyajikan web-nya sendiri. Tanpa `Outlet:Kode`, SimFaskes berjalan seperti dulu (mode gabungan, port 5052).
- **Sinkronisasi:** memakai protokol ERP. Pendaftaran, pembayaran kasir, dan penjualan apotek masuk ke tabel `sinkron_antrean` (outbox, tanpa nama pasien), lalu dikirim berkala ke `/api/sync/status` dan `/api/sync/push`. Saat cloud tidak bisa dihubungi, transaksi menunggu dan dikirim begitu tersambung lagi. Tombol "Putus internet" di menu Sinkronisasi untuk demo.
- **Pembagian:** semua yang dilihat pasien dan petugas memakai SimFaskes (landing, halaman klinik/apotek, halaman petugas dengan tampilan aslinya + menu Sinkronisasi). Sistem ERP dari repo untuk owner/manajemen.
- **Portal pusat (port 4200, `Outlet:Portal`):** menyajikan landing utama dan meneruskan setiap permintaan `/api` ke server outlet pemilik datanya berdasarkan `?fasilitas=` (`Outlet/PortalPusat.cs`). Tidak memakai database. Landing (utama, klinik, apotek) hanya untuk pasien. Halaman masuk di portal tampil seperti semula dan khusus owner/manajemen dengan akun ERP; owner tidak bisa membuka server lokal dan hanya menerima laporan kiriman outlet. Petugas masuk di server lokal cabangnya.
- **Modul ERP dipindah ke aplikasi SimFaskes** (folder `frontend-angular/src/app/erp/`, disalin dari ERPKLINIKV1 `servercloud/frontend`): Dashboard, Manajemen Outlet, HR, Keuangan, Akunting, Purchasing, Inventory, GA, Marketing, Integrasi, Laporan Konsolidasi, Pengaturan Sistem. Isi dan aturan setiap halaman tetap milik ERP dan datanya dari server ERP (port 5180); kerangka (menu samping, halaman masuk, pesan, konfirmasi) dan warna memakai tampilan SimFaskes (`erp/manajemen-layout.ts`, `erp/erp.css`). Kelas CSS ERP yang bentrok dengan DaisyUI diberi awalan `e-`. Panel ERP asli (port 4280) tidak dipakai lagi.
- Modul ERP memakai zone.js, jadi aplikasi kini memakai `provideZoneChangeDetection`; scene 3D dijalankan di luar zone supaya tetap ringan.
- **Belum:** cloud belum mengirim data master ke outlet (`/api/sync/pull`), akun ERP belum dipakai untuk login petugas outlet, Id unik global, BPJS/SATUSEHAT, rawat inap.
- Cara menjalankan: `jalankan-erp.ps1`.
