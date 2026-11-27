# IMPLEMENTATION PLAN

## Sistem Informasi Manajemen Fasilitas Kesehatan (SIM Faskes)

### Functional clone berdasarkan analisis publik DoctorTool

**Versi dokumen:** 1.0\
**Tanggal:** 13 November 2026\
**Status:** Draft analisis kebutuhan dan alur proses\
**Nama proyek sementara:** MedikaOne (dapat diganti)

------------------------------------------------------------------------

## 1. Tujuan Proyek

Membangun aplikasi SIM Faskes terpadu untuk mengelola operasional
klinik/fasilitas kesehatan dari pendaftaran pasien sampai pelayanan
medis, farmasi, laboratorium, pembayaran, akuntansi, pelaporan, dan
integrasi eksternal.

Dokumen ini menggunakan DoctorTool sebagai referensi alur dan cakupan
fitur berdasarkan informasi publik pada situs resminya. Implementasi
harus menggunakan identitas merek, desain, kode, dan aset sendiri; bukan
menyalin kode sumber, logo, atau materi proprietari.

## 2. Referensi dan Batas Analisis

Referensi publik: - https://doctortool.id/ -
https://doctortool.id/sim-faskes-doctortool/ -
https://doctortool.id/dt-care/ - https://doctortool.id/faq-dt-hub/

Informasi publik menampilkan tujuh modul SIM Faskes: Pendaftaran, Rekam
Medis Elektronik, Praktik Dokter, Apotek, Kasir, Akuntansi, dan
Laboratorium. Ekosistem yang ditampilkan juga mencakup DT Hub untuk
koneksi perangkat kesehatan, DT Care untuk pasien, dan aplikasi Nakes.

Catatan: alur rinci internal, aturan bisnis yang tidak dipublikasikan,
API privat, serta skema database DoctorTool tidak dapat diketahui hanya
dari website publik. Karena itu, rincian proses di bawah merupakan
rancangan kebutuhan aplikasi baru yang sepadan secara fungsi, bukan
klaim bahwa seluruh perilaku internal produk referensi telah
diverifikasi.

## 3. Asumsi Teknologi

Mengikuti arah stack proyek klinik yang sebelumnya dibahas: - Backend:
Laravel 13 - Frontend: AdminLTE + Bootstrap + JavaScript/AJAX -
Database: Microsoft SQL Server - ORM: Eloquent - API: REST API berbasis
JSON - Authentication: Laravel authentication - Authorization:
Role-Based Access Control (RBAC) dan permission per menu/aksi -
Queue/cache: disiapkan sesuai infrastruktur deployment - Integrasi:
adapter/service terpisah untuk BPJS, SATUSEHAT, payment, dan perangkat
IoT

Versi paket, kompatibilitas Laravel 13 dengan driver SQL Server, dan
kebutuhan server harus diverifikasi pada tahap setup teknis sebelum
coding.

## 4. Sasaran Pengguna dan Role

  -----------------------------------------------------------------------
  Role                                Tanggung jawab utama
  ----------------------------------- -----------------------------------
  Super Admin                         Konfigurasi sistem, tenant, cabang,
                                      role, permission

  Owner/Direktur                      Dashboard, performa klinik,
                                      keuangan, laporan

  Kepala Klinik                       Operasional, jadwal, monitoring
                                      pelayanan

  Petugas Pendaftaran                 Data pasien, kunjungan, antrean,
                                      penjamin

  Perawat                             Triage, tanda vital, skrining awal

  Dokter                              Anamnesis, pemeriksaan, diagnosis,
                                      tindakan, resep

  Petugas Farmasi                     Verifikasi resep, dispensing, stok
                                      dan retur

  Petugas Laboratorium                Order, sampel, hasil, validasi

  Kasir                               Tagihan, pembayaran, kuitansi,
                                      penutupan kas

  Akuntan                             Jurnal, buku besar, rekonsiliasi,
                                      laporan

  Admin BPJS                          Eligibilitas, rujukan, antrean,
                                      klaim sesuai hak akses

  Pasien                              Booking, antrean, riwayat dan
                                      informasi pribadi melalui
                                      portal/aplikasi
  -----------------------------------------------------------------------

