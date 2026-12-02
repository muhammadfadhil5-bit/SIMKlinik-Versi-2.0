# Serah Terima Proyek SimFaskes + Cloud ERP (untuk Claude atau Codex)

Keadaan per **2 Desember 2026 (siang)**. Dokumen ini **menggantikan** `docs/SERAH_TERIMA_CLAUDE.md` (versi 28 Nov). Versi lama tetap
berguna untuk detail sinkronisasi, IGD/rawat inap tahap awal, dan apotek (bagian 4–5 di sana).
File ini **tidak berisi password, token, atau kredensial**. Jangan pernah menambahkannya.

> **Ringkasan cepat**
> - Sistem klinik multi-cabang untuk klien nyata: server lokal per cabang (.NET) + cloud ERP pusat (Node.js) + portal pasien.
> - Sejak 28 Nov ditambahkan banyak fitur (billing lengkap, rujukan/surat, substitusi obat, multi-penjamin, penilaian kepuasan,
>   split payment, struk otomatis, database per cabang, bridging SATUSEHAT, dokumen & editor PO, lab "bayar dulu → periksa → hasil" + periksa ulang).
>   Semua sudah diuji di server terpisah.
> - **Belum ada yang di-commit** sejak commit `5d7bf43`. Repo gabungan `ERPKLINIKV2` di GitHub **tertinggal** (commit `2fe8757`).
> - Pekerjaan terakhir: alur lab rawat jalan bayar dulu + retest (**selesai**, 24/24 uji API + cek tampilan).
>   Yang **belum selesai**: uji tampilan editor PO di browser (bagian 8 no. 1).
> - Saat dokumen ini ditulis, **semua server pengguna mati** (4200, 5180–5183, DB 3310–3313) dan MariaDB Laragon 3306 juga mati.

---

## 0. Cara memakai dokumen ini (untuk AI)

1. Baca bagian 1 (aturan pengguna) dan bagian 2–4 (arsitektur & cara menjalankan) sebelum menyentuh kode.
2. Cek status nyata dulu, jangan percaya dokumen begitu saja: `git status`, port yang menyala, isi folder yang disebut di sini.
3. Uji selalu di server/DB terpisah (bagian 9). **Jangan** mengubah data atau mematikan server milik pengguna tanpa izin.
4. Balas pengguna dengan **bahasa Indonesia santai (gua/lu)**, singkat, jelaskan dengan bahasa sederhana.

---

## 1. Pengguna dan aturan kerja (wajib dipatuhi)

- Pengguna: mahasiswa **magang**, baru belajar .NET/Angular, Windows + **Laragon** (MariaDB). Pembimbing lapangan: Pak Dede.
  Klien: klinik sungguhan (Klinik Utama, Klinik Pratama, Apotek dalam satu manajemen). Prioritas: **delivery cepat**.
- **Kalau pengguna hanya bertanya, jawab saja, jangan eksekusi** ("gua cuma bertanya gak minta lu eksekusi").
- Hal yang ambigu: **tanyakan dulu dengan pilihan jelas**, jangan menebak (pengguna menulis "Jangan menebak, tanyakan dulu").
- Spesifikasi dari pengguna sering berakhir dengan "Jangan ubah bagian lain" dan "Setelah selesai: daftar file diubah + uji ...". Patuhi persis.
- **Commit/push hanya jika diminta.** Jangan commit: `token-sinkron.json`, `satusehat.json`, `Data/cloud_state.json`,
  `AKUN_MANAJEMEN_AWAL.txt`, `appsettings.Development.json`, folder `.erp-db/`, `.erp-run/`.
- **Jangan menulis password/token/secret di chat atau dokumen**, termasuk password seed (`appsettings.Development.json` → `Seed:DefaultPassword`).
  Skrip uji boleh **membaca** dari file itu tanpa mencetaknya.
- **Kredensial Production (mis. SATUSEHAT) tidak boleh dimasukkan oleh AI**; pengguna yang mengisi sendiri ke file lokal.
- **Jangan menyalakan ulang / mematikan server pengguna tanpa izin** (izin per kejadian). Kalau perlu restart, minta pengguna menutup jendela
  server lalu menjalankan `.\jalankan-erp.ps1` sendiri. (Mematikan proses server pengguna lewat `Stop-Process` pernah ditolak sistem.)
