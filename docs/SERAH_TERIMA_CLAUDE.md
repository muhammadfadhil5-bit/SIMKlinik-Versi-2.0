# Serah Terima Proyek SimFaskes untuk Claude (sesi baru)

> **Usang sejak 2 Des 2026.** Baca dulu `docs/SERAH_TERIMA_AI.md` (versi terbaru untuk Claude/Codex). File ini disimpan untuk detail lama.

Dokumen ini berisi semua konteks yang dibutuhkan untuk melanjutkan proyek. Baca sampai habis sebelum mengubah apa pun.
Keadaan per **28 November 2026 dini hari** (pembaruan dari versi 27 Nov siang). File ini **tidak berisi password atau kunci**.

> Ringkasan cepat: penggabungan ERP + SimFaskes sudah berjalan. Pada sesi 27 Nov malam ditambahkan sinkronisasi dua arah,
> fitur pendaftaran tambahan, IGD, rawat inap, stok farmasi, rekam medis, kasir apotek, dan buku narkotika.
> Status fitur terbaru: **39 sudah, 3 sebagian, 0 belum** dari 42 fitur (lihat bagian 8 dan PDF status).
> **Semua pekerjaan belum di-commit** (repo SimFaskes dan repo ERP). Minta izin pengguna sebelum commit.

---

## 1. Tentang pengguna dan cara bekerja

- **Pengguna:** Muhammad Fadhil Alhakim, mahasiswa **magang**, baru belajar .NET dan Angular. Bekerja di Windows dengan **Laragon** (MariaDB). Menulis bahasa Indonesia santai ("gua/lu"); **balas dengan bahasa Indonesia santai juga**.
- **Pembimbing lapangan:** Pak Dede. Ada juga dosen pembimbing (dospem) dari kampus.
- **Klien:** klinik sungguhan (Klinik Utama, Klinik Pratama, Apotek dalam satu manajemen).
- **Prioritas saat ini:** menyelesaikan sistem (delivery). Materi belajar terpisah di `docs/Bahan_Belajar/`.
- **Aturan kerja yang diminta pengguna:**
  - **Jangan langsung eksekusi kalau pengguna hanya bertanya.** Jawab dulu, tawarkan, tunggu persetujuan.
  - Bila permintaan ambigu, **tanyakan dengan pilihan yang jelas**, jangan menebak.
  - **Commit/push hanya jika diminta.**
  - **Jangan menulis password akun test di chat atau dokumen.** Tunjukkan letaknya saja (bagian 10).
  - **Jangan mematikan/menyalakan ulang server pengguna tanpa izin** (izin berlaku per kejadian, minta lagi tiap kali).
  - Jelaskan dengan bahasa sederhana; pengguna perlu bisa menjelaskan ulang ke pembimbing.
- **Izin baru (27 Nov):** pengguna **boleh mengubah kode ERP** (`C:\laragon\www\ERPKLINIKV1`) untuk penyesuaian integrasi. Cloud tetap Node.js, repo ERP tetap terpisah.
- **Jadwal:** demo ke dospem Jumat 27 Nov (sudah), ke **pihak klinik Sabtu 28 Nov 2026**. Panduan: `docs/Panduan_Presentasi_Dospem_dan_Klinik_27-28-11-2026.pdf` (bab 4A = versi ERP).

---

## 2. Repositori

| Repo | Isi | Lokasi lokal |
|---|---|---|
| `muhammadfadhil5-bit/SimFaskes` (private) | Kode SimFaskes | `C:\laragon\www\SimFaskes` |
| `juraganjengkol99/ERPKLINIKV1` (publik, milik pembimbing) | Sistem ERP | `C:\laragon\www\ERPKLINIKV1` (**jangan dimasukkan ke repo SimFaskes**) |

