-- Database latihan fundamental SQL.
-- Aman dijalankan berulang dan tidak menyentuh database simfaskes.
DROP DATABASE IF EXISTS latihan_klinik;
CREATE DATABASE latihan_klinik CHARACTER SET utf8mb4;
USE latihan_klinik;

CREATE TABLE poli (
  id    INT PRIMARY KEY AUTO_INCREMENT,
  kode  VARCHAR(10)  NOT NULL UNIQUE,
  nama  VARCHAR(100) NOT NULL,
  tarif DECIMAL(12,2) NOT NULL
);

CREATE TABLE dokter (
  id      INT PRIMARY KEY AUTO_INCREMENT,
  nama    VARCHAR(100) NOT NULL,
  poli_id INT NOT NULL,
  FOREIGN KEY (poli_id) REFERENCES poli(id)
);

CREATE TABLE pasien (
  id            INT PRIMARY KEY AUTO_INCREMENT,
  no_rm         VARCHAR(10)  NOT NULL UNIQUE,
  nama          VARCHAR(100) NOT NULL,
  kota          VARCHAR(50)  NULL,
  tanggal_lahir DATE NOT NULL
);

CREATE TABLE kunjungan (
  id        INT PRIMARY KEY AUTO_INCREMENT,
  pasien_id INT NOT NULL,
  dokter_id INT NOT NULL,
  tanggal   DATE NOT NULL,
  status    VARCHAR(20) NOT NULL,
  biaya     DECIMAL(12,2) NOT NULL,
  FOREIGN KEY (pasien_id) REFERENCES pasien(id),
  FOREIGN KEY (dokter_id) REFERENCES dokter(id)
);

INSERT INTO poli (kode, nama, tarif) VALUES
  ('UMUM', 'Poli Umum', 75000),
  ('GIGI', 'Poli Gigi', 120000),
  ('KIA',  'Poli KIA',  90000),
  ('MATA', 'Poli Mata', 100000);

INSERT INTO dokter (nama, poli_id) VALUES
  ('dr. Rania',  1),
  ('dr. Bagas',  1),
  ('drg. Salsa', 2),
  ('dr. Maya',   3),
  ('dr. Yoga',   3);

INSERT INTO pasien (no_rm, nama, kota, tanggal_lahir) VALUES
  ('RM-001', 'Budi Santoso',  'Jakarta', '1985-03-12'),
  ('RM-002', 'Siti Aminah',   'Bogor',   '1990-07-15'),
  ('RM-003', 'Rizky Hidayat', 'Jakarta', '1998-09-22'),
  ('RM-004', 'Dewi Lestari',  'Depok',   '1992-04-21'),
  ('RM-005', 'Agus Setiawan', NULL,      '1976-01-01'),
  ('RM-006', 'Nadia Putri',   'Bogor',   '2001-12-08');

INSERT INTO kunjungan (pasien_id, dokter_id, tanggal, status, biaya) VALUES
  (1, 1, '2026-10-05', 'SELESAI', 75000),
  (2, 3, '2026-10-05', 'SELESAI', 300000),
  (1, 2, '2026-10-19', 'SELESAI', 160000),
  (3, 1, '2026-11-02', 'SELESAI', 75000),
  (4, 4, '2026-11-02', 'SELESAI', 90000),
  (2, 3, '2026-11-09', 'BATAL',   0),
  (1, 1, '2026-11-16', 'SELESAI', 120000),
  (5, 3, '2026-11-16', 'SELESAI', 450000);