- **Jangan menghapus data/berkas tanpa konfirmasi.** Jangan bagikan `docs/Laporan_File_Proyek_SimFaskes_19-11-2026.pdf`.
- Jangan mengirim data pribadi/email pengguna ke layanan luar.
- Halaman cetak dibuka **di tab yang sama** (token login per tab di `sessionStorage`; tab baru = 401).
- Pengguna **boleh mengubah kode ERP** (`C:\laragon\www\ERPKLINIKV1`) untuk integrasi.

---

## 2. Repositori

| Repo | Isi | Lokasi | Catatan |
|---|---|---|---|
| `muhammadfadhil5-bit/SimFaskes` (private) | Server cabang .NET + web Angular (termasuk modul ERP di `frontend-angular/src/app/erp/`) | `C:\laragon\www\SimFaskes` | 1 commit (`5d7bf43`); 226 entri `git status` belum di-commit |
| `juraganjengkol99/ERPKLINIKV1` (milik pembimbing) | Cloud ERP Node.js (`servercloud/backend`) | `C:\laragon\www\ERPKLINIKV1` | 23 entri `git status` belum di-commit; dipakai launcher |
| `juraganjengkol99/ERPKLINIKV2` | Gabungan: `simfaskes/` + `cloud-erp/` | `C:\laragon\www\ERPKLINIKV2` | Di-push 1 Des (`2fe8757`). **Tidak otomatis ikut perubahan** SimFaskes/ERPKLINIKV1 sesudahnya |

`simfaskes/jalankan-erp.ps1` di V2 otomatis memakai `../cloud-erp`. Untuk memperbarui V2: salin perubahan dari kedua repo, lalu commit/push **hanya bila diminta**.

---

## 3. Arsitektur

| Komponen | Teknologi | Port | Database |
|---|---|---|---|
| Cloud ERP / VPS pusat | Node.js 24 (`servercloud/backend/sync-hub.mjs`) | 5180 | MariaDB `erpklinik_cloud` di **3310** + `Data/cloud_state.json` (state utama, dimuat ke memori) |
| Klinik Utama (rawat jalan + IGD + rawat inap) | ASP.NET Core .NET 10, mode outlet `KLINIK01` | 5181 | `erp_klinikutama` di **3311** |
| Klinik Pratama (rawat jalan) | sama, `KLINIK02` | 5182 | `erp_klinikpratama` di **3312** |
| Apotek | sama, `APOTEK01` | 5183 | `erp_apotek` di **3313** |
| Portal pusat (landing pasien + panel owner/manajemen) | .NET mode portal (meneruskan `/api` ke outlet) | 4200 | — |

- Sejak 1 Des **tiap cabang punya server MariaDB sendiri** (folder `.erp-db\<cabang>`, tidak ikut git), dibuat & dinyalakan `jalankan-erp.ps1`
  memakai program MariaDB Laragon. Data lama dari Laragon 3306 dipindah otomatis **sekali** (penanda `.erp-db\<cabang>\.data-lama-dipindah`;
  jumlah baris tiap tabel dicocokkan; DB lama di 3306 dibiarkan sebagai cadangan).
- Cloud sengaja Node.js (keputusan pembimbing). Server lokal bawaan ERP (`serverlocal/*`) tidak dipakai.
- Web Angular disajikan langsung dari `frontend-angular/dist/frontend-angular/browser` (`Outlet__WebRoot`), jadi perubahan web cukup `ng build` tanpa restart.
- Modul ERP di web memanggil cloud lewat `apiBase = 'http://localhost:5180/api'` (tertanam di `erp/core/services/cloud-state.service.ts`).
  Sesi ERP di `localStorage['erpklinik_cloud_session_v2']`.
- Sinkronisasi: lokal → cloud lewat outbox `sinkron_antrean` (`Outlet/SinkronCloudService.cs`, `Kiriman.Catat/CatatData`, diproses cloud di
  `prosesKirimanKhusus` dalam `integrations_settings.mjs`); cloud → lokal lewat polling + WebSocket (`Outlet/SinkronMasterService.cs`). Detail di dokumen lama bagian 4.

---

## 4. Menjalankan

```powershell
cd C:\laragon\www\SimFaskes
.\jalankan-erp.ps1            # build web + API, nyalakan DB per cabang, cloud, 3 cabang, portal
.\jalankan-erp.ps1 -TanpaBuild
```