Satu pengguna dapat memiliki lebih dari satu role sesuai kebijakan
fasilitas. Hak akses harus dibatasi per fasilitas/cabang dan dicatat
dalam audit log.

## 5. Peta Modul Aplikasi

### 5.1 Modul Master Data

-   Identitas fasilitas, cabang, unit, poli, ruang, dan lokasi.
-   Pengguna, role, permission, dokter, perawat, dan tenaga kesehatan.
-   Pasien dan keluarga/penanggung jawab.
-   Penjamin: umum, BPJS, asuransi, perusahaan.
-   Tarif layanan, tindakan, jasa dokter, dan paket layanan.
-   Diagnosis ICD-10, tindakan/prosedur, alergi, dan satuan.
-   Obat, bahan medis habis pakai (BMHP), kategori, satuan, dan pemasok.
-   Pemeriksaan laboratorium, parameter, nilai rujukan.
-   Akun perkiraan, metode pembayaran, bank, dan pajak bila diperlukan.

### 5.2 Modul Pendaftaran

-   Registrasi pasien baru dan pencarian pasien lama.
-   Identitas, kontak, alamat, penanggung jawab, dan nomor rekam medis.
-   Pendaftaran kunjungan berdasarkan tanggal, poli, dokter, dan jenis
    layanan.
-   Pemilihan penjamin dan verifikasi kepesertaan.
-   Booking/appointment dan check-in.
-   Nomor antrean per poli/dokter.
-   Cetak kartu pasien, bukti pendaftaran, dan label.
-   Pembatalan, penjadwalan ulang, dan status kedatangan.
-   Kiosk/pendaftaran mandiri sebagai pengembangan lanjutan.

### 5.3 Modul Rekam Medis Elektronik

-   Ringkasan pasien dan riwayat kunjungan.
-   Alergi, penyakit terdahulu, obat rutin, dan faktor risiko.
-   Anamnesis dan keluhan utama.
-   Tanda vital dan pemeriksaan fisik.
-   Diagnosis utama dan sekunder.
-   Rencana terapi, edukasi, dan tindak lanjut.
-   Tindakan medis dan prosedur.
-   Permintaan laboratorium.
-   Resep elektronik.
-   Lampiran dokumen dan hasil penunjang.
-   Persetujuan tindakan dan tanda tangan digital.
-   Kunci/finalisasi catatan medis dengan mekanisme addendum, bukan
    menghapus jejak perubahan.

### 5.4 Modul Praktik Dokter

-   Jadwal praktik dokter dan kuota pasien.
-   Daftar antrean dan pemanggilan pasien.
-   Tampilan daftar pasien menunggu, sedang dilayani, dan selesai.
-   Akses RME sesuai penugasan.
-   Pemeriksaan, diagnosis, tindakan, resep, order laboratorium.
-   Rujukan dan surat keterangan.
-   Finalisasi kunjungan dan instruksi kontrol.

### 5.5 Modul Apotek

-   Master obat dan BMHP.
-   Penerimaan pembelian berdasarkan pemasok dan faktur.
-   Pengelolaan batch, tanggal kedaluwarsa, dan lokasi stok.
-   Kartu stok dan mutasi masuk/keluar.
-   FEFO untuk pemilihan obat yang lebih dahulu kedaluwarsa.
-   Verifikasi resep dan ketersediaan.
-   Dispensing, substitusi sesuai kewenangan/kebijakan, dan etiket.
-   Retur ke pemasok dan retur dari pasien sesuai aturan.
-   Stok opname, penyesuaian dengan alasan dan persetujuan.
-   Peringatan stok minimum dan obat mendekati kedaluwarsa.

### 5.6 Modul Laboratorium

-   Master jenis pemeriksaan, panel, parameter, satuan, dan nilai
    rujukan.
-   Order dari dokter/poli.
-   Penerimaan dan identifikasi sampel.
-   Status sampel: diminta, diambil, diterima, diproses, selesai,
    ditolak.
-   Input hasil manual atau impor alat jika tersedia.
-   Validasi hasil oleh petugas berwenang.
-   Cetak hasil dan kirim hasil ke RME.
-   Koreksi hasil melalui proses terkontrol dan audit trail.

### 5.7 Modul Kasir

