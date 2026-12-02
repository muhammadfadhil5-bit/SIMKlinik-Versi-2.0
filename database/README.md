# Database SimFaskes

Paket ini adalah schema MySQL/MariaDB SimFaskes yang dapat diimpor dari phpMyAdmin ketika membuat instalasi klinik atau apotek baru.

## Urutan import

1. Import `00_buat_database_simfaskes.sql` untuk membuat database kosong bernama `simfaskes`.
2. Pilih database `simfaskes` di phpMyAdmin.
3. Import `01_simfaskes_schema.sql` untuk membuat seluruh tabel, foreign key, index, dan riwayat migration.
4. Ubah connection string backend untuk menunjuk ke database tersebut.
5. Jalankan backend. Seeder aplikasi akan menyiapkan data awal yang memang menjadi tanggung jawab backend.

`01_simfaskes_schema.sql` dihasilkan dari migration Entity Framework. Jangan mengedit struktur tabel langsung di SQL; buat migration C# baru lalu hasilkan ulang schema agar sumber kode dan SQL selalu konsisten.

File schema ini tidak membawa pasien, rekam medis, transaksi, token, atau data klinik lama. Dengan begitu file aman dijadikan template instalasi outlet baru.