- Jalankan di **tab Terminal pengguna** (bukan shell latar AI), karena server ikut mati bila proses latar AI dihentikan.
- Jendela yang muncul: 4× "DB ...", "Cloud ERP API :5180", 3× server cabang, "Portal pusat :4200". Matikan dengan menutup jendela (DB paling akhir).
- File lokal (tidak ikut git):
  - `token-sinkron.json`: token sinkron per outlet (dibuat Super Admin di ERP).
  - `satusehat.json`: kredensial SATUSEHAT per cabang (contoh: `satusehat.example.json`, **jangan diisi kredensial asli**).
- Migrasi EF: `dotnet ef migrations add Nama --configuration Release` di `backend/SimFaskes.Api`. Server mode outlet menjalankan migrasi otomatis saat start.
  Migrasi terbaru: `TindakanJasaMedisTagihanLengkap`, `TindakanPoliRujukan`, `SubstitusiObatKasir`, `MultiPenjamin`, `PenilaianKepuasan`, `SplitPayment`, `LabBayarDuluRetest`.

---

## 5. Fitur yang ditambahkan sejak 28 Nov (semua diuji di server terpisah)

| Fitur | Inti | File utama |
|---|---|---|
| Billing IGD & rawat inap lengkap | Tindakan + jasa medis per peran, sensus tengah malam untuk kamar, snapshot tarif dari Tarif Pusat, laporan jasa medis ke Keuangan/HR | `Services/TagihanLayananService.cs`, `Data/TindakanTagihan.cs` |
| Spesialis 3 jenis + dokter | UMUM, GIGI, KIA; dokter KIA; semua dokter aktif; dokter tampil di landing | cloud `spesialis.mjs`, `SinkronMasterService` (`KunciNamaDokter`), `beranda` |
| Tindakan per konteks/poli | Tindakan tidak dobel, difilter per RJ/IGD/RI & poli; harga disembunyikan dari dokter/perawat | `TarifPusatLokal.PetakanPoliAsync`, `Data/Rujukan.cs` (TindakanPoli) |
| Rujukan, surat sakit, surat sehat lewat pendaftaran | Dokter menulis, pendaftaran memanggil pasien & mencetak; diagnosis otomatis dari diagnosis utama | `RujukanController`, `SuratKeteranganController`, `shared/rujukan.ts`, `shared/surat-keterangan.ts` |
| Substitusi obat oleh kasir | Hanya obat setara (zat aktif, kekuatan, bentuk sama), alasan wajib, audit log, dokter bisa lihat, harga ikut pengganti | `Services/ObatSetara.cs`, `Controllers/ResepKasirController.cs`, `pages/staff/resep-kasir.ts` |
| Multi-penjamin per episode | Daftar penjamin pasien, tagihan per penjamin, pindah item ke pribadi (alasan wajib) | `Services/PenjaminService.cs`, `shared/tagihan-layanan.ts`, `shared/pilih-penjamin.ts` |
| Penilaian kepuasan pasien | Undangan per kunjungan (QR), isi di HP/tablet, persentase di landing | `Services/PenilaianService.cs`, `pages/nilai/nilai.ts` |
| Split payment kasir klinik & apotek | Beberapa metode per tagihan, kembalian hanya dari tunai, no. referensi wajib non-tunai, rekap shift per metode, void membatalkan semua baris, tersinkron ke cloud | `Services/PembayaranSplit.cs`, `Controllers/PembayaranController.cs`, `shared/split-bayar.ts` |
| Struk otomatis + cetak ulang | Setelah lunas langsung struk (cetak otomatis sesuai printer cabang), QR penilaian di bawah struk, "Cetak ulang" di daftar transaksi | `pages/staff/cetak-struk-klinik.ts`, `pages/staff/koreksi.ts` |
| Database per cabang | Lihat bagian 3 | `jalankan-erp.ps1`, `README.md` |
| Bridging SATUSEHAT (baca saja) | Token OAuth, tes akses, cari IHS pasien/dokter dari NIK; tab SATUSEHAT di Pengaturan Cabang | `Services/SatuSehatClient.cs`, `Controllers/SatuSehatController.cs`, `pages/staff/pengaturan-cabang.ts` |
| Dokumen cetak/PDF Purchase Order | A4, warna klinik `#00524f`, watermark DRAFT bila belum disetujui, tanda tangan pembuat/penyetuju | cloud `core/pengadaan.mjs` (`dokumenPo`), web `erp/features/purchasing/*` |
| Editor PO bergaya dokumen | Lihat bagian 6 | |
| Lab rawat jalan "bayar dulu → periksa → hasil" + periksa ulang | Pasien umum bayar lab dulu di kasir (bagian "Bayar lab dulu", split payment, struk `LAB`); lab baru bisa isi hasil setelah lunas (dijaga server); BPJS/asuransi langsung diperiksa; lab yang sudah dibayar tidak ditagih lagi di tagihan akhir. Periksa ulang gratis oleh lab/dokter dengan alasan wajib, hasil lama disimpan (`riwayat_hasil_lab`) + audit log. IGD/rawat inap tidak berubah | `Services/PelayananService.cs` (`CekOrderLabAsync`, `BayarLabAsync`, `PeriksaUlangAsync`), `PelayananController` (`lab-tagihan`, `bayar-lab`, `lab/{id}/periksa-ulang`, `lab/riwayat`), `pages/staff/kasir-lab.ts`, `laboratorium.ts`, `pemeriksaan.*` |