-   Pembentukan tagihan dari layanan, tindakan, obat, dan laboratorium.
-   Tarif berdasarkan penjamin dan jenis layanan.
-   Diskon/pembebasan dengan batas kewenangan dan alasan.
-   Pembayaran tunai, transfer, kartu, QRIS, atau metode lain.
-   Pembayaran sebagian, pelunasan, dan pengembalian dana terkontrol.
-   Cetak kuitansi dan invoice.
-   Tutup shift kasir dan rekonsiliasi transaksi.
-   Integrasi jurnal ke modul akuntansi.

### 5.8 Modul Akuntansi

-   Chart of Accounts (COA).
-   Periode akuntansi dan saldo awal.
-   Jurnal umum dan jurnal otomatis dari transaksi.
-   Buku besar dan neraca saldo.
-   Kas dan bank.
-   Hutang pemasok dan piutang bila digunakan.
-   Laporan laba rugi, neraca, arus kas, dan rekap pendapatan.
-   Closing periode dan pembatasan perubahan transaksi periode tutup.
-   Audit trail dan rekonsiliasi.

### 5.9 Modul Integrasi dan Aplikasi Pendamping

-   BPJS P-Care/VClaim sesuai jenis fasilitas dan hak akses resmi.
-   SATUSEHAT melalui standar FHIR dan konfigurasi resmi.
-   Portal/aplikasi pasien: profil, booking, antrean, riwayat yang
    diizinkan, hasil, pengingat.
-   Aplikasi Nakes: daftar tugas, antrean, input pelayanan sesuai
    kewenangan.
-   IoT Hub: menerima hasil perangkat kesehatan melalui gateway
    terautentikasi.
-   Notifikasi melalui kanal yang disetujui.
-   Integration log, retry, error queue, dan rekonsiliasi data.

Semua integrasi eksternal harus menggunakan kredensial resmi,
dokumentasi API terkini, environment sandbox, persetujuan fasilitas, dan
pemetaan data yang tervalidasi. Jangan menganggap integrasi aktif hanya
karena menu sudah dibuat.

## 6. Alur Proses Bisnis End-to-End

### 6.1 Setup Awal Fasilitas

1.  Super Admin membuat tenant/fasilitas dan cabang.
2.  Mengisi profil klinik, unit, poli, ruang, jam operasional.
3.  Membuat akun pengguna dan menetapkan role/permission.
4.  Mendaftarkan dokter, perawat, petugas, jadwal praktik.
5.  Mengisi master tarif, penjamin, tindakan, obat, laboratorium, dan
    COA.
6.  Mengatur nomor rekam medis, nomor kunjungan, antrean, dan format
    cetak.
7.  Mengatur koneksi integrasi pada environment uji.
8.  Melakukan UAT dan persetujuan sebelum go-live.

### 6.2 Alur Pasien Rawat Jalan

1.  Pasien datang langsung atau membuat booking.
2.  Petugas mencari pasien berdasarkan NIK/nomor RM/nama/tanggal lahir.
3.  Jika pasien baru, petugas membuat identitas dan nomor RM unik.
4.  Petugas membuat kunjungan, memilih poli/dokter, jenis layanan, dan
    penjamin.
5.  Petugas memeriksa persyaratan administrasi dan eligibilitas
    penjamin.
6.  Sistem membuat nomor antrean.
7.  Pasien menunggu pemanggilan.
8.  Perawat melakukan triage dan mencatat tanda vital.
9.  Dokter membuka antrean dan memverifikasi identitas pasien.
10. Dokter mengisi anamnesis, pemeriksaan, diagnosis, dan rencana.
11. Dokter membuat tindakan, resep, dan/atau order laboratorium.
12. Sistem membentuk komponen tagihan berdasarkan transaksi yang sah.
13. Pasien menuju laboratorium/apotek/kasir sesuai order.
14. Hasil laboratorium dan status obat dikirim kembali ke RME.
15. Kasir memproses pembayaran atau mekanisme penjamin.
16. Dokter menyelesaikan kunjungan, memberi edukasi dan jadwal kontrol.
17. Sistem menyimpan catatan final, audit log, dan status kunjungan
    selesai.

### 6.3 Alur Pasien BPJS

1.  Petugas memilih penjamin BPJS.
2.  Sistem mengirim permintaan verifikasi ke layanan BPJS resmi jika
    konfigurasi tersedia.