- Repo SimFaskes di GitHub baru berisi **1 commit** (`5d7bf43`, sebelum penggabungan ERP). **Semua pekerjaan sesudahnya belum di-commit** (±90 file, termasuk 5 migrasi baru).
- Di repo ERP yang diubah: `servercloud/backend/src/routes/integrations_settings.mjs`, `src/store/repository.mjs` (+ `package.json`/`node_modules/mysql2` dari sesi sebelumnya, dan `Data/cloud_state.json` yang berubah sendiri saat server jalan).
- Rahasia tidak masuk git: `backend/SimFaskes.Api/appsettings.Development.json` (contoh: `appsettings.Development.example.json`).

---

## 3. Arsitektur yang disepakati

| Server | Jumlah | Teknologi | Dipakai oleh | Isi |
|---|---|---|---|---|
| **Cloud (pusat/VPS)** | 1 | **Node.js** dari ERP: `servercloud/backend/sync-hub.mjs` + `src/` | Owner & manajemen | HR, keuangan, akunting, purchasing, inventory pusat, GA, marketing, integrasi, laporan, pengaturan. DB MySQL `erpklinik_cloud` + berkas `Data/cloud_state.json` (sumber utama state) |
| **Lokal (per cabang)** | 1 per outlet | **.NET (C#)**: SimFaskes **mode outlet** | Petugas cabang | Pendaftaran, antrean, perawat, dokter, lab, kasir, farmasi, IGD, rawat inap, apotek |

- Cloud **sengaja Node.js** (keputusan Pak Dede). Jangan usulkan pindah ke .NET. `Program.cs` di folder cloud adalah versi lama, tidak dipakai.
- Server lokal bawaan ERP (`serverlocal/*`) **tidak dipakai**; digantikan SimFaskes.
- Tampilan & alur memakai SimFaskes; modul manajemen ERP dipindah ke Angular SimFaskes (`frontend-angular/src/app/erp/`).
- Landing hanya untuk pasien (portal 4200). **Server lokal hanya untuk petugas:** membuka `/` atau `/cabang/...` di 5181–5183 langsung diarahkan ke `/staff/login` (guard `landingHanyaDiPortal` di `app.routes.ts`).

**Alamat saat demo (satu laptop):**

| Untuk | Alamat |
|---|---|
| Pasien (landing, klinik, apotek online) | `http://localhost:4200` |
| Owner/manajemen (akun ERP) | `http://localhost:4200` → Masuk → `/dashboard/ringkasan-seluruh-outlet` |
| Petugas Klinik Utama (ada IGD & rawat inap) | `http://localhost:5181/staff/login` (DB `erp_klinikutama`) |
| Petugas Klinik Pratama | `http://localhost:5182/staff/login` (DB `erp_klinikpratama`) |
| Petugas Apotek | `http://localhost:5183/staff/login` (DB `erp_apotek`) |
| API cloud ERP | `http://localhost:5180/api` |

---

## 4. Sinkronisasi (dua arah, sudah jalan)

### Lokal → cloud (`Outlet/SinkronCloudService.cs`, outbox `sinkron_antrean`)
- Setiap transaksi dicatat ke outbox lalu dikirim berkala ke `POST /api/sync/push` (+ `POST /api/sync/status` sebagai detak). Saat offline menumpuk, dikirim begitu tersambung.
- Kolom terstruktur yang ikut dikirim: `payer` (penjamin), `poli`, `doctorName`, `channel` (Loket/Online/IGD/Kasir), `visitDate` (tanggal kunjungan), `amountMillions`.
- Jenis kiriman (`entityType`): `Pendaftaran`, `Pembatalan` (batal/tidak datang), `Pembayaran Rawat Jalan`, `Kunjungan` (IGD), `Pembayaran IGD`, `Rawat Inap` (admisi), `Visite Dokter`, `Pembayaran Rawat Inap`, `Penjualan` (apotek online & kasir).
- Error apa pun di layanan sinkron **hanya dicatat**, tidak mematikan server (dulu bisa mematikan seluruh server lokal).

### Penerima di cloud (`ERPKLINIKV1/servercloud/backend/src/routes/integrations_settings.mjs`)
- Kunjungan disimpan **per tanggal kunjungan** di `outlet.visitsByDate[tgl] = { visits, payer }`; `todayVisits`/`payerVisits` = salinan tanggal hari ini. Booking hari lain tidak menambah angka hari ini.
- `Pembatalan` mengurangi kunjungan & bauran penjamin pada tanggal kunjungannya.
- **Anti kiriman ganda:** id kiriman yang sudah diproses disimpan di `state.processedSyncIds` (maks 5000).
- **Honor dokter** dicocokkan per nama dokter (`findOrCreateDoctorFee`); dokter baru dibuat dengan status "Menunggu Verifikasi". Kiriman dengan `doctorName: null` = tanpa dokter, honor tidak dicatat.
- Laporan owner (`/api/reports/executive`) memakai **bauran penjamin asli**; angka 58/31/11 hanya cadangan bila belum ada data.
- **Tanggal pusat memakai WIB** (`repository.todayDate()` / `nowIsoMinute()` lewat `Intl` zona `Asia/Jakarta`, bisa diganti `ERP_TIMEZONE`).

### Cloud → lokal (`Outlet/SinkronMasterService.cs`, "Cara A" polling)
- Server lokal bertanya ke `GET /api/sync/pull?outletId=&outletName=` setiap `Outlet:JedaTarikDetik` (default 15 dtk). Diproses ulang hanya bila `masterVersion` berubah (atau sekali saat server menyala).
- **Akun petugas dari HR:** user ERP yang bertugas di outlet itu dibuat di lokal (username = email). Peran dipetakan (Dokter, Perawat, Pendaftaran, Kasir, Laboratorium, Apoteker→Farmasi/Apotek, Kepala, Admin Outlet→SuperAdmin; owner/manajemen pusat tidak dibuat). Status nonaktif/dihapus di cloud → nonaktif di lokal.
- **Password awal** akun dari HR diambil dari konfigurasi `Outlet:PasswordAwalAkunCloud` (default di `Outlet/Outlet.cs`, sama dengan default ERP). Akun itu **wajib ganti password** (min. 8 karakter) di `/staff/ganti-password`; sebelum ganti, server menolak semua API selain `/api/auth/*` (middleware di `Program.cs`, klaim `wajib_ganti_password`).
- **Tarif:** poli bisa ditautkan ke kode tarif pusat (`Poli.KodeTarifErp`, pilihan di Master Poli). Harga poli lalu mengikuti Master Tarif ERP.
- **Belum:** transfer stok pusat→cabang (obat cabang belum memakai kode KFA), promo, WebSocket "kabar versi baru" (Cara B).
- Halaman `/staff/sinkron` menampilkan dua arah + tombol "Tarik data pusat".

---

## 5. Fitur yang ditambahkan sesi 27 Nov malam (semua sudah diuji)

### Pendaftaran (fitur tambahan, **semua opsional, tidak menghalangi alur lama**)
- Data tambahan pasien: jenis kelamin, alamat, no. kartu BPJS, kontak keluarga, nomor IHS.
- Periksa NIK (hanya peringatan; jenis kelamin otomatis dari NIK), cari IHS, cek kepesertaan BPJS, buat SEP (Klinik Utama), rujukan masuk.
- BPJS & SATUSEHAT **masih simulasi** (`Controllers/SimulasiController.cs`, aturan tetap: no. kartu berakhiran 0 = tidak aktif). Pengguna memutuskan **tidak memperluas** simulasi sampai ada kredensial resmi.

### Rekam medis
- Riwayat berobat per pasien (rawat jalan, IGD, rawat inap, consent): `GET /api/rekam-medis/pasien/{id}`, komponen `shared/rekam-medis.ts`.
- Resume medis rawat jalan (diisi dokter di halaman Pemeriksaan, disimpan di detail JSON kunci `resume`), cetak di `/staff/cetak/resume/:id`.
- Informed consent (setuju/menolak) untuk RJ/IGD/RI, tabel `informed_consent`.

### Stok farmasi klinik (menu **Stok Farmasi**, peran Farmasi/KepalaKlinik/SuperAdmin)
- Stok opname, penerimaan barang, kartu stok (`mutasi_stok`). Penyerahan obat resep otomatis mencatat mutasi `KELUAR_RESEP`.

### IGD (menu **IGD**, hanya cabang ber-rawat-inap = Klinik Utama)
- Daftar cepat (pasien harus sudah terdaftar) → triase MERAH/KUNING/HIJAU/HITAM + tanda vital → penanganan dokter → disposisi (pulang/rawat inap/rujuk/meninggal) → bayar di kasir. Tarif tetap `TarifLanjutan.Igd`.
- Tabel sendiri `kunjungan_igd` (sengaja tidak memakai tabel kunjungan rawat jalan supaya halaman lama tidak berubah).

### Rawat inap (menu **Rawat Inap**, Klinik Utama)
- 5 kamar contoh / 14 bed (seeder `MasterPelayananSeeder.SeedKamarAsync`), admisi (dari IGD/poli/rujukan), CPPT, visite dokter (masuk tagihan, `TarifLanjutan.Visite`), pindah kamar, pulang (biaya kamar × hari + visite), pelunasan kasir. Logika di `Services/RawatInapService.cs` + `Controllers/RawatInapController.cs`.

### Apotek
- **Kasir Apotek** (menu baru): keranjang, tunai (kembalian) / QRIS / debit, struk `/staff/cetak/struk/:id`, riwayat transaksi per tanggal. Obat keras/narkotika/psikotropika wajib data resep; narkotika/psikotropika wajib alamat pasien.
- **Narkotika & Psikotropika** (menu baru): kategori baru `NARKOTIKA`/`PSIKOTROPIKA` (tidak dijual online), buku register `register_narkotika` (saldo awal, penerimaan PBF, pengeluaran dengan resep, penyesuaian), cek stok vs saldo, rekap bulanan SIPNAP. Ubah stok lewat halaman stok apotek lama juga tercatat sebagai penyesuaian.
- Obat contoh: Kodein 10 mg, Diazepam 5 mg, Alprazolam 0,5 mg.

### Tampilan
- Halaman login petugas jadi satu kartu (logo klinik, judul "Sistem ERP {nama outlet}", Lupa sandi / Hubungi admin klinik membuka panel kontak dari `data/cabang.ts` — **nomor telepon masih contoh**).

### Bug yang sudah diperbaiki (jangan diulang)
- Pengecekan akses menu di `staff-layout.ts` dulu memakai awalan URL (`/staff/kasir-apotek` terbaca menu `kasir`) → kini mencocokkan segmen utuh.
- Halaman cetak (struk, resume) **jangan dibuka di tab baru**: token login ada di `sessionStorage` per tab, tab baru tidak punya token (401).

---

## 6. Teknologi dan cara menjalankan

- Backend: ASP.NET Core **.NET 10**, EF Core 9 + Pomelo, MariaDB (Laragon), Identity + JWT, 10 peran (`Auth/Roles.cs`).
- Frontend: **Angular 21** (standalone, signals), Tailwind 4 + DaisyUI 5, lucide-angular, Three.js. Memakai **zone.js** sejak modul ERP masuk.
- Cloud ERP: Node.js 24 (`node sync-hub.mjs`), paket `mysql2`.
- **Menjalankan semua:** dari `C:\laragon\www\SimFaskes`: `powershell -ExecutionPolicy Bypass -File .\jalankan-erp.ps1` (build + 5 jendela server). `-TanpaBuild` untuk cepat. Syarat: Laragon menyala, port 4200 & 5180–5183 kosong.
  - ⚠️ **Claude: jalankan skrip ini di tab Terminal pengguna** (tool `run_in_terminal`), **bukan** lewat Bash/PowerShell internal. Server yang dinyalakan dari shell internal ikut mati saat proses latar internal dihentikan (sudah dua kali terjadi).
- Perubahan frontend cukup `npx ng build --configuration development` (server menyajikan `frontend-angular/dist/...` langsung, tanpa restart).
- **Migrasi:** `dotnet ef migrations add Nama --configuration Release`. Server mode outlet menjalankan `MigrateAsync` otomatis saat menyala. Migrasi terbaru (urut): `AntreanSinkronOutlet`, `SinkronDataTerstruktur`, `AkunCloudTarifPendaftaran`, `LayananLanjutanIgdRawatInap`, `ApotekKasirRegisterNarkotika`. Mode gabungan (5052) **tidak** migrasi otomatis → `dotnet ef database update`.

### Cara menguji tanpa mengganggu server pengguna (dipakai di sesi ini)
- Salin `servercloud/backend` (kode + `node_modules` + `Data/cloud_state.json`) ke folder sementara, jalankan dengan `PORT=5190`, `DB_NAME=erpklinik_cloud_uji`.
- Build API ke folder sementara (`dotnet build -c Release -o <folder>`), jalankan dengan env `Outlet__*` + DB uji (`erp_uji_klinikutama` / `erp_uji_apotek`) di port 5191/5193, `Outlet__CloudUrl=http://localhost:5190/api`.
- Uji lewat API (PowerShell `Invoke-RestMethod`). Sesudahnya matikan **berdasarkan port**, hapus DB uji.
- Jebakan PowerShell 5.1: nama fungsi `H` = alias `Get-History`; hasil array JSON simpan dulu ke variabel sebelum di-pipe; status kunjungan memakai huruf besar (`CANCELLED`, `BILLING`).

---

## 7. File penting (baru/berubah sesi ini)

**Backend (`backend/SimFaskes.Api/`)**
- `Outlet/`: `Outlet.cs` (opsi: `JedaTarikDetik`, `PasswordAwalAkunCloud`), `SinkronAntrean.cs` (kolom terstruktur, `DataKiriman`), `SinkronCloudService.cs`, `SinkronMasterService.cs` (baru), `PortalPusat.cs`.
- `Controllers/`: `AuthController.cs` (ganti password, `WajibGantiPassword`), `OutletController.cs` (`/sinkron/tarik`, `/sinkron/tarif-cloud`), `PoliController.cs` (`KodeTarifErp`), `PasienController.cs` (data tambahan), `KunjunganController.cs` (rujukan, SEP), `SimulasiController.cs`, `FarmasiStokController.cs`, `RekamMedisController.cs`, `IgdController.cs`, `RawatInapController.cs`, `ApotekKasirController.cs`, `ApotekController.cs` (katalog tanpa narkotika).
- `Data/LayananLanjutan.cs` (MutasiStok, InformedConsent, KunjunganIgd, Kamar, RawatInap, CatatanInap, TarifLanjutan), `Data/Apotek.cs` (kategori terkendali, PenjualanApotek, RegisterNarkotika), `AppUser.cs` (`ErpUserId`, `WajibGantiPassword`).
- `Services/RawatInapService.cs`, `PelayananService.cs` (mutasi stok saat serah obat), `KunjunganService.cs` (kiriman Pembatalan).

**Frontend (`frontend-angular/src/app/`)**
- `core/layanan.ts` (tipe IGD/RI/stok/rekam medis), `core/auth.ts` (menu baru, `tujuanSetelahMasuk`, `HALAMAN_GANTI_PASSWORD`).
- `pages/staff/`: `igd.ts`, `rawat-inap.ts`, `stok-farmasi.ts`, `kasir-apotek.ts`, `narkotika.ts`, `cetak-resume.ts`, `cetak-struk.ts`, `ganti-password.ts`, `login.ts`, `pendaftaran.*`, `pemeriksaan.*`, `master-poli.ts`, `sinkron.ts`, `staff-layout.ts`.
- `shared/rekam-medis.ts` (RiwayatBerobat, FormInformedConsent).

**Dokumen**
- `docs/Status_Penggabungan_ERP_dan_SimFaskes_27-11-2026_malam.pdf` = **status terbaru** (39/3/0). Versi tanpa `_malam` sudah usang (tidak bisa ditimpa karena sedang terbuka) — boleh dihapus/ditimpa.
- Sumber PDF status: `docs/sumber/Status_Penggabungan_ERP_dan_SimFaskes.html`. Cara cetak ulang: Edge headless `msedge --headless=new --no-pdf-header-footer --user-data-dir=<folder baru> --print-to-pdf=<file.pdf> file:///<html>` (pakai `--user-data-dir` baru tiap kali; reportlab **tidak terpasang** di laptop ini). Cek hasil: `docs/sumber/render-pdf.ps1 -Pdf <pdf> -OutDir <folder>` (render PNG lewat Windows.Data.Pdf).
- `docs/Perbandingan_Fitur_ERP_dan_SimFaskes_27-11-2026.pdf` (perbandingan awal), `DECISIONS.md` (D-001..D-019; keputusan sesi ini **belum** dicatat di sana).

---

## 8. Status fitur & yang belum

**Status (dari PDF status):** 39 sudah, 3 sebagian, 0 belum. Yang **sebagian**: BPJS (simulasi), SATUSEHAT (simulasi), data pusat → cabang (transfer stok belum).

**Pekerjaan lanjutan yang disarankan:**
1. Transfer stok pusat → cabang (perlu kode KFA di master obat cabang).
2. Laporan SIPNAP dikirim otomatis ke pusat (sekarang dicetak dari outlet).
3. Stok opname apotek dengan kartu stok (farmasi klinik sudah).
4. Kasir apotek lanjut: retur, diskon/promo pusat, tutup kasir per shift.
5. Bridging resmi BPJS & SATUSEHAT (butuh kredensial klinik).
6. IGD & rawat inap tahap lanjut: resep/obat rawat inap, tindakan & lab masuk tagihan, biaya kamar dibagi saat pindah kamar, tarif IGD/visite/kamar dari Master Tarif pusat.
7. Format formulir (triase, CPPT, resume, consent) disesuaikan dokumen klinik; kolom wajib pendaftaran menunggu keputusan klinik.
8. Catat keputusan sesi ini di `DECISIONS.md` (password awal akun HR, polling Cara A, IGD/RI tabel terpisah, narkotika tidak dijual online).
9. Ganti nomor telepon contoh di `data/cabang.ts`; build production sebelum dipakai klinik (daftar akun test hanya muncul di build development).

**Pertanyaan untuk klinik (Sabtu):** panduan presentasi bab 5 (urutan kasir vs farmasi, alur BPJS, kolom wajib pasien, format RM, nomor antrean, tarif/obat/lab asli, format hasil lab).

---

## 9. Data demo yang berubah karena pengujian

- Klinik Utama: A-004 (BPJS) sudah dibayar saat uji; A-013 dibatalkan; **A-014 "Uji sinkron 2" masih di antrean** (boleh dibatalkan); satu kunjungan demo diberi resep uji & obat sudah diserahkan.
- Apotek: 2 transaksi kasir dari pengguna (TRX-261127-0001, -0002).
- Cloud: honor dokter "dr. Bagas Pratama" dan "dr. Dokter Umum" tercatat dari uji.

---

## 10. Akun (tanpa password)

- **Petugas server lokal:** `pendaftaran`, `perawat`, `dokter`, `lab`, `kasir`, `farmasi`, `kepalaklinik`, `superadmin` (Klinik Utama & Pratama); `apotek`, `superadmin` (Apotek). Password sama, ada di `backend/SimFaskes.Api/appsettings.Development.json` → `Seed:DefaultPassword` (tidak di git). **Jangan ditulis di chat.**
- **Akun dari HR cloud** (muncul otomatis di server lokal): `andi@klinik.id` (Dokter, Klinik Utama), `budi@klinik.id` (Kasir, nonaktif), `rina@klinik.id` (Pendaftaran, Klinik Pratama), `sari@klinik.id` (Apotek). Password awal = `Outlet:PasswordAwalAkunCloud`, wajib ganti saat login pertama.
- **Owner/manajemen (ERP):** `owner@klinik.id` (juga `andi@klinik.id`, `sari@klinik.id` di ERP). Password demo bawaan ERP ada di halaman login & kode ERP publik.

---

## 11. Gaya dokumen PDF

Times New Roman, judul biru tua, tabel bergaris abu, kotak catatan krem, bahasa Indonesia baku. Sesi lama memakai reportlab (Python); di laptop ini reportlab tidak ada, jadi dipakai HTML + Edge headless (lihat bagian 7).