Tambahan data: stok tiap obat farmasi Klinik Utama ditambah 1000 (batch baru + kartu stok).

---

### Aturan lab rawat jalan (2 Des)
- Pasien **Umum/Pribadi**: dokter kirim ke lab → pasien bayar lab di kasir ("Bayar lab dulu") → lab baru bisa isi hasil → kembali ke dokter → tagihan akhir tanpa lab.
- **BPJS / Asuransi Swasta**: lab langsung diperiksa (ditanggung). **IGD & rawat inap**: tidak berubah (lab masuk tagihan akhir lewat `LabLayanan`).
- Lunas disimpan di detail kunjungan, kunci server `labLunas` (tidak bisa diubah browser); uang di tabel `pembayaran_lab` + `baris_pembayaran` (Konteks `LAB`).
- Periksa ulang: gratis, alasan wajib, hanya sebelum kunjungan masuk kasir; hasil lama di `riwayat_hasil_lab`, order diberi `periksaUlang` = hitungan.

## 6. Modul Purchasing

**Tarif PPN** tidak lagi tertanam di kode: `generalSettings.ppnPersen` (Pengaturan Sistem → Identitas Grup, default 11). Setiap PO menyimpan
`ppnPersen` sendiri; PO lama diturunkan dari total tersimpan (migrasi `migrasiPengadaan`). Identitas perusahaan juga punya `companyEmail`, `companyWebsite`.
Master supplier punya `address` & `email`.

**Editor dokumen PO** (menggantikan form lama `po-form.component.ts`, yang sudah dihapus):
- Satu komponen untuk edit dan cetak: `erp/features/purchasing/po-dokumen.component.ts` (`[dokumen]` = mode lihat; `[form]+[ref]` = mode edit).
- Editor: `po-editor.component.ts` (Batal / Simpan Draft / Ajukan Approval). Halaman cetak: `cetak-po.component.ts`, rute `/cetak/purchase-order/:poNumber`
  (`?unduh=1` langsung mengunduh PDF). Logika bersama & tipe: `po-dokumen.ts`.
- PDF dibuat dari komponen yang sama (`html2canvas` + `jspdf`, keputusan pengguna); teks PDF berupa gambar. `pdfmake` sudah dihapus.
- Multi item dengan autocomplete master obat (kode KFA/nama), harga default = harga PO terakhir, kalau tidak ada HNA master; obat tidak boleh dobel.
- Ringkasan: Subtotal, Diskon, PPN (bisa diubah per PO), Ongkir, Total. Rumus (sama di web & server): `DPP = subtotal − diskon; PPN = round(DPP × tarif); total = DPP + PPN + ongkir`.
- Status baru **`Draft`** sebelum alur lama. "Ajukan Approval" → `Menunggu Approval Keuangan` (alur lama tidak berubah). Draft tidak muncul di approval/penerimaan/pengiriman.
- Hutang saat GRN = bagian proporsional dari total PO (`nilaiDiterima`), supaya diskon/PPN/ongkir ikut terbagi.
- API cloud baru: `GET /api/purchasing/po-referensi`, `POST /api/purchasing/pos` (dengan `ajukan`), `PUT /api/purchasing/pos/:no` (hanya Draft),
  `GET /api/purchasing/pos/:no/dokumen`, `GET /api/purchasing/ppn`. Body lama tanpa `ajukan` tetap berjalan seperti dulu.