3.  Petugas memeriksa hasil respons dan kelengkapan administrasi.
4.  Kunjungan dibuat dengan nomor referensi yang relevan.
5.  Pelayanan klinis berjalan melalui alur rawat jalan.
6.  Diagnosis, tindakan, dan data layanan dipetakan sesuai kebutuhan
    integrasi.
7.  Sistem mengirim/mengambil data melalui API resmi sesuai ketentuan.
8.  Respons integrasi disimpan sebagai log dan ditampilkan kepada
    petugas.
9.  Jika gagal, transaksi masuk antrean retry/manual review; jangan
    membuat klaim sukses palsu.
10. Petugas berwenang melakukan rekonsiliasi dan menyelesaikan status
    administrasi.

### 6.4 Alur Resep dan Apotek

1.  Dokter membuat resep dari kunjungan aktif.
2.  Sistem memvalidasi kelengkapan item, dosis, aturan pakai, dan
    jumlah.
3.  Resep masuk antrean farmasi.
4.  Apoteker memeriksa resep dan stok.
5.  Sistem memilih batch berdasarkan FEFO dan mencadangkan stok.
6.  Jika stok tidak cukup, resep ditandai parsial/tidak tersedia untuk
    tindak lanjut.
7.  Petugas menyiapkan obat, mencetak etiket, dan melakukan verifikasi.
8.  Obat diserahkan dan status resep menjadi diserahkan.
9.  Stok berkurang dan transaksi farmasi membentuk komponen
    tagihan/jurnal.
10. Retur/koreksi dilakukan dengan transaksi pembalik dan alasan.

### 6.5 Alur Laboratorium

1.  Dokter membuat order pemeriksaan.
2.  Order tampil di antrean laboratorium.
3.  Petugas memverifikasi identitas dan mengambil sampel.
4.  Sistem mencetak label barcode/identitas sampel.
5.  Sampel diproses dan hasil dicatat atau diterima dari alat.
6.  Petugas melakukan pemeriksaan kelengkapan hasil.
7.  Tenaga berwenang memvalidasi hasil.
8.  Hasil final dikirim ke RME dan dapat dicetak.
9.  Jika ada koreksi, sistem menyimpan versi, alasan, waktu, dan pelaku
    koreksi.

### 6.6 Alur Kasir dan Akuntansi

1.  Sistem mengumpulkan komponen biaya dari pendaftaran, tindakan,
    farmasi, dan laboratorium.
2.  Kasir memeriksa rincian tagihan.
3.  Pasien/penjamin melakukan pembayaran sesuai ketentuan.
4.  Sistem membuat bukti pembayaran dan memperbarui status
    piutang/tagihan.
5.  Transaksi yang valid membentuk jurnal sesuai mapping COA.
6.  Akuntan memeriksa jurnal dan rekonsiliasi kas/bank.
7.  Manajemen melihat laporan berdasarkan periode, cabang, poli, dan
    jenis layanan.
8.  Closing periode mengunci transaksi sesuai kebijakan.

### 6.7 Alur Booking Pasien dari Aplikasi

1.  Pasien membuat akun dan melengkapi profil.
2.  Pasien memilih fasilitas, poli, dokter, dan jadwal tersedia.
3.  Sistem memeriksa kuota dan membuat booking.
4.  Pasien menerima kode booking dan pengingat.
5.  Saat datang, pasien check-in menggunakan kode/identitas.
6.  Booking berubah menjadi kunjungan dan memperoleh nomor antrean.
7.  Jika batal/tidak hadir, status diperbarui sesuai aturan pembatalan.

### 6.8 Alur Perangkat Medis / IoT Hub

1.  Admin memasangkan perangkat yang didukung ke gateway.
2.  Gateway melakukan autentikasi ke sistem.
3.  Perangkat mengirim hasil pemeriksaan beserta identitas perangkat,
    waktu, dan identifier pasien/kunjungan yang tervalidasi.
4.  Sistem menampung data mentah dan memvalidasi format serta satuan.
5.  Data yang lolos validasi ditampilkan sebagai draft hasil.
6.  Nakes memeriksa kecocokan pasien dan mengesahkan data.
7.  Data terverifikasi masuk ke RME.
8.  Data gagal validasi masuk antrean error; tidak boleh otomatis masuk
    ke rekam medis pasien yang tidak cocok.

