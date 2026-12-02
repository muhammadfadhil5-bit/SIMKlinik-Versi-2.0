CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
    `MigrationId` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `ProductVersion` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK___EFMigrationsHistory` PRIMARY KEY (`MigrationId`)
) CHARACTER SET=utf8mb4;

START TRANSACTION;
ALTER DATABASE CHARACTER SET utf8mb4;

CREATE TABLE `AspNetRoles` (
    `Id` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(256) CHARACTER SET utf8mb4 NULL,
    `NormalizedName` varchar(256) CHARACTER SET utf8mb4 NULL,
    `ConcurrencyStamp` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AspNetRoles` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `facility` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `Kode` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Alamat` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_facility` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetRoleClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RoleId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `ClaimType` longtext CHARACTER SET utf8mb4 NULL,
    `ClaimValue` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AspNetRoleClaims` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetRoleClaims_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetUsers` (
    `Id` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `NamaLengkap` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `FacilityId` int NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    `UserName` varchar(256) CHARACTER SET utf8mb4 NULL,
    `NormalizedUserName` varchar(256) CHARACTER SET utf8mb4 NULL,
    `Email` varchar(256) CHARACTER SET utf8mb4 NULL,
    `NormalizedEmail` varchar(256) CHARACTER SET utf8mb4 NULL,
    `EmailConfirmed` tinyint(1) NOT NULL,
    `PasswordHash` longtext CHARACTER SET utf8mb4 NULL,
    `SecurityStamp` longtext CHARACTER SET utf8mb4 NULL,
    `ConcurrencyStamp` longtext CHARACTER SET utf8mb4 NULL,
    `PhoneNumber` longtext CHARACTER SET utf8mb4 NULL,
    `PhoneNumberConfirmed` tinyint(1) NOT NULL,
    `TwoFactorEnabled` tinyint(1) NOT NULL,
    `LockoutEnd` datetime(6) NULL,
    `LockoutEnabled` tinyint(1) NOT NULL,
    `AccessFailedCount` int NOT NULL,
    CONSTRAINT `PK_AspNetUsers` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetUsers_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `poli` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_poli` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_poli_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetUserClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `ClaimType` longtext CHARACTER SET utf8mb4 NULL,
    `ClaimValue` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AspNetUserClaims` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetUserClaims_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetUserLogins` (
    `LoginProvider` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `ProviderKey` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `ProviderDisplayName` longtext CHARACTER SET utf8mb4 NULL,
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_AspNetUserLogins` PRIMARY KEY (`LoginProvider`, `ProviderKey`),
    CONSTRAINT `FK_AspNetUserLogins_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetUserRoles` (
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `RoleId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_AspNetUserRoles` PRIMARY KEY (`UserId`, `RoleId`),
    CONSTRAINT `FK_AspNetUserRoles_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_AspNetUserRoles_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `AspNetUserTokens` (
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `LoginProvider` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `Name` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `Value` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_AspNetUserTokens` PRIMARY KEY (`UserId`, `LoginProvider`, `Name`),
    CONSTRAINT `FK_AspNetUserTokens_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

INSERT INTO `facility` (`Id`, `Aktif`, `Alamat`, `Kode`, `Nama`)
VALUES (1, TRUE, NULL, 'KLINIK01', 'Klinik SimFaskes');

INSERT INTO `poli` (`Id`, `Aktif`, `FacilityId`, `Kode`, `Nama`)
VALUES (1, TRUE, 1, 'UMUM', 'Poli Umum'),
(2, TRUE, 1, 'GIGI', 'Poli Gigi'),
(3, TRUE, 1, 'KIA', 'Poli KIA');

CREATE INDEX `IX_AspNetRoleClaims_RoleId` ON `AspNetRoleClaims` (`RoleId`);

CREATE UNIQUE INDEX `RoleNameIndex` ON `AspNetRoles` (`NormalizedName`);

CREATE INDEX `IX_AspNetUserClaims_UserId` ON `AspNetUserClaims` (`UserId`);

CREATE INDEX `IX_AspNetUserLogins_UserId` ON `AspNetUserLogins` (`UserId`);

CREATE INDEX `IX_AspNetUserRoles_RoleId` ON `AspNetUserRoles` (`RoleId`);

CREATE INDEX `EmailIndex` ON `AspNetUsers` (`NormalizedEmail`);

CREATE INDEX `IX_AspNetUsers_FacilityId` ON `AspNetUsers` (`FacilityId`);

CREATE UNIQUE INDEX `UserNameIndex` ON `AspNetUsers` (`NormalizedUserName`);

CREATE UNIQUE INDEX `IX_facility_Kode` ON `facility` (`Kode`);

CREATE UNIQUE INDEX `IX_poli_FacilityId_Kode` ON `poli` (`FacilityId`, `Kode`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261117150434_InitialCreate', '9.0.23');

ALTER TABLE `poli` ADD `Deskripsi` varchar(500) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `poli` ADD `Prefix` varchar(1) CHARACTER SET utf8mb4 NOT NULL DEFAULT '';

ALTER TABLE `poli` ADD `Tarif` decimal(12,2) NOT NULL DEFAULT 0.0;

UPDATE `poli` SET `Deskripsi` = 'Pemeriksaan keluhan sehari-hari, kontrol rutin, dan surat keterangan sehat.', `Prefix` = 'A', `Tarif` = 75000.0
WHERE `Id` = 1;
SELECT ROW_COUNT();


UPDATE `poli` SET `Deskripsi` = 'Pemeriksaan gigi, penambalan, pembersihan karang, dan cabut gigi.', `Prefix` = 'B', `Tarif` = 120000.0
WHERE `Id` = 2;
SELECT ROW_COUNT();


UPDATE `poli` SET `Deskripsi` = 'Layanan ibu hamil, tumbuh kembang anak, dan imunisasi.', `Prefix` = 'C', `Tarif` = 90000.0
WHERE `Id` = 3;
SELECT ROW_COUNT();


CREATE UNIQUE INDEX `IX_poli_FacilityId_Prefix` ON `poli` (`FacilityId`, `Prefix`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261118164530_TambahDetailPoli', '9.0.23');

CREATE TABLE `antrean_counter` (
    `FacilityId` int NOT NULL,
    `PoliId` int NOT NULL,
    `Tanggal` date NOT NULL,
    `NomorTerakhir` int NOT NULL,
    CONSTRAINT `PK_antrean_counter` PRIMARY KEY (`FacilityId`, `PoliId`, `Tanggal`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `dokter` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `NomorStr` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Spesialisasi` varchar(100) CHARACTER SET utf8mb4 NULL,
    `PoliId` int NOT NULL,
    `NoHp` varchar(20) CHARACTER SET utf8mb4 NULL,
    `UserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `HariPraktik` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `JamPraktik` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_dokter` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_dokter_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_dokter_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_dokter_poli_PoliId` FOREIGN KEY (`PoliId`) REFERENCES `poli` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pasien` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `NoRm` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Nik` varchar(16) CHARACTER SET utf8mb4 NOT NULL,
    `TanggalLahir` date NOT NULL,
    `NoHp` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Alergi` varchar(200) CHARACTER SET utf8mb4 NULL,
    `DibuatPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_pasien` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pasien_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `kunjungan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `PasienId` int NOT NULL,
    `PoliId` int NOT NULL,
    `DokterId` int NOT NULL,
    `Tanggal` date NOT NULL,
    `NomorUrut` int NOT NULL,
    `NomorAntrean` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Keluhan` varchar(500) CHARACTER SET utf8mb4 NULL,
    `JamJanji` varchar(5) CHARACTER SET utf8mb4 NULL,
    `MetodeBayar` varchar(50) CHARACTER SET utf8mb4 NULL,
    `DibuatPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_kunjungan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_kunjungan_dokter_DokterId` FOREIGN KEY (`DokterId`) REFERENCES `dokter` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_kunjungan_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_kunjungan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_kunjungan_poli_PoliId` FOREIGN KEY (`PoliId`) REFERENCES `poli` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `kunjungan_riwayat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `KunjunganId` int NOT NULL,
    `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_kunjungan_riwayat` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_kunjungan_riwayat_kunjungan_KunjunganId` FOREIGN KEY (`KunjunganId`) REFERENCES `kunjungan` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

INSERT INTO `dokter` (`Id`, `Aktif`, `FacilityId`, `HariPraktik`, `JamPraktik`, `Nama`, `NoHp`, `NomorStr`, `PoliId`, `Spesialisasi`, `UserId`)
VALUES (1, TRUE, 1, '1,2,3,4,5', '08.00,08.30,09.00,09.30,10.00,10.30,11.00', 'dr. Rania Maheswari', NULL, 'STR-DEMO-0001', 1, 'Dokter Umum', NULL),
(2, TRUE, 1, '1,3,5,6', '13.00,13.30,14.00,14.30,15.00,15.30', 'dr. Bagas Pratama', NULL, 'STR-DEMO-0002', 1, 'Dokter Umum', NULL),
(3, TRUE, 1, '1,2,4,6', '09.00,09.45,10.30,11.15,13.00,13.45', 'drg. Salsa Nirmala', NULL, 'STR-DEMO-0003', 2, 'Dokter Gigi', NULL),
(4, TRUE, 1, '3,5', '14.00,14.45,15.30,16.15', 'drg. Yoga Ardiansyah', NULL, 'STR-DEMO-0004', 2, 'Dokter Gigi', NULL),
(5, TRUE, 1, '2,4', '09.00,09.30,10.00,10.30,11.00', 'dr. Maya Kusuma, Sp.OG', NULL, 'STR-DEMO-0005', 3, 'Spesialis Kandungan', NULL),
(6, TRUE, 1, '1,3,5', '10.00,10.30,11.00,11.30,13.00', 'dr. Dimas Wicaksono, Sp.A', NULL, 'STR-DEMO-0006', 3, 'Spesialis Anak', NULL);

CREATE UNIQUE INDEX `IX_dokter_FacilityId_NomorStr` ON `dokter` (`FacilityId`, `NomorStr`);

CREATE INDEX `IX_dokter_PoliId` ON `dokter` (`PoliId`);

CREATE INDEX `IX_dokter_UserId` ON `dokter` (`UserId`);

CREATE INDEX `IX_kunjungan_DokterId` ON `kunjungan` (`DokterId`);

CREATE UNIQUE INDEX `IX_kunjungan_FacilityId_Tanggal_NomorAntrean` ON `kunjungan` (`FacilityId`, `Tanggal`, `NomorAntrean`);

CREATE INDEX `IX_kunjungan_FacilityId_Tanggal_Status` ON `kunjungan` (`FacilityId`, `Tanggal`, `Status`);

CREATE INDEX `IX_kunjungan_PasienId` ON `kunjungan` (`PasienId`);

CREATE INDEX `IX_kunjungan_PoliId` ON `kunjungan` (`PoliId`);

CREATE INDEX `IX_kunjungan_riwayat_KunjunganId` ON `kunjungan_riwayat` (`KunjunganId`);

CREATE INDEX `IX_pasien_FacilityId_Nama` ON `pasien` (`FacilityId`, `Nama`);

CREATE UNIQUE INDEX `IX_pasien_FacilityId_Nik` ON `pasien` (`FacilityId`, `Nik`);

CREATE UNIQUE INDEX `IX_pasien_FacilityId_NoRm` ON `pasien` (`FacilityId`, `NoRm`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261118165927_TambahKunjungan', '9.0.23');

CREATE TABLE `obat_apotek` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Kategori` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Satuan` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Stok` int NOT NULL,
    `Deskripsi` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_obat_apotek` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_obat_apotek_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pesanan_apotek` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `NamaPembeli` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `NoHp` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Metode` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Alamat` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Kecamatan` varchar(100) CHARACTER SET utf8mb4 NULL,
    `JarakKm` decimal(6,1) NULL,
    `Subtotal` decimal(12,2) NOT NULL,
    `Ongkir` decimal(12,2) NOT NULL,
    `Total` decimal(12,2) NOT NULL,
    `MetodeBayar` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `FileResep` varchar(255) CHARACTER SET utf8mb4 NULL,
    `Catatan` varchar(500) CHARACTER SET utf8mb4 NULL,
    `CatatanApoteker` varchar(500) CHARACTER SET utf8mb4 NULL,
    `DibuatPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_pesanan_apotek` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pesanan_apotek_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pesanan_apotek_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `PesananId` int NOT NULL,
    `ObatId` int NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Jumlah` int NOT NULL,
    CONSTRAINT `PK_pesanan_apotek_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pesanan_apotek_item_obat_apotek_ObatId` FOREIGN KEY (`ObatId`) REFERENCES `obat_apotek` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_pesanan_apotek_item_pesanan_apotek_PesananId` FOREIGN KEY (`PesananId`) REFERENCES `pesanan_apotek` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pesanan_apotek_riwayat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `PesananId` int NOT NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_pesanan_apotek_riwayat` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pesanan_apotek_riwayat_pesanan_apotek_PesananId` FOREIGN KEY (`PesananId`) REFERENCES `pesanan_apotek` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_obat_apotek_FacilityId_Nama` ON `obat_apotek` (`FacilityId`, `Nama`);

CREATE INDEX `IX_pesanan_apotek_FacilityId_Status` ON `pesanan_apotek` (`FacilityId`, `Status`);

CREATE UNIQUE INDEX `IX_pesanan_apotek_Kode` ON `pesanan_apotek` (`Kode`);

CREATE INDEX `IX_pesanan_apotek_item_ObatId` ON `pesanan_apotek_item` (`ObatId`);

CREATE INDEX `IX_pesanan_apotek_item_PesananId` ON `pesanan_apotek_item` (`PesananId`);

CREATE INDEX `IX_pesanan_apotek_riwayat_PesananId` ON `pesanan_apotek_riwayat` (`PesananId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261122110605_TambahApotek', '9.0.23');

CREATE TABLE `kunjungan_detail` (
    `KunjunganId` int NOT NULL,
    `Data` longtext CHARACTER SET utf8mb4 NOT NULL,
    `DiubahPada` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_kunjungan_detail` PRIMARY KEY (`KunjunganId`),
    CONSTRAINT `FK_kunjungan_detail_kunjungan_KunjunganId` FOREIGN KEY (`KunjunganId`) REFERENCES `kunjungan` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `obat_klinik` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Satuan` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Stok` int NOT NULL,
    `Batch` varchar(30) CHARACTER SET utf8mb4 NULL,
    `Kedaluwarsa` varchar(7) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_obat_klinik` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_obat_klinik_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pembayaran` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `KunjunganId` int NOT NULL,
    `FacilityId` int NOT NULL,
    `Tanggal` date NOT NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `MetodeBayar` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Konsultasi` decimal(12,2) NOT NULL,
    `Lab` decimal(12,2) NOT NULL,
    `Obat` decimal(12,2) NOT NULL,
    `TotalLayanan` decimal(12,2) NOT NULL,
    `DibayarPasien` decimal(12,2) NOT NULL,
    `DibayarPada` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_pembayaran` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pembayaran_kunjungan_KunjunganId` FOREIGN KEY (`KunjunganId`) REFERENCES `kunjungan` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pemeriksaan_lab` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Rujukan` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_pemeriksaan_lab` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pemeriksaan_lab_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pembayaran_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `PembayaranId` int NOT NULL,
    `Jenis` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Jumlah` int NOT NULL,
    CONSTRAINT `PK_pembayaran_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_pembayaran_item_pembayaran_PembayaranId` FOREIGN KEY (`PembayaranId`) REFERENCES `pembayaran` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_obat_klinik_FacilityId_Nama` ON `obat_klinik` (`FacilityId`, `Nama`);

CREATE INDEX `IX_pembayaran_FacilityId_Tanggal` ON `pembayaran` (`FacilityId`, `Tanggal`);

CREATE UNIQUE INDEX `IX_pembayaran_KunjunganId` ON `pembayaran` (`KunjunganId`);

CREATE INDEX `IX_pembayaran_item_PembayaranId` ON `pembayaran_item` (`PembayaranId`);

CREATE UNIQUE INDEX `IX_pemeriksaan_lab_FacilityId_Nama` ON `pemeriksaan_lab` (`FacilityId`, `Nama`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261125080608_PelayananKeDatabase', '9.0.23');

CREATE TABLE `sinkron_antrean` (
    `Id` varchar(32) CHARACTER SET utf8mb4 NOT NULL,
    `Jenis` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `Ringkasan` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `NilaiJuta` decimal(14,4) NOT NULL,
    `DibuatPada` datetime(6) NOT NULL,
    `TerkirimPada` datetime(6) NULL,
    CONSTRAINT `PK_sinkron_antrean` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_sinkron_antrean_TerkirimPada_DibuatPada` ON `sinkron_antrean` (`TerkirimPada`, `DibuatPada`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261127093224_AntreanSinkronOutlet', '9.0.23');

ALTER TABLE `sinkron_antrean` ADD `Dokter` varchar(150) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `sinkron_antrean` ADD `Kanal` varchar(20) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `sinkron_antrean` ADD `Penjamin` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `sinkron_antrean` ADD `Poli` varchar(100) CHARACTER SET utf8mb4 NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261127144812_SinkronDataTerstruktur', '9.0.23');

ALTER TABLE `sinkron_antrean` ADD `TanggalKunjungan` date NULL;

ALTER TABLE `poli` ADD `KodeTarifErp` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `Alamat` varchar(300) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `IhsNumber` varchar(20) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `JenisKelamin` varchar(1) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `KontakKeluargaHp` varchar(20) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `KontakKeluargaNama` varchar(150) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `NoBpjs` varchar(13) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `kunjungan` ADD `AsalRujukan` varchar(150) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `kunjungan` ADD `NoRujukan` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `kunjungan` ADD `NoSep` varchar(30) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `AspNetUsers` ADD `ErpUserId` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `AspNetUsers` ADD `WajibGantiPassword` tinyint(1) NOT NULL DEFAULT FALSE;

UPDATE `poli` SET `KodeTarifErp` = NULL
WHERE `Id` = 1;
SELECT ROW_COUNT();


UPDATE `poli` SET `KodeTarifErp` = NULL
WHERE `Id` = 2;
SELECT ROW_COUNT();


UPDATE `poli` SET `KodeTarifErp` = NULL
WHERE `Id` = 3;
SELECT ROW_COUNT();


CREATE UNIQUE INDEX `IX_AspNetUsers_ErpUserId` ON `AspNetUsers` (`ErpUserId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261127151345_AkunCloudTarifPendaftaran', '9.0.23');

CREATE TABLE `informed_consent` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `Tindakan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `PenjelasanRisiko` varchar(1000) CHARACTER SET utf8mb4 NOT NULL,
    `Keputusan` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `NamaPenandatangan` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Hubungan` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Saksi` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DokterNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_informed_consent` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_informed_consent_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `kamar` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `Kelas` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `TarifPerHari` decimal(12,2) NOT NULL,
    `JumlahBed` int NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_kamar` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `kunjungan_igd` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Tanggal` date NOT NULL,
    `Nomor` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Datang` datetime(6) NOT NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `CaraDatang` varchar(50) CHARACTER SET utf8mb4 NULL,
    `KeluhanUtama` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
    `Triase` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Tensi` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Nadi` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Napas` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Suhu` varchar(20) CHARACTER SET utf8mb4 NULL,
    `SpO2` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Gcs` varchar(20) CHARACTER SET utf8mb4 NULL,
    `WaktuTriase` datetime(6) NULL,
    `DokterId` int NULL,
    `Anamnesis` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Tindakan` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Terapi` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `DiagnosisKerja` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Disposisi` varchar(20) CHARACTER SET utf8mb4 NULL,
    `CatatanDisposisi` varchar(500) CHARACTER SET utf8mb4 NULL,
    `WaktuDisposisi` datetime(6) NULL,
    `RawatInapId` int NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Biaya` decimal(12,2) NOT NULL,
    `DibayarPasien` decimal(12,2) NOT NULL,
    `MetodeBayar` varchar(50) CHARACTER SET utf8mb4 NULL,
    `DibayarPada` datetime(6) NULL,
    CONSTRAINT `PK_kunjungan_igd` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_kunjungan_igd_dokter_DokterId` FOREIGN KEY (`DokterId`) REFERENCES `dokter` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_kunjungan_igd_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `mutasi_stok` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `ObatKlinikId` int NOT NULL,
    `Jenis` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `StokSesudah` int NOT NULL,
    `Keterangan` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_mutasi_stok` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_mutasi_stok_obat_klinik_ObatKlinikId` FOREIGN KEY (`ObatKlinikId`) REFERENCES `obat_klinik` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `rawat_inap` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `PasienId` int NOT NULL,
    `KamarId` int NOT NULL,
    `NomorBed` int NOT NULL,
    `DokterId` int NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `AsalMasuk` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `KunjunganIgdId` int NULL,
    `DiagnosisMasuk` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Masuk` datetime(6) NOT NULL,
    `Keluar` datetime(6) NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `CaraPulang` varchar(50) CHARACTER SET utf8mb4 NULL,
    `DiagnosisAkhir` varchar(200) CHARACTER SET utf8mb4 NULL,
    `RingkasanPulang` varchar(2000) CHARACTER SET utf8mb4 NULL,
    `InstruksiPulang` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `BiayaKamar` decimal(12,2) NOT NULL,
    `BiayaVisite` decimal(12,2) NOT NULL,
    `Total` decimal(12,2) NOT NULL,
    `DibayarPasien` decimal(12,2) NOT NULL,
    `MetodeBayar` varchar(50) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_rawat_inap` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_rawat_inap_dokter_DokterId` FOREIGN KEY (`DokterId`) REFERENCES `dokter` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_rawat_inap_kamar_KamarId` FOREIGN KEY (`KamarId`) REFERENCES `kamar` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_rawat_inap_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `catatan_inap` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `RawatInapId` int NOT NULL,
    `Jenis` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Profesi` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Subjektif` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Objektif` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Asesmen` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Rencana` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Instruksi` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Keterangan` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_catatan_inap` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_catatan_inap_rawat_inap_RawatInapId` FOREIGN KEY (`RawatInapId`) REFERENCES `rawat_inap` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_catatan_inap_RawatInapId` ON `catatan_inap` (`RawatInapId`);

CREATE INDEX `IX_informed_consent_Konteks_RefId` ON `informed_consent` (`Konteks`, `RefId`);

CREATE INDEX `IX_informed_consent_PasienId` ON `informed_consent` (`PasienId`);

CREATE UNIQUE INDEX `IX_kamar_FacilityId_Kode` ON `kamar` (`FacilityId`, `Kode`);

CREATE INDEX `IX_kunjungan_igd_DokterId` ON `kunjungan_igd` (`DokterId`);

CREATE UNIQUE INDEX `IX_kunjungan_igd_FacilityId_Tanggal_Nomor` ON `kunjungan_igd` (`FacilityId`, `Tanggal`, `Nomor`);

CREATE INDEX `IX_kunjungan_igd_PasienId` ON `kunjungan_igd` (`PasienId`);

CREATE INDEX `IX_mutasi_stok_FacilityId_Waktu` ON `mutasi_stok` (`FacilityId`, `Waktu`);

CREATE INDEX `IX_mutasi_stok_ObatKlinikId` ON `mutasi_stok` (`ObatKlinikId`);

CREATE INDEX `IX_rawat_inap_DokterId` ON `rawat_inap` (`DokterId`);

CREATE UNIQUE INDEX `IX_rawat_inap_FacilityId_Nomor` ON `rawat_inap` (`FacilityId`, `Nomor`);

CREATE INDEX `IX_rawat_inap_FacilityId_Status` ON `rawat_inap` (`FacilityId`, `Status`);

CREATE INDEX `IX_rawat_inap_KamarId` ON `rawat_inap` (`KamarId`);

CREATE INDEX `IX_rawat_inap_PasienId` ON `rawat_inap` (`PasienId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261127154231_LayananLanjutanIgdRawatInap', '9.0.23');

CREATE TABLE `penjualan_apotek` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Total` decimal(12,2) NOT NULL,
    `MetodeBayar` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Dibayar` decimal(12,2) NOT NULL,
    `Kembalian` decimal(12,2) NOT NULL,
    `NamaPembeli` varchar(150) CHARACTER SET utf8mb4 NULL,
    `NoResep` varchar(50) CHARACTER SET utf8mb4 NULL,
    `DokterPenulis` varchar(150) CHARACTER SET utf8mb4 NULL,
    `NamaPasien` varchar(150) CHARACTER SET utf8mb4 NULL,
    `AlamatPasien` varchar(300) CHARACTER SET utf8mb4 NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_penjualan_apotek` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `register_narkotika` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `ObatApotekId` int NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Jenis` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `Saldo` int NOT NULL,
    `NoDokumen` varchar(50) CHARACTER SET utf8mb4 NULL,
    `Dokter` varchar(150) CHARACTER SET utf8mb4 NULL,
    `NamaPasien` varchar(150) CHARACTER SET utf8mb4 NULL,
    `AlamatPasien` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Keterangan` varchar(200) CHARACTER SET utf8mb4 NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_register_narkotika` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_register_narkotika_obat_apotek_ObatApotekId` FOREIGN KEY (`ObatApotekId`) REFERENCES `obat_apotek` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `penjualan_apotek_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `PenjualanId` int NOT NULL,
    `ObatId` int NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Kategori` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Jumlah` int NOT NULL,
    CONSTRAINT `PK_penjualan_apotek_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_penjualan_apotek_item_obat_apotek_ObatId` FOREIGN KEY (`ObatId`) REFERENCES `obat_apotek` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_penjualan_apotek_item_penjualan_apotek_PenjualanId` FOREIGN KEY (`PenjualanId`) REFERENCES `penjualan_apotek` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_penjualan_apotek_FacilityId_Nomor` ON `penjualan_apotek` (`FacilityId`, `Nomor`);

CREATE INDEX `IX_penjualan_apotek_FacilityId_Waktu` ON `penjualan_apotek` (`FacilityId`, `Waktu`);

CREATE INDEX `IX_penjualan_apotek_item_ObatId` ON `penjualan_apotek_item` (`ObatId`);

CREATE INDEX `IX_penjualan_apotek_item_PenjualanId` ON `penjualan_apotek_item` (`PenjualanId`);

CREATE INDEX `IX_register_narkotika_FacilityId_ObatApotekId_Waktu` ON `register_narkotika` (`FacilityId`, `ObatApotekId`, `Waktu`);

CREATE INDEX `IX_register_narkotika_ObatApotekId` ON `register_narkotika` (`ObatApotekId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261127155445_ApotekKasirRegisterNarkotika', '9.0.23');

ALTER TABLE `pasien` MODIFY COLUMN `Nik` varchar(16) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pasien` ADD `DataBelumLengkap` tinyint(1) NOT NULL DEFAULT FALSE;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129083903_PasienDaruratIgd', '9.0.23');

ALTER TABLE `pasien` ADD `DigabungKePasienId` int NULL;

ALTER TABLE `pasien` ADD `DigabungPada` datetime(6) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129084850_GabungPasien', '9.0.23');

ALTER TABLE `kunjungan` ADD `KodeBooking` varchar(10) CHARACTER SET utf8mb4 NULL;

CREATE UNIQUE INDEX `IX_kunjungan_FacilityId_KodeBooking` ON `kunjungan` (`FacilityId`, `KodeBooking`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129090509_ReservasiKodeBooking', '9.0.23');

ALTER TABLE `rawat_inap` ADD `KunjunganRawatJalanId` int NULL;

ALTER TABLE `pembayaran` ADD `Tindakan` decimal(12,2) NOT NULL DEFAULT 0.0;

CREATE TABLE `tindakan_medis` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_tindakan_medis` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_tindakan_medis_facility_FacilityId` FOREIGN KEY (`FacilityId`) REFERENCES `facility` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_tindakan_medis_FacilityId_Nama` ON `tindakan_medis` (`FacilityId`, `Nama`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129093029_TindakanMedisRawatInapPoli', '9.0.23');

CREATE TABLE `catatan_igd` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `KunjunganIgdId` int NOT NULL,
    `Profesi` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Tensi` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Nadi` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Napas` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Suhu` varchar(20) CHARACTER SET utf8mb4 NULL,
    `SpO2` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Gcs` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Tindakan` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Keterangan` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_catatan_igd` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_catatan_igd_kunjungan_igd_KunjunganIgdId` FOREIGN KEY (`KunjunganIgdId`) REFERENCES `kunjungan_igd` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_catatan_igd_KunjunganIgdId` ON `catatan_igd` (`KunjunganIgdId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129100338_CatatanKeperawatanIgd', '9.0.23');

ALTER TABLE `rawat_inap` ADD `BiayaObat` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kunjungan_igd` ADD `BiayaObat` decimal(12,2) NOT NULL DEFAULT 0.0;

CREATE TABLE `resep_layanan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `PasienId` int NOT NULL,
    `ObatKlinikId` int NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `Aturan` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Status` varchar(15) CHARACTER SET utf8mb4 NOT NULL,
    `PeringatanAlergi` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DimintaOleh` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DimintaPada` datetime(6) NOT NULL,
    `DiprosesOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DiprosesPada` datetime(6) NULL,
    `AlasanBatal` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_resep_layanan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_resep_layanan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_resep_layanan_FacilityId_Konteks_RefId` ON `resep_layanan` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_resep_layanan_FacilityId_Status` ON `resep_layanan` (`FacilityId`, `Status`);

CREATE INDEX `IX_resep_layanan_PasienId` ON `resep_layanan` (`PasienId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129101050_ResepIgdRawatInap', '9.0.23');

ALTER TABLE `AspNetUsers` ADD `PasswordDiresetOleh` longtext CHARACTER SET utf8mb4 NULL;

ALTER TABLE `AspNetUsers` ADD `PasswordDiresetPada` datetime(6) NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129125239_JejakResetPassword', '9.0.23');

ALTER TABLE `rawat_inap` ADD `DibayarPada` datetime(6) NULL;

CREATE TABLE `audit_log` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Modul` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Objek` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `Kolom` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NilaiLama` varchar(200) CHARACTER SET utf8mb4 NULL,
    `NilaiBaru` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `KoreksiId` int NULL,
    CONSTRAINT `PK_audit_log` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `koreksi_pembayaran` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `Jenis` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `MetodeBaru` varchar(50) CHARACTER SET utf8mb4 NULL,
    `PenjaminBaru` varchar(50) CHARACTER SET utf8mb4 NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `NamaPasien` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `MetodeSebelum` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NilaiDibayar` decimal(12,2) NOT NULL,
    `Status` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `DiajukanOleh` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DiajukanOlehId` longtext CHARACTER SET utf8mb4 NULL,
    `DiajukanPada` datetime(6) NOT NULL,
    `DiputuskanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DiputuskanPada` datetime(6) NULL,
    `CatatanKeputusan` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_koreksi_pembayaran` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_audit_log_FacilityId_Konteks_RefId` ON `audit_log` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_audit_log_FacilityId_Waktu` ON `audit_log` (`FacilityId`, `Waktu`);

CREATE INDEX `IX_koreksi_pembayaran_FacilityId_Konteks_RefId` ON `koreksi_pembayaran` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_koreksi_pembayaran_FacilityId_Status` ON `koreksi_pembayaran` (`FacilityId`, `Status`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129140437_KoreksiKasirAuditLog', '9.0.23');

ALTER TABLE `obat_klinik` ADD `KodePusat` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `obat_apotek` ADD `KodePusat` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `facility` ADD `Telepon` varchar(30) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `dokter` ADD `KodePusat` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `dokter` ADD `Nik` varchar(16) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `dokter` ADD `NomorSip` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `AspNetUsers` ADD `ResetPusatTerakhir` longtext CHARACTER SET utf8mb4 NULL;

CREATE TABLE `jadwal_praktik` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `DokterId` int NOT NULL,
    `PoliId` int NOT NULL,
    `Hari` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Slot` varchar(400) CHARACTER SET utf8mb4 NOT NULL,
    `JamMulai` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `JamSelesai` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `LamaSlotMenit` int NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_jadwal_praktik` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_jadwal_praktik_dokter_DokterId` FOREIGN KEY (`DokterId`) REFERENCES `dokter` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_jadwal_praktik_poli_PoliId` FOREIGN KEY (`PoliId`) REFERENCES `poli` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `pengaturan_cetak` (
    `FacilityId` int NOT NULL,
    `LebarStrukMm` int NOT NULL,
    `UkuranLabel` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `KopStruk` varchar(300) CHARACTER SET utf8mb4 NULL,
    `CatatanKaki` varchar(300) CHARACTER SET utf8mb4 NULL,
    `CetakOtomatis` tinyint(1) NOT NULL,
    CONSTRAINT `PK_pengaturan_cetak` PRIMARY KEY (`FacilityId`)
) CHARACTER SET=utf8mb4;

UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 1;
SELECT ROW_COUNT();


UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 2;
SELECT ROW_COUNT();


UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 3;
SELECT ROW_COUNT();


UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 4;
SELECT ROW_COUNT();


UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 5;
SELECT ROW_COUNT();


UPDATE `dokter` SET `KodePusat` = NULL, `Nik` = NULL, `NomorSip` = NULL
WHERE `Id` = 6;
SELECT ROW_COUNT();


UPDATE `facility` SET `Telepon` = NULL
WHERE `Id` = 1;
SELECT ROW_COUNT();


CREATE INDEX `IX_dokter_FacilityId_KodePusat` ON `dokter` (`FacilityId`, `KodePusat`);

CREATE INDEX `IX_jadwal_praktik_DokterId` ON `jadwal_praktik` (`DokterId`);

CREATE INDEX `IX_jadwal_praktik_FacilityId_DokterId` ON `jadwal_praktik` (`FacilityId`, `DokterId`);

CREATE INDEX `IX_jadwal_praktik_PoliId` ON `jadwal_praktik` (`PoliId`);


INSERT INTO jadwal_praktik (FacilityId, DokterId, PoliId, Hari, Slot, JamMulai, JamSelesai, LamaSlotMenit, Aktif)
SELECT d.FacilityId, d.Id, d.PoliId, d.HariPraktik, d.JamPraktik,
       SUBSTRING_INDEX(d.JamPraktik, ',', 1),
       DATE_FORMAT(ADDTIME(STR_TO_DATE(REPLACE(SUBSTRING_INDEX(d.JamPraktik, ',', -1), '.', ':'), '%H:%i'), '00:30:00'), '%H.%i'),
       30, d.Aktif
FROM dokter d
WHERE d.PoliId IS NOT NULL AND d.HariPraktik <> '' AND d.JamPraktik <> '';

ALTER TABLE `dokter` DROP FOREIGN KEY `FK_dokter_poli_PoliId`;

ALTER TABLE `dokter` DROP INDEX `IX_dokter_PoliId`;

ALTER TABLE `dokter` DROP COLUMN `HariPraktik`;

ALTER TABLE `dokter` DROP COLUMN `JamPraktik`;

ALTER TABLE `dokter` DROP COLUMN `PoliId`;

UPDATE AspNetRoles SET Name = 'Admin', NormalizedName = 'ADMIN' WHERE NormalizedName = 'SUPERADMIN' AND NOT EXISTS (SELECT 1 FROM (SELECT Id FROM AspNetRoles WHERE NormalizedName = 'ADMIN') x);

UPDATE AspNetUsers SET UserName = 'admin', NormalizedUserName = 'ADMIN', NamaLengkap = 'Admin Klinik' WHERE NormalizedUserName = 'SUPERADMIN' AND NOT EXISTS (SELECT 1 FROM (SELECT Id FROM AspNetUsers WHERE NormalizedUserName = 'ADMIN') x);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129155437_AdminCabangMasterPusat', '9.0.23');

ALTER TABLE `sinkron_antrean` ADD `Payload` longtext CHARACTER SET utf8mb4 NULL;

ALTER TABLE `sinkron_antrean` ADD `Percobaan` int NOT NULL DEFAULT 0;

ALTER TABLE `pesanan_apotek_item` ADD `NoBatch` varchar(200) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `penjualan_apotek` ADD `Diskon` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `penjualan_apotek` ADD `Promo` varchar(150) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `penjualan_apotek` ADD `Subtotal` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `pembayaran` ADD `Diskon` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `pembayaran` ADD `Promo` varchar(150) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `obat_klinik` ADD `KategoriPusat` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `obat_apotek` ADD `KategoriPusat` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `mutasi_stok` MODIFY COLUMN `ObatKlinikId` int NULL;

ALTER TABLE `mutasi_stok` ADD `NoBatch` varchar(200) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `mutasi_stok` ADD `ObatApotekId` int NULL;

CREATE TABLE `log_sinkron` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Arah` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Tingkat` varchar(12) CHARACTER SET utf8mb4 NOT NULL,
    `Pesan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `Detail` varchar(2000) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_log_sinkron` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `promo_pusat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `KodePusat` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Kode` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Deskripsi` varchar(300) CHARACTER SET utf8mb4 NULL,
    `BerlakuUntuk` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `JenisDiskon` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `NilaiDiskon` decimal(12,2) NOT NULL,
    `HargaPaket` decimal(12,2) NOT NULL,
    `MinimalBelanja` decimal(12,2) NOT NULL,
    `MaksimalDiskon` decimal(12,2) NOT NULL,
    `Mulai` date NULL,
    `Selesai` date NULL,
    `KodeObat` varchar(1000) CHARACTER SET utf8mb4 NOT NULL,
    `Kategori` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    `DiperbaruiPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_promo_pusat` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `status_sinkron_lokal` (
    `FacilityId` int NOT NULL,
    `MasterVersion` int NOT NULL,
    `TerakhirTarik` datetime(6) NULL,
    `TerakhirKirim` datetime(6) NULL,
    CONSTRAINT `PK_status_sinkron_lokal` PRIMARY KEY (`FacilityId`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `stok_batch` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `ObatKlinikId` int NULL,
    `ObatApotekId` int NULL,
    `NoBatch` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Kedaluwarsa` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Sisa` int NOT NULL,
    `DiterimaPada` datetime(6) NOT NULL,
    `Sumber` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_stok_batch` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_stok_batch_obat_apotek_ObatApotekId` FOREIGN KEY (`ObatApotekId`) REFERENCES `obat_apotek` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_stok_batch_obat_klinik_ObatKlinikId` FOREIGN KEY (`ObatKlinikId`) REFERENCES `obat_klinik` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `transfer_masuk` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `KodePusat` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Nomor` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `DibuatPusatPada` varchar(20) CHARACTER SET utf8mb4 NULL,
    `DibuatOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `CatatanPusat` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `DiterimaCabangPada` datetime(6) NOT NULL,
    `DikonfirmasiPada` datetime(6) NULL,
    `DikonfirmasiOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `CatatanPenerimaan` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_transfer_masuk` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `transfer_masuk_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `TransferMasukId` int NOT NULL,
    `KodeObat` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Satuan` varchar(30) CHARACTER SET utf8mb4 NULL,
    `NoBatch` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Kedaluwarsa` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `JumlahKirim` int NOT NULL,
    `JumlahDiterima` int NULL,
    `Catatan` varchar(200) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_transfer_masuk_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_transfer_masuk_item_transfer_masuk_TransferMasukId` FOREIGN KEY (`TransferMasukId`) REFERENCES `transfer_masuk` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_mutasi_stok_ObatApotekId` ON `mutasi_stok` (`ObatApotekId`);

CREATE INDEX `IX_log_sinkron_FacilityId_Id` ON `log_sinkron` (`FacilityId`, `Id`);

CREATE UNIQUE INDEX `IX_promo_pusat_FacilityId_KodePusat` ON `promo_pusat` (`FacilityId`, `KodePusat`);

CREATE INDEX `IX_stok_batch_FacilityId_ObatApotekId_NoBatch` ON `stok_batch` (`FacilityId`, `ObatApotekId`, `NoBatch`);

CREATE INDEX `IX_stok_batch_FacilityId_ObatKlinikId_NoBatch` ON `stok_batch` (`FacilityId`, `ObatKlinikId`, `NoBatch`);

CREATE INDEX `IX_stok_batch_ObatApotekId` ON `stok_batch` (`ObatApotekId`);

CREATE INDEX `IX_stok_batch_ObatKlinikId` ON `stok_batch` (`ObatKlinikId`);

CREATE UNIQUE INDEX `IX_transfer_masuk_FacilityId_KodePusat` ON `transfer_masuk` (`FacilityId`, `KodePusat`);

CREATE INDEX `IX_transfer_masuk_item_TransferMasukId` ON `transfer_masuk_item` (`TransferMasukId`);

ALTER TABLE `mutasi_stok` ADD CONSTRAINT `FK_mutasi_stok_obat_apotek_ObatApotekId` FOREIGN KEY (`ObatApotekId`) REFERENCES `obat_apotek` (`Id`) ON DELETE CASCADE;

INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
                SELECT FacilityId, Id, NULL, LEFT(COALESCE(NULLIF(TRIM(Batch), ''), 'STOK-AWAL'), 50), LEFT(NULLIF(TRIM(Kedaluwarsa), ''), 10), Stok, NOW(), 'STOK AWAL'
                FROM obat_klinik WHERE Stok > 0;

INSERT INTO stok_batch (FacilityId, ObatKlinikId, ObatApotekId, NoBatch, Kedaluwarsa, Sisa, DiterimaPada, Sumber)
                SELECT FacilityId, NULL, Id, 'STOK-AWAL', NULL, Stok, NOW(), 'STOK AWAL' FROM obat_apotek WHERE Stok > 0;

UPDATE penjualan_apotek SET Subtotal = Total WHERE Subtotal = 0;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129190054_SinkronRealtimePromoTransferBatch', '9.0.23');

ALTER TABLE `obat_klinik` ADD `StokMinimum` int NOT NULL DEFAULT 0;

ALTER TABLE `obat_apotek` ADD `StokMinimum` int NOT NULL DEFAULT 0;

CREATE TABLE `permintaan_stok` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `ObatKlinikId` int NULL,
    `ObatApotekId` int NULL,
    `KodeObat` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `Catatan` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `CatatanPusat` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DibuatPada` datetime(6) NOT NULL,
    `DiperbaruiPada` datetime(6) NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_permintaan_stok` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_permintaan_stok_FacilityId_Kode` ON `permintaan_stok` (`FacilityId`, `Kode`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130073150_StokMinimumPermintaanStok', '9.0.23');

ALTER TABLE `penjualan_apotek_item` ADD `Diretur` int NOT NULL DEFAULT 0;

ALTER TABLE `penjualan_apotek_item` ADD `NoBatch` varchar(200) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `penjualan_apotek_item` ADD `Racikan` varchar(60) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `penjualan_apotek` ADD `BiayaRacik` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `penjualan_apotek` ADD `ShiftId` int NULL;

CREATE TABLE `pengaturan_apotek` (
    `FacilityId` int NOT NULL,
    `PeringatanEdHari` int NOT NULL,
    `TarifRacik` decimal(12,2) NOT NULL,
    `KodeTarifRacik` varchar(30) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_pengaturan_apotek` PRIMARY KEY (`FacilityId`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `penjualan_racikan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `PenjualanId` int NOT NULL,
    `Nama` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Bentuk` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `JumlahBungkus` int NOT NULL,
    `TarifPerBungkus` decimal(12,2) NOT NULL,
    `BiayaRacik` decimal(12,2) NOT NULL,
    `AturanPakai` varchar(150) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_penjualan_racikan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_penjualan_racikan_penjualan_apotek_PenjualanId` FOREIGN KEY (`PenjualanId`) REFERENCES `penjualan_apotek` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `retur_penjualan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `PenjualanId` int NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `TotalRefund` decimal(12,2) NOT NULL,
    `MetodeBayar` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `ShiftId` int NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_retur_penjualan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_retur_penjualan_penjualan_apotek_PenjualanId` FOREIGN KEY (`PenjualanId`) REFERENCES `penjualan_apotek` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `retur_pusat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `OlehUserId` longtext CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_retur_pusat` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `shift_kasir` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `UserNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DibukaPada` datetime(6) NOT NULL,
    `ModalAwal` decimal(14,2) NOT NULL,
    `DitutupPada` datetime(6) NULL,
    `UangFisik` decimal(14,2) NULL,
    `TotalTunai` decimal(14,2) NOT NULL,
    `TotalQris` decimal(14,2) NOT NULL,
    `TotalDebit` decimal(14,2) NOT NULL,
    `ReturTunai` decimal(14,2) NOT NULL,
    `KasSeharusnya` decimal(14,2) NOT NULL,
    `Selisih` decimal(14,2) NOT NULL,
    `JumlahTransaksi` int NOT NULL,
    `Catatan` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_shift_kasir` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `sipnap_terkirim` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Bulan` varchar(7) CHARACTER SET utf8mb4 NOT NULL,
    `DikirimPada` datetime(6) NOT NULL,
    `Otomatis` tinyint(1) NOT NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NULL,
    `JumlahObat` int NOT NULL,
    CONSTRAINT `PK_sipnap_terkirim` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `retur_penjualan_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `ReturPenjualanId` int NOT NULL,
    `PenjualanItemId` int NOT NULL,
    `ObatId` int NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `Kondisi` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Refund` decimal(12,2) NOT NULL,
    `NoBatch` varchar(200) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_retur_penjualan_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_retur_penjualan_item_retur_penjualan_ReturPenjualanId` FOREIGN KEY (`ReturPenjualanId`) REFERENCES `retur_penjualan` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `retur_pusat_item` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `ReturPusatId` int NOT NULL,
    `ObatId` int NOT NULL,
    `KodeObat` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NamaObat` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `NoBatch` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `Kedaluwarsa` varchar(10) CHARACTER SET utf8mb4 NULL,
    `Jumlah` int NOT NULL,
    CONSTRAINT `PK_retur_pusat_item` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_retur_pusat_item_retur_pusat_ReturPusatId` FOREIGN KEY (`ReturPusatId`) REFERENCES `retur_pusat` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_penjualan_racikan_PenjualanId` ON `penjualan_racikan` (`PenjualanId`);

CREATE INDEX `IX_retur_penjualan_FacilityId_Waktu` ON `retur_penjualan` (`FacilityId`, `Waktu`);

CREATE INDEX `IX_retur_penjualan_PenjualanId` ON `retur_penjualan` (`PenjualanId`);

CREATE INDEX `IX_retur_penjualan_item_ReturPenjualanId` ON `retur_penjualan_item` (`ReturPenjualanId`);

CREATE INDEX `IX_retur_pusat_item_ReturPusatId` ON `retur_pusat_item` (`ReturPusatId`);

CREATE INDEX `IX_shift_kasir_FacilityId_UserId_DitutupPada` ON `shift_kasir` (`FacilityId`, `UserId`, `DitutupPada`);

CREATE INDEX `IX_sipnap_terkirim_FacilityId_Bulan` ON `sipnap_terkirim` (`FacilityId`, `Bulan`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130075934_ApotekShiftReturRacikan', '9.0.23');

ALTER TABLE `shift_kasir` ADD `RincianMetode` longtext CHARACTER SET utf8mb4 NULL;

ALTER TABLE `rawat_inap` ADD `ShiftId` int NULL;

ALTER TABLE `pembayaran` ADD `ShiftId` int NULL;

ALTER TABLE `kunjungan_igd` ADD `ShiftId` int NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130081607_ShiftKasirKlinik', '9.0.23');

ALTER TABLE `tindakan_medis` ADD `KodeTarif` varchar(30) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `resep_layanan` ADD `Bhp` tinyint(1) NOT NULL DEFAULT FALSE;

ALTER TABLE `resep_layanan` ADD `Racikan` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `rawat_inap` ADD `BiayaBhp` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `rawat_inap` ADD `BiayaLab` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `rawat_inap` ADD `BiayaTindakan` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kunjungan_igd` ADD `BiayaLab` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kunjungan_igd` ADD `BiayaTindakan` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kamar` ADD `KodeTarif` varchar(30) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `catatan_inap` ADD `Tarif` decimal(12,2) NOT NULL DEFAULT 0.0;

CREATE TABLE `lab_layanan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `PasienId` int NOT NULL,
    `PemeriksaanLabId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `Rujukan` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Hasil` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Catatan` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DimintaOleh` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DimintaPada` datetime(6) NOT NULL,
    `DiprosesOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DiprosesPada` datetime(6) NULL,
    `AlasanBatal` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_lab_layanan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_lab_layanan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `segmen_kamar` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RawatInapId` int NOT NULL,
    `KamarId` int NOT NULL,
    `NamaKamar` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `Kelas` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `KodeTarif` varchar(30) CHARACTER SET utf8mb4 NULL,
    `TarifPerHari` decimal(12,2) NOT NULL,
    `NomorBed` int NOT NULL,
    `Mulai` datetime(6) NOT NULL,
    `Selesai` datetime(6) NULL,
    CONSTRAINT `PK_segmen_kamar` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_segmen_kamar_rawat_inap_RawatInapId` FOREIGN KEY (`RawatInapId`) REFERENCES `rawat_inap` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `tarif_pusat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Kode` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Kategori` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `TarifBpjs` decimal(12,2) NOT NULL,
    `BerlakuDi` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `KelasKamar` varchar(20) CHARACTER SET utf8mb4 NULL,
    `Icd9` varchar(20) CHARACTER SET utf8mb4 NULL,
    `FeeJenis` varchar(10) CHARACTER SET utf8mb4 NULL,
    `FeeNilai` decimal(12,2) NOT NULL,
    `FeePorsi` varchar(300) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    `DiperbaruiPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_tarif_pusat` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `tindakan_pasien` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `PasienId` int NOT NULL,
    `TindakanMedisId` int NOT NULL,
    `KodeTarif` varchar(30) CHARACTER SET utf8mb4 NULL,
    `NamaTindakan` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Tarif` decimal(12,2) NOT NULL,
    `Jumlah` int NOT NULL,
    `TotalFee` decimal(12,2) NOT NULL,
    `AturanFee` varchar(200) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    `Catatan` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Sumber` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `Status` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `AlasanBatal` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DibatalkanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DibatalkanPada` datetime(6) NULL,
    `DicatatOlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `DicatatOleh` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DicatatPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_tindakan_pasien` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_tindakan_pasien_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `tindakan_bhp` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `TindakanPasienId` int NOT NULL,
    `ObatKlinikId` int NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Satuan` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Jumlah` int NOT NULL,
    `Harga` decimal(12,2) NOT NULL,
    `NoBatch` varchar(200) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_tindakan_bhp` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_tindakan_bhp_tindakan_pasien_TindakanPasienId` FOREIGN KEY (`TindakanPasienId`) REFERENCES `tindakan_pasien` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `tindakan_petugas` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `TindakanPasienId` int NOT NULL,
    `UserId` varchar(255) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Email` varchar(256) CHARACTER SET utf8mb4 NULL,
    `Peran` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Fee` decimal(12,2) NOT NULL,
    CONSTRAINT `PK_tindakan_petugas` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_tindakan_petugas_tindakan_pasien_TindakanPasienId` FOREIGN KEY (`TindakanPasienId`) REFERENCES `tindakan_pasien` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_lab_layanan_FacilityId_Konteks_RefId` ON `lab_layanan` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_lab_layanan_FacilityId_Status` ON `lab_layanan` (`FacilityId`, `Status`);

CREATE INDEX `IX_lab_layanan_PasienId` ON `lab_layanan` (`PasienId`);

CREATE INDEX `IX_segmen_kamar_RawatInapId` ON `segmen_kamar` (`RawatInapId`);

CREATE UNIQUE INDEX `IX_tarif_pusat_FacilityId_Kode` ON `tarif_pusat` (`FacilityId`, `Kode`);

CREATE INDEX `IX_tindakan_bhp_TindakanPasienId` ON `tindakan_bhp` (`TindakanPasienId`);

CREATE INDEX `IX_tindakan_pasien_FacilityId_Konteks_RefId` ON `tindakan_pasien` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_tindakan_pasien_FacilityId_Waktu` ON `tindakan_pasien` (`FacilityId`, `Waktu`);

CREATE INDEX `IX_tindakan_pasien_PasienId` ON `tindakan_pasien` (`PasienId`);

CREATE INDEX `IX_tindakan_petugas_TindakanPasienId` ON `tindakan_petugas` (`TindakanPasienId`);

CREATE INDEX `IX_tindakan_petugas_UserId` ON `tindakan_petugas` (`UserId`);

INSERT INTO segmen_kamar (RawatInapId, KamarId, NamaKamar, Kelas, KodeTarif, TarifPerHari, NomorBed, Mulai, Selesai)
                SELECT r.Id, r.KamarId, k.Nama, k.Kelas, NULL, k.TarifPerHari, r.NomorBed, r.Masuk, r.Keluar
                FROM rawat_inap r JOIN kamar k ON k.Id = r.KamarId
                WHERE NOT EXISTS (SELECT 1 FROM segmen_kamar s WHERE s.RawatInapId = r.Id)

UPDATE catatan_inap SET Tarif = 150000 WHERE Jenis = 'VISITE' AND Tarif = 0

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130090309_TindakanJasaMedisTagihanLengkap', '9.0.23');

ALTER TABLE `tindakan_medis` ADD `Konteks` varchar(20) CHARACTER SET utf8mb4 NOT NULL DEFAULT 'RJ,IGD,RI';

ALTER TABLE `tindakan_medis` ADD `PoliDiaturAdmin` tinyint(1) NOT NULL DEFAULT FALSE;

ALTER TABLE `tarif_pusat` ADD `Konteks` varchar(20) CHARACTER SET utf8mb4 NULL;

CREATE TABLE `rujukan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `KunjunganId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Status` varchar(15) CHARACTER SET utf8mb4 NOT NULL,
    `Diagnosis` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Alasan` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
    `RingkasanKlinis` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `TerapiDiberikan` varchar(500) CHARACTER SET utf8mb4 NULL,
    `Kondisi` varchar(200) CHARACTER SET utf8mb4 NULL,
    `DokterNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DokterUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `FaskesTujuan` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `PoliTujuan` varchar(100) CHARACTER SET utf8mb4 NULL,
    `TanggalRencana` date NULL,
    `Penjamin` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `NoKartu` varchar(30) CHARACTER SET utf8mb4 NULL,
    `NoRujukanBpjs` varchar(30) CHARACTER SET utf8mb4 NULL,
    `DiajukanPada` datetime(6) NOT NULL,
    `CatatanKembali` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DikembalikanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DikembalikanPada` datetime(6) NULL,
    `DipanggilPada` datetime(6) NULL,
    `DipanggilOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DifinalkanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DifinalkanPada` datetime(6) NULL,
    `DicetakOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DicetakPada` datetime(6) NULL,
    `JumlahCetak` int NOT NULL,
    `AlasanBatal` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DibatalkanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DibatalkanPada` datetime(6) NULL,
    CONSTRAINT `PK_rujukan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_rujukan_kunjungan_KunjunganId` FOREIGN KEY (`KunjunganId`) REFERENCES `kunjungan` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_rujukan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `surat_keterangan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Nomor` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Jenis` varchar(10) CHARACTER SET utf8mb4 NOT NULL,
    `KunjunganId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Status` varchar(15) CHARACTER SET utf8mb4 NOT NULL,
    `Diagnosis` varchar(200) CHARACTER SET utf8mb4 NULL,
    `MulaiIstirahat` date NULL,
    `LamaHari` int NOT NULL,
    `Keperluan` varchar(150) CHARACTER SET utf8mb4 NULL,
    `Hasil` varchar(15) CHARACTER SET utf8mb4 NULL,
    `Catatan` varchar(200) CHARACTER SET utf8mb4 NULL,
    `DokterNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `DokterUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `DiajukanPada` datetime(6) NOT NULL,
    `CatatanKembali` varchar(300) CHARACTER SET utf8mb4 NULL,
    `DikembalikanOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DipanggilPada` datetime(6) NULL,
    `DicetakOleh` varchar(150) CHARACTER SET utf8mb4 NULL,
    `DicetakPada` datetime(6) NULL,
    `JumlahCetak` int NOT NULL,
    `AlasanBatal` varchar(300) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_surat_keterangan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_surat_keterangan_kunjungan_KunjunganId` FOREIGN KEY (`KunjunganId`) REFERENCES `kunjungan` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_surat_keterangan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE TABLE `tindakan_poli` (
    `TindakanMedisId` int NOT NULL,
    `PoliId` int NOT NULL,
    CONSTRAINT `PK_tindakan_poli` PRIMARY KEY (`TindakanMedisId`, `PoliId`),
    CONSTRAINT `FK_tindakan_poli_poli_PoliId` FOREIGN KEY (`PoliId`) REFERENCES `poli` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_tindakan_poli_tindakan_medis_TindakanMedisId` FOREIGN KEY (`TindakanMedisId`) REFERENCES `tindakan_medis` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE UNIQUE INDEX `IX_rujukan_FacilityId_Nomor` ON `rujukan` (`FacilityId`, `Nomor`);

CREATE INDEX `IX_rujukan_FacilityId_Status` ON `rujukan` (`FacilityId`, `Status`);

CREATE INDEX `IX_rujukan_KunjunganId` ON `rujukan` (`KunjunganId`);

CREATE INDEX `IX_rujukan_PasienId` ON `rujukan` (`PasienId`);

CREATE UNIQUE INDEX `IX_surat_keterangan_FacilityId_Nomor` ON `surat_keterangan` (`FacilityId`, `Nomor`);

CREATE INDEX `IX_surat_keterangan_FacilityId_Status` ON `surat_keterangan` (`FacilityId`, `Status`);

CREATE INDEX `IX_surat_keterangan_KunjunganId` ON `surat_keterangan` (`KunjunganId`);

CREATE INDEX `IX_surat_keterangan_PasienId` ON `surat_keterangan` (`PasienId`);

CREATE INDEX `IX_tindakan_poli_PoliId` ON `tindakan_poli` (`PoliId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130191727_TindakanPoliRujukan', '9.0.23');

ALTER TABLE `obat_klinik` ADD `BentukSediaan` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `obat_klinik` ADD `Kekuatan` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `obat_klinik` ADD `ZatAktif` varchar(100) CHARACTER SET utf8mb4 NULL;

CREATE TABLE `substitusi_obat` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `KunjunganId` int NOT NULL,
    `Posisi` int NOT NULL,
    `Komponen` int NULL,
    `ObatAsalId` int NOT NULL,
    `NamaAsal` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `HargaAsal` decimal(12,2) NOT NULL,
    `ObatBaruId` int NOT NULL,
    `NamaBaru` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `HargaBaru` decimal(12,2) NOT NULL,
    `Jumlah` int NOT NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    CONSTRAINT `PK_substitusi_obat` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_substitusi_obat_FacilityId_KunjunganId` ON `substitusi_obat` (`FacilityId`, `KunjunganId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130193856_SubstitusiObatKasir', '9.0.23');

ALTER TABLE `rawat_inap` ADD `DitanggungPenjamin` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `rawat_inap` ADD `NamaPenjamin` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `rawat_inap` ADD `NoKartuPenjamin` varchar(40) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `pembayaran` ADD `DitanggungPenjamin` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kunjungan_igd` ADD `DitanggungPenjamin` decimal(12,2) NOT NULL DEFAULT 0.0;

ALTER TABLE `kunjungan_igd` ADD `NamaPenjamin` varchar(100) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `kunjungan_igd` ADD `NoKartuPenjamin` varchar(40) CHARACTER SET utf8mb4 NULL;

CREATE TABLE `item_pribadi` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `Kunci` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `NamaItem` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Waktu` datetime(6) NOT NULL,
    `Aktif` tinyint(1) NOT NULL,
    CONSTRAINT `PK_item_pribadi` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `penjamin_pasien` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Kategori` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `NomorKartu` varchar(40) CHARACTER SET utf8mb4 NULL,
    `Keterangan` varchar(100) CHARACTER SET utf8mb4 NULL,
    `Aktif` tinyint(1) NOT NULL,
    `DibuatPada` datetime(6) NOT NULL,
    CONSTRAINT `PK_penjamin_pasien` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_penjamin_pasien_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE TABLE `periode_penjamin_inap` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RawatInapId` int NOT NULL,
    `Kategori` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(100) CHARACTER SET utf8mb4 NOT NULL,
    `NomorKartu` varchar(40) CHARACTER SET utf8mb4 NULL,
    `PenjaminPasienId` int NULL,
    `Mulai` datetime(6) NOT NULL,
    `Selesai` datetime(6) NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    CONSTRAINT `PK_periode_penjamin_inap` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_periode_penjamin_inap_rawat_inap_RawatInapId` FOREIGN KEY (`RawatInapId`) REFERENCES `rawat_inap` (`Id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_item_pribadi_FacilityId_Konteks_RefId` ON `item_pribadi` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_penjamin_pasien_FacilityId_PasienId` ON `penjamin_pasien` (`FacilityId`, `PasienId`);

CREATE INDEX `IX_penjamin_pasien_PasienId` ON `penjamin_pasien` (`PasienId`);

CREATE INDEX `IX_periode_penjamin_inap_RawatInapId` ON `periode_penjamin_inap` (`RawatInapId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130202329_MultiPenjamin', '9.0.23');

CREATE TABLE `penilaian_kunjungan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Token` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `PasienId` int NOT NULL,
    `Layanan` varchar(200) CHARACTER SET utf8mb4 NOT NULL,
    `DibuatPada` datetime(6) NOT NULL,
    `KedaluwarsaPada` datetime(6) NOT NULL,
    `DiisiPada` datetime(6) NULL,
    `Rating` int NULL,
    `NilaiPelayanan` int NULL,
    `NilaiKebersihan` int NULL,
    `NilaiWaktuTunggu` int NULL,
    `NilaiDokter` int NULL,
    `Komentar` varchar(1000) CHARACTER SET utf8mb4 NULL,
    `Kanal` varchar(10) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_penilaian_kunjungan` PRIMARY KEY (`Id`),
    CONSTRAINT `FK_penilaian_kunjungan_pasien_PasienId` FOREIGN KEY (`PasienId`) REFERENCES `pasien` (`Id`) ON DELETE RESTRICT
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_penilaian_kunjungan_FacilityId_DiisiPada` ON `penilaian_kunjungan` (`FacilityId`, `DiisiPada`);

CREATE UNIQUE INDEX `IX_penilaian_kunjungan_FacilityId_Konteks_RefId` ON `penilaian_kunjungan` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_penilaian_kunjungan_PasienId` ON `penilaian_kunjungan` (`PasienId`);

CREATE UNIQUE INDEX `IX_penilaian_kunjungan_Token` ON `penilaian_kunjungan` (`Token`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130203847_PenilaianKepuasan', '9.0.23');

CREATE TABLE `baris_pembayaran` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `Nomor` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `Metode` varchar(20) CHARACTER SET utf8mb4 NOT NULL,
    `Nominal` decimal(14,2) NOT NULL,
    `Diterima` decimal(14,2) NOT NULL,
    `Kembalian` decimal(14,2) NOT NULL,
    `NoReferensi` varchar(60) CHARACTER SET utf8mb4 NULL,
    `ShiftId` int NULL,
    `Waktu` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `Batal` tinyint(1) NOT NULL,
    `DibatalkanPada` datetime(6) NULL,
    CONSTRAINT `PK_baris_pembayaran` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_baris_pembayaran_FacilityId_Konteks_RefId` ON `baris_pembayaran` (`FacilityId`, `Konteks`, `RefId`);

CREATE INDEX `IX_baris_pembayaran_ShiftId` ON `baris_pembayaran` (`ShiftId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261201075251_SplitPayment', '9.0.23');

CREATE TABLE `pembayaran_lab` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `KunjunganId` int NOT NULL,
    `Nomor` varchar(30) CHARACTER SET utf8mb4 NOT NULL,
    `LabIds` varchar(500) CHARACTER SET utf8mb4 NOT NULL,
    `Rincian` varchar(2000) CHARACTER SET utf8mb4 NOT NULL,
    `Penjamin` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `Total` decimal(14,2) NOT NULL,
    `MetodeBayar` varchar(60) CHARACTER SET utf8mb4 NOT NULL,
    `ShiftId` int NULL,
    `DibayarPada` datetime(6) NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    CONSTRAINT `PK_pembayaran_lab` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE TABLE `riwayat_hasil_lab` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `KunjunganId` int NOT NULL,
    `PemeriksaanLabId` int NOT NULL,
    `NamaPemeriksaan` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `HasilLama` varchar(1000) CHARACTER SET utf8mb4 NOT NULL,
    `Alasan` varchar(300) CHARACTER SET utf8mb4 NOT NULL,
    `OlehNama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    CONSTRAINT `PK_riwayat_hasil_lab` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `IX_pembayaran_lab_FacilityId_KunjunganId` ON `pembayaran_lab` (`FacilityId`, `KunjunganId`);

CREATE INDEX `IX_riwayat_hasil_lab_FacilityId_KunjunganId` ON `riwayat_hasil_lab` (`FacilityId`, `KunjunganId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261202035602_LabBayarDuluRetest', '9.0.23');

ALTER TABLE `pembayaran` ADD COLUMN IF NOT EXISTS `Administrasi` decimal(12,2) NOT NULL DEFAULT 0.0;

CREATE TABLE IF NOT EXISTS `item_tambahan_tagihan` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `FacilityId` int NOT NULL,
    `Konteks` varchar(5) CHARACTER SET utf8mb4 NOT NULL,
    `RefId` int NOT NULL,
    `KodeTarif` varchar(40) CHARACTER SET utf8mb4 NOT NULL,
    `Nama` varchar(150) CHARACTER SET utf8mb4 NOT NULL,
    `Harga` decimal(14,2) NOT NULL,
    `Jumlah` int NOT NULL,
    `OlehUserId` varchar(255) CHARACTER SET utf8mb4 NULL,
    `Waktu` datetime(6) NOT NULL,
    CONSTRAINT `PK_item_tambahan_tagihan` PRIMARY KEY (`Id`)
) CHARACTER SET=utf8mb4;

CREATE INDEX IF NOT EXISTS `IX_item_tambahan_tagihan_FacilityId_Konteks_RefId` ON `item_tambahan_tagihan` (`FacilityId`, `Konteks`, `RefId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261202042957_InvoiceTagihanNonMedis', '9.0.23');

COMMIT;