---

## 7. Status sistem vs infografik "Healthcare ERP Platform"

- **Sudah:** dashboard owner, laporan & audit trail, cloud ERP (keuangan/akunting/HR/payroll/PPh 21/absensi/cuti/konsolidasi), sinkronisasi dua arah,
  server lokal offline, Klinik Pratama/Utama/Apotek, multi-penjamin & split billing, pendaftaran, pemeriksaan, substitusi obat, rawat inap ala hotel,
  fee dokter/perawat, farmasi FEFO, PR → PO → approval → GRN, antrean online/booking.
- **Sebagian/simulasi:** SATUSEHAT (baca saja; kredensial ditolak, belum kirim Encounter/Condition), **BPJS PCare/VClaim/Antrean = simulasi**
  (`SimulasiController`, `RujukanController`), asuransi swasta tanpa bridging, outlet ke-4 "Klinik Cabang Bekasi" belum punya server lokal,
  paket layanan baru label promo di landing.
- **Belum:** Halo Dok (konsultasi online), payment gateway, metode HPP FIFO/LIFO/Average, alur approval stock adjustment (perlu dicek).
  (Lab "bayar dulu → periksa → hasil" + retest sudah dibuat 2 Des, bagian 5.)

---

## 8. Yang tertunda / harus dilakukan berikutnya

1. **Uji tampilan editor PO di browser (belum selesai).** API sudah lulus 20/20 (PO 3 item, total benar, validasi, draft, buka lagi, ajukan, setujui).
   Sisa: buka editor di browser, isi 3 item, Simpan Draft, Edit draft lagi, Cetak, Unduh PDF, bandingkan tampilan edit vs PDF.
   Server uji sudah dimatikan. Database uji `erp_uji_cloud` / `erp_uji_ku` mungkin masih ada di MariaDB Laragon 3306 (saat itu 3306 mati, jadi
   belum bisa dihapus); hapus bila Laragon dinyalakan. Laragon 3306 sekarang tidak dipakai sistem; untuk uji pakai server MariaDB sementara
   (`mariadb-install-db --datadir=<scratch> --port=3329`, lalu `mariadbd --defaults-file=<scratch>\my.ini`).
2. **Server pengguna perlu dinyalakan dengan build terbaru** (`.\jalankan-erp.ps1`, pengguna sendiri yang menjalankan) supaya split payment, struk,
   SATUSEHAT, PO, dan lab bayar dulu aktif. Migrasi `SplitPayment` & `LabBayarDuluRetest` berjalan otomatis saat start.
3. **SATUSEHAT:** Kemenkes menjawab "client_id or client_secret combination is unacceptable", juga saat dites langsung tanpa SimFaskes. Kode sudah benar;
   menunggu kredensial aktif dari pemilik organisasi. Sempat kena batas percobaan (HTTP 429), jadi **tes sekali saja** setiap ganti kredensial.
4. **Commit** (bila diminta) di SimFaskes dan ERPKLINIKV1, lalu perbarui ERPKLINIKV2.
5. Belum dijawab pengguna: 6 dokter D01–D06 Klinik Utama ikut terdaftar di Klinik Pratama (`allowedOutlets`); tawaran memperbaikinya.
6. Catat keputusan baru di `DECISIONS.md` (DB per cabang, Draft PO, PPN dari pengaturan, PDF dari HTML, SATUSEHAT via file lokal).
7. Gap infografik (bagian 7) menunggu prioritas dari pengguna; yang paling penting untuk klinik nyata: bridging BPJS & SATUSEHAT asli.
8. Tindak lanjut lab bayar dulu (belum diminta): pembayaran lab belum muncul di daftar "Transaksi tersimpan dan koreksi" (belum bisa void / cetak ulang
   dari sana); laporan pendapatan .NET yang menjumlah `Pembayaran.Lab` tidak memuat lab yang dibayar dulu (datanya di `pembayaran_lab`).

---

## 9. Cara menguji tanpa mengganggu pengguna