## 7. Status dan Transisi Utama

### Kunjungan

`DRAFT -> REGISTERED -> WAITING -> TRIAGE -> IN_CONSULTATION -> SUPPORTING_SERVICE -> BILLING -> COMPLETED`

Status alternatif: `CANCELLED`, `NO_SHOW`, `ON_HOLD`.

### Resep

`DRAFT -> SUBMITTED -> PHARMACY_REVIEW -> PREPARING -> PARTIALLY_DISPENSED / DISPENSED`

Status alternatif: `REJECTED`, `CANCELLED`, `RETURNED`.

### Order Laboratorium

`ORDERED -> SAMPLE_COLLECTED -> RECEIVED -> PROCESSING -> RESULT_DRAFT -> VALIDATED -> RELEASED`

Status alternatif: `REJECTED_SAMPLE`, `CANCELLED`, `CORRECTED`.

### Tagihan

`OPEN -> PARTIALLY_PAID -> PAID`

Status alternatif: `VOIDED`, `REFUNDED`, `PENDING_PAYER`.

Transisi harus dilakukan melalui service/use case, divalidasi
berdasarkan role, dan dicatat di audit trail.

## 8. Rancangan Menu Aplikasi

1.  Dashboard
2.  Pendaftaran
    -   Registrasi Pasien
    -   Data Pasien
    -   Pendaftaran Kunjungan
    -   Booking/Appointment
    -   Antrean
    -   Kiosk
3.  Pelayanan
    -   Triage
    -   Antrean Dokter
    -   Pemeriksaan/RME
    -   Tindakan
    -   Rujukan dan Surat
4.  Farmasi
    -   Resep Masuk
    -   Dispensing
    -   Master Obat
    -   Pembelian
    -   Penerimaan
    -   Mutasi Stok
    -   Stok Opname
    -   Retur
5.  Laboratorium
    -   Order
    -   Pengambilan Sampel
    -   Pemeriksaan
    -   Validasi Hasil
    -   Laporan
6.  Kasir
    -   Tagihan
    -   Pembayaran
    -   Refund/Retur
    -   Shift Kasir
7.  Akuntansi
    -   COA
    -   Jurnal
    -   Buku Besar
    -   Kas/Bank
    -   Neraca Saldo
    -   Laba Rugi
    -   Neraca
    -   Tutup Buku
8.  Integrasi
    -   BPJS
    -   SATUSEHAT
    -   IoT Hub
    -   Log Integrasi
9.  Mobile/Portal
    -   Pasien
    -   Nakes
10. Laporan
11. Master Data
12. Pengaturan

-   Pengguna
-   Role & Permission
-   Fasilitas/Cabang
-   Audit Log
-   Konfigurasi Sistem

## 9. Entitas Database Tingkat Konseptual

Daftar ini adalah rancangan awal entitas, belum merupakan migration
final.

### Organisasi dan keamanan

-   facilities, facility_branches, departments, clinics, rooms
-   users, roles, permissions, role_user, permission_role
-   user_facility_access, audit_logs, login_histories

### Master klinis

-   patients, patient_addresses, patient_contacts
-   practitioners, practitioner_schedules, practitioner_qualifications
-   payers, insurance_memberships
-   diagnoses, procedures, service_catalogs, service_tariffs
-   allergies, medical_histories, vital_sign_types

### Pendaftaran dan pelayanan

-   appointments, visits, queues, queue_events
-   triage_records, encounters
-   clinical_notes, anamneses, physical_examinations
-   vital_signs, diagnoses_records, medical_actions
-   prescriptions, prescription_items
-   referrals, consent_records, medical_documents

### Farmasi

-   medicines, medicine_categories, suppliers
-   purchase_orders, purchase_order_items
-   goods_receipts, goods_receipt_items
-   medicine_batches, inventory_balances, stock_movements
-   dispensings, dispensing_items, stock_opnames, stock_opname_items
-   medicine_returns, medicine_return_items

### Laboratorium

-   lab_tests, lab_panels, lab_parameters, lab_reference_ranges
-   lab_orders, lab_order_items, lab_samples
-   lab_results, lab_result_values, lab_validations

### Kasir dan akuntansi

-   invoices, invoice_items, payments, payment_methods
-   cashier_shifts, cashier_transactions, refunds
-   chart_of_accounts, journal_entries, journal_lines
-   fiscal_periods, cash_accounts, bank_accounts, reconciliations

### Integrasi

-   integration_configs, integration_logs, integration_jobs
-   bpjs_membership_checks, bpjs_service_references
-   satusehat_resource_mappings, satusehat_sync_logs
-   device_gateways, medical_devices, device_readings

### Prinsip desain database

-   Gunakan primary key konsisten dan foreign key untuk relasi.
-   Simpan `facility_id`/`branch_id` pada data operasional yang relevan.
-   Gunakan transaksi database untuk perubahan stok, pembayaran, dan
    finalisasi layanan.
-   Gunakan soft delete hanya untuk data yang memang boleh
    dinonaktifkan; jangan menghapus catatan medis/transaksi yang harus
    dipertahankan.
-   Simpan waktu, pengguna pembuat/pengubah, alasan koreksi, dan status.
-   Terapkan unique constraint untuk nomor RM, nomor kunjungan, nomor
    resep, dan nomor transaksi dalam ruang lingkup yang tepat.
-   Rancang indeks untuk pencarian pasien, antrean, tanggal kunjungan,
    dan laporan.
-   Tentukan kebijakan retensi, backup, enkripsi, dan pemulihan data.

## 10. Aturan Bisnis Penting

1.  Nomor rekam medis unik dalam ruang lingkup fasilitas/tenant sesuai
    kebijakan.
2.  Identitas pasien harus diverifikasi sebelum pelayanan dan sebelum
    data perangkat medis dikaitkan.
3.  Satu kunjungan memiliki status dan riwayat perubahan yang jelas.
4.  Dokter hanya dapat mengakses pasien/kunjungan sesuai penugasan dan
    kewenangan.
5.  Resep final tidak boleh diubah diam-diam; perubahan harus memiliki
    jejak.
6.  Stok obat hanya berubah melalui transaksi stok yang sah.
7.  Pengeluaran stok harus mengacu pada batch dan tanggal kedaluwarsa.
8.  Hasil laboratorium hanya menjadi hasil final setelah validasi.
9.  Pembayaran tidak boleh dicatat dua kali untuk satu referensi
    transaksi.
10. Jurnal otomatis harus seimbang: total debit = total kredit.
11. Refund, void, dan koreksi harus memerlukan hak akses dan alasan.
12. Integrasi eksternal harus idempotent, memiliki correlation/reference
    ID, log request-response yang aman, dan mekanisme retry.
13. Data sensitif tidak boleh ditulis ke log aplikasi secara berlebihan.
14. Semua akses dan perubahan data medis penting harus dapat diaudit.

## 11. Keamanan, Privasi, dan Kepatuhan

-   Terapkan prinsip least privilege dan pemisahan tugas.
-   Enkripsi koneksi HTTPS dan lindungi secret/API credential.
-   Enkripsi data sensitif saat penyimpanan jika sesuai arsitektur.
-   Gunakan session timeout, proteksi CSRF, validasi input, rate
    limiting, dan kontrol upload.
-   Audit akses dan perubahan RME.
-   Backup terjadwal dan uji restore.
-   Batasi akses data antar cabang/tenant.
-   Sediakan persetujuan dan kebijakan akses data pasien.
-   Terapkan ketentuan rekam medis, perlindungan data pribadi, dan
    standar Kementerian Kesehatan yang berlaku.
-   Integrasi BPJS dan SATUSEHAT harus melalui jalur resmi dan uji
    sandbox; lakukan verifikasi regulasi/API terbaru sebelum produksi.

## 12. Tahapan Implementasi

### Fase 0 --- Discovery dan validasi (1 minggu)

-   Wawancara pengguna klinik.
-   Validasi tipe fasilitas, poli, alur BPJS, penjamin, dan layanan.
-   Tetapkan kebutuhan rawat jalan, rawat inap, MCU, dan cabang.
-   Tetapkan definisi MVP dan kriteria penerimaan.

### Fase 1 --- Fondasi sistem (1--2 minggu)