- **Database uji:** MariaDB Laragon 3306 bisa mati (sistem sekarang memakai 3310–3313). Buat server sementara sendiri di port lain (lihat bagian 8 no. 1),
  jangan memakai server database cabang milik pengguna.
- **Cloud salinan:** salin `ERPKLINIKV1/servercloud/backend/src` + `sync-hub.mjs` + `Data/cloud_state.json` ke folder sementara (folder itu juga punya
  `node_modules`), set password akun uji di **salinan** state (skrip kecil memakai `hashPassword` dari `src/core/security.mjs`, simpan password acak ke file
  lokal yang tidak dicetak), lalu `PORT=5190 DB_NAME=erp_uji_cloud DB_PORT=3306 node sync-hub.mjs`.
- **Server cabang uji:** `dotnet build -o <folder sementara>`, salin `appsettings*.json`, jalankan dengan env `ConnectionStrings__Default` (DB `erp_uji_*`),
  `Outlet__Kode`, `Outlet__ErpId`, `Outlet__WebRoot` (dist web), `Outlet__CloudUrl=http://localhost:5190/api` bila perlu cloud, `--urls http://localhost:5191`.
- **Web ERP ke cloud uji:** modul ERP memanggil 5180 tetap. Di browser: buka 5191, set `localStorage['erpklinik_cloud_session_v2']` dengan sesi dari login cloud uji,
  **muat ulang**, lalu tambal `window.fetch` agar `localhost:5180` → `localhost:5190`, kemudian navigasi SPA (`history.pushState` + `popstate`).
- **Lihat PDF:** poppler tidak terpasang dan panel browser mengunduh PDF; pakai halaman pdf.js kecil yang disajikan server lokal.
- Uji lewat skrip Node (`fetch`) dengan cek LULUS/GAGAL; data uji menumpuk antar run, jadi pakai pengecekan selisih.
- Sesudahnya: matikan proses **berdasarkan port**, `DROP DATABASE erp_uji_*`.

---

## 10. Jebakan teknis yang sudah ditemui

- `cloud_state.json` ditimpa dari memori saat cloud menyimpan → **edit file itu hanya saat cloud mati**; migrasi data lewat flag di `repository.mjs`.
- Opsi rute cloud: `{ module, action }` atau `anyOf: [['PU','view'], ['KE','view']]` (array pasangan, bukan objek).
- Web: pesan galat untuk HTTP **5xx** selalu diganti pesan umum → galat yang perlu tampil pakai 4xx (SATUSEHAT memakai 424).
- Rute `/api/...` yang tidak ada di server .NET dijawab `index.html` (200), jadi web baru + API lama terlihat sebagai "gagal memuat".
- Class `.label` bentrok dengan daisyUI → pakai nama class lain di komponen sendiri.
- Python di heredoc bash: `\b` dan backslash rusak → pakai `chr(92)`/sed, tulis via file sementara + `os.replace`; `/tmp` tidak terbaca Python Windows.
- PowerShell 5.1: argumen `-h127.0.0.1` terpecah → pakai `--host=` / `--port=`; `source` MariaDB harus perintah tersendiri (`-e "source file"`).
- `grep -E`: pemisah alternatif `|`, bukan `\|`.
- Record C# untuk body request: atribut validasi jangan diberi target `[property: ...]` (ASP.NET melempar InvalidOperationException → HTTP 500);
  pakai atribut biasa pada parameter atau validasi di service.
- Zona waktu: periode/tanggal pakai waktu lokal (WIB), bukan UTC.
- Karakter "×" di DB sempat jadi mojibake; perbaiki dengan `CONVERT(0xC397 USING utf8mb4)`.

---

## 11. Akun (tanpa password)

- Petugas cabang: `pendaftaran`, `perawat`, `dokter`, `lab`, `kasir`, `farmasi`, `kepalaklinik`, `admin`, `superadmin`; Apotek: `apotek`.
  Password = `Seed:DefaultPassword` di `backend/SimFaskes.Api/appsettings.Development.json` (tidak di git, **jangan dicetak**).
- Cloud ERP: `owner@klinik.id`, `superadmin@klinik.id`, `hr@klinik.id`, `akunting@klinik.id` (Keuangan), `purchasing@klinik.id`. Password ada di data
  pengguna; di cloud salinan uji password diganti acak.
- Akun dari HR cloud muncul otomatis di cabang, wajib ganti password saat login pertama.