-   Setup Laravel 13, AdminLTE, SQL Server, AJAX.
-   Struktur project, environment, logging, backup.
-   Login, RBAC, multi-fasilitas/cabang.
-   Master data dasar dan audit log.

### Fase 2 --- Pendaftaran dan antrean (1--2 minggu)

-   Data pasien, nomor RM, kunjungan, booking, antrean.
-   Hak akses petugas pendaftaran.
-   Cetak bukti pendaftaran dan label.

### Fase 3 --- RME dan praktik dokter (2--3 minggu)

-   Triage, tanda vital, SOAP, diagnosis, tindakan.
-   Resep dan order laboratorium.
-   Finalisasi catatan dan riwayat pasien.

### Fase 4 --- Farmasi dan laboratorium (2--3 minggu)

-   Resep, pembelian, batch, stok, dispensing.
-   Order lab, sampel, hasil, validasi.
-   Integrasi hasil ke RME.

### Fase 5 --- Kasir dan akuntansi (2--3 minggu)

-   Tarif, invoice, pembayaran, shift kasir.
-   COA, jurnal otomatis, buku besar, laporan.
-   Rekonsiliasi dan tutup periode.

### Fase 6 --- Integrasi eksternal (berdasarkan akses resmi)

-   BPJS sandbox dan skenario uji.
-   SATUSEHAT sandbox dan pemetaan FHIR.
-   Integrasi perangkat kesehatan jika perangkat/protokol tersedia.
-   Monitoring log dan retry.

### Fase 7 --- Portal/mobile, UAT, dan go-live (2--4 minggu)

-   Portal pasien dan aplikasi Nakes.
-   UAT lintas role dan skenario end-to-end.
-   Migrasi data, pelatihan, SOP, dan simulasi operasional.
-   Go-live bertahap dan monitoring.

Estimasi di atas adalah perkiraan awal dan dapat berubah berdasarkan
jumlah tim, kompleksitas integrasi, serta kesiapan data dan akses pihak
ketiga.

## 13. Pembagian Tim Berdasarkan Modul

Contoh pembagian untuk 7 orang:

  -----------------------------------------------------------------------
  Anggota                 Fokus                   Output
  ----------------------- ----------------------- -----------------------
  1                       Arsitektur, RBAC,       Fondasi sistem dan
                          multi-fasilitas, audit  keamanan

  2                       Master data dan         Pasien, kunjungan,
                          pendaftaran             booking, antrean

  3                       RME dan praktik dokter  Triage, SOAP,
                                                  diagnosis, tindakan

  4                       Farmasi                 Resep, pembelian,
                                                  batch, stok, dispensing

  5                       Laboratorium            Order, sampel, hasil,
                                                  validasi

  6                       Kasir dan akuntansi     Tagihan, pembayaran,
                                                  jurnal, laporan

  7                       Integrasi, QA, DevOps   API adapter, pengujian,
                                                  deployment
  -----------------------------------------------------------------------

Semua anggota menggunakan kontrak API, standar penamaan, migration
review, dan Git workflow yang sama. Modul yang saling bergantung harus
menyepakati skema dan event lebih dahulu.

## 14. Prioritas MVP

### Wajib untuk MVP

-   Login, RBAC, fasilitas/cabang.
-   Master pasien, dokter, poli, layanan, tarif.
-   Pendaftaran, kunjungan, antrean.
-   Triage dan RME dasar.
-   Resep dan farmasi dasar.
-   Order dan hasil laboratorium dasar.
-   Tagihan dan pembayaran.
-   Dashboard dan laporan operasional.
-   Audit log dan backup.

### Tahap lanjutan

-   Akuntansi lengkap dan tutup buku.
-   BPJS dan SATUSEHAT production integration.
-   Aplikasi pasien dan Nakes.
-   Kiosk, barcode, dan face recognition.
-   IoT Hub dan koneksi alat kesehatan.
-   Multi-cabang lanjutan, analitik, dan fitur AI.

## 15. Skenario UAT Minimum

1.  Pasien baru mendaftar dan memperoleh nomor RM.
2.  Pasien lama ditemukan tanpa membuat duplikasi.
3.  Pasien mendaftar ke poli dan memperoleh antrean.
4.  Perawat mencatat tanda vital.
5.  Dokter menyelesaikan SOAP dan diagnosis.
6.  Dokter membuat resep dan order laboratorium.
7.  Farmasi menyerahkan obat dan stok berkurang sesuai batch.
8.  Laboratorium memvalidasi hasil dan hasil tampil di RME.
9.  Kasir menerima pembayaran dan mencetak kuitansi.
10. Jurnal otomatis seimbang dan laporan pendapatan sesuai transaksi.
11. Pengguna tanpa permission ditolak mengakses menu/aksi.
12. Koreksi data medis meninggalkan audit trail.
13. Kegagalan integrasi tercatat dan dapat di-retry tanpa duplikasi.
14. Data cabang A tidak dapat diakses pengguna yang hanya berwenang di
    cabang B.
15. Backup berhasil dipulihkan pada lingkungan uji.

## 16. Kriteria Selesai

Satu modul dinyatakan selesai apabila: - Alur utama dan alur gagal telah
diuji. - Validasi form dan otorisasi server berjalan. - Data tersimpan
konsisten pada SQL Server. - Audit log tersedia untuk aksi penting. -
Tampilan responsif dan dapat digunakan sesuai role. - API terdokumentasi
dan memiliki contoh request/response. - Tidak ada transaksi ganda pada
proses kritis. - UAT pemilik proses telah disetujui.

## 17. Keputusan yang Harus Dikonfirmasi Sebelum Coding

1.  Target fasilitas: klinik pratama, klinik utama, praktik dokter, atau
    beberapa jenis?
2.  Apakah rawat inap termasuk ruang lingkup, atau fokus rawat jalan
    dahulu?
3.  Apakah tetap menggunakan Laravel 13 + AdminLTE + AJAX + SQL Server?
4.  Apakah sistem single clinic atau SaaS multi-tenant untuk banyak
    klinik?
5.  Apakah BPJS P-Care saja, atau termasuk VClaim sesuai kebutuhan
    fasilitas?
6.  Apakah aplikasi mobile pasien/Nakes dibuat native, PWA, atau tahap
    berikutnya?
7.  Apakah akuntansi harus mengikuti COA tertentu atau disiapkan
    fleksibel?

------------------------------------------------------------------------

## 18. Prompt Implementasi untuk AI Coding Agent

Gunakan prompt berikut setelah keputusan pada bagian 17 dikonfirmasi:

> Bertindak sebagai software architect dan senior Laravel engineer.
> Bangun aplikasi SIM Faskes bernama MedikaOne menggunakan Laravel 13,
> AdminLTE, Bootstrap, JavaScript/AJAX, dan Microsoft SQL Server. Ikuti
> dokumen IMPLEMENTATION_PLAN.md sebagai sumber kebutuhan.
>
> Implementasikan secara bertahap, bukan sekaligus. Mulai dari fondasi
> project, autentikasi, RBAC, multi-fasilitas/cabang, audit log, dan
> master data. Setelah setiap tahap, tampilkan file yang dibuat/diubah,
> migration, relasi, route, controller/service, permission, validasi,
> dan langkah pengujian.
>
> Gunakan controller tipis, Form Request untuk validasi, service/action
> untuk aturan bisnis, policy/middleware untuk otorisasi, database
> transaction untuk proses kritis, dan API JSON yang konsisten untuk
> AJAX. Jangan menaruh seluruh logika bisnis di controller atau
> JavaScript.
>
> Jangan membuat integrasi BPJS/SATUSEHAT palsu. Buat adapter interface,
> konfigurasi environment, mock provider untuk development, integration
> log, idempotency, dan implementasi nyata hanya setelah dokumentasi
> serta kredensial resmi tersedia.
>
> Prioritaskan keamanan data kesehatan, audit trail, isolasi
> tenant/cabang, backup, dan pengujian. Jangan menghapus atau mengubah
> catatan medis final tanpa mekanisme koreksi yang tercatat. Jangan
> lanjut ke modul berikutnya sebelum migration, otorisasi, alur, dan
> pengujian modul saat ini lulus.

------------------------------------------------------------------------

**Acuan publik utama:** halaman SIM Faskes DoctorTool dan halaman produk
DT Care/DT Hub. Dokumen ini merupakan rancangan kebutuhan awal yang
harus divalidasi bersama pengguna klinik dan tim implementasi sebelum
dijadikan spesifikasi final.
