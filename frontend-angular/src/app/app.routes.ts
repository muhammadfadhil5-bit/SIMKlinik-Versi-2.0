import { inject } from '@angular/core';
import { CanActivateFn, Router, Routes } from '@angular/router';
import { Outlet } from './core/outlet';
import { ERP_ROUTES } from './erp/erp.routes';

/** Server lokal outlet hanya untuk petugas: landing pasien ada di portal (4200), jadi langsung ke halaman masuk. */
const landingHanyaDiPortal: CanActivateFn = () =>
  inject(Outlet).modeOutlet() ? inject(Router).parseUrl('/staff/login') : true;

// Setiap halaman dimuat saat dibuka saja (lazy), supaya halaman awal cepat tampil.
export const routes: Routes = [
  // Portal pasien (publik)
  { path: '', canActivate: [landingHanyaDiPortal], loadComponent: () => import('./features/beranda/beranda').then((m) => m.Beranda), title: 'SIMKlinik · Klinik & Apotek' },
  { path: 'cabang/:kode', canActivate: [landingHanyaDiPortal], loadComponent: () => import('./features/cabang/cabang').then((m) => m.Cabang) },
  { path: 'antrean', loadComponent: () => import('./features/status-antrean/status-antrean').then((m) => m.StatusAntrean), title: 'Cek Antrean · SIMKlinik' },
  // Penilaian kepuasan pasien (publik, dari link/QR slip kasir atau tablet kasir).
  { path: 'nilai/:token', loadComponent: () => import('./features/nilai/nilai').then((m) => m.Nilai), title: 'Penilaian Kunjungan · SIMKlinik' },
  { path: 'apotek/lacak', loadComponent: () => import('./features/apotek/lacak-pesanan').then((m) => m.LacakPesanan), title: 'Lacak Pesanan Obat · SIMKlinik' },
  { path: 'layar', loadComponent: () => import('./features/layar/layar').then((m) => m.Layar), title: 'Layar Antrean · SIMKlinik' },

  // Petugas
  { path: 'staff/login', loadComponent: () => import('./features/staff/login').then((m) => m.Login), title: 'Masuk Petugas · SIMKlinik' },
  { path: 'staff/cetak/struk/:id', loadComponent: () => import('./features/dokumen/cetak-struk').then((m) => m.CetakStruk), title: 'Struk · SIMKlinik' },
  { path: 'staff/cetak/tiket/:id', loadComponent: () => import('./features/dokumen/cetak-tiket').then((m) => m.CetakTiket), title: 'Tiket Antrean · SIMKlinik' },
  { path: 'staff/cetak/surat/:id/:jenis', loadComponent: () => import('./features/dokumen/cetak-surat').then((m) => m.CetakSurat), title: 'Surat Dokter · SIMKlinik' },
  { path: 'staff/cetak/surat-keterangan/:id', loadComponent: () => import('./features/dokumen/cetak-surat-keterangan').then((m) => m.CetakSuratKeterangan), title: 'Surat Keterangan · SIMKlinik' },
  { path: 'staff/cetak/struk-klinik/:konteks/:refId', loadComponent: () => import('./features/dokumen/cetak-struk-klinik').then((m) => m.CetakStrukKlinik), title: 'Struk Pembayaran · SIMKlinik' },
  { path: 'staff/cetak/invoice/:konteks/:refId', loadComponent: () => import('./features/dokumen/cetak-invoice').then((m) => m.CetakInvoice), title: 'Invoice Tagihan · SIMKlinik' },
  { path: 'staff/cetak/penilaian/:konteks/:refId', loadComponent: () => import('./features/dokumen/cetak-penilaian').then((m) => m.CetakPenilaian), title: 'Slip Penilaian · SIMKlinik' },
  { path: 'staff/cetak/rujukan/:id', loadComponent: () => import('./features/dokumen/cetak-rujukan').then((m) => m.CetakRujukan), title: 'Surat Rujukan · SIMKlinik' },
  // Dokumen Purchase Order (modul Purchasing ERP): halaman A4 tanpa layout, dibuka di tab yang sama.
  { path: 'cetak/purchase-order/:poNumber', loadComponent: () => import('./erp/features/purchasing/cetak-po.component').then((m) => m.CetakPoComponent), title: 'Purchase Order · SIMKlinik' },
  { path: 'staff/cetak/resume/:id', loadComponent: () => import('./features/dokumen/cetak-resume').then((m) => m.CetakResume), title: 'Resume Medis · SIMKlinik' },
  { path: 'staff/ganti-password', loadComponent: () => import('./features/staff/ganti-password').then((m) => m.GantiPassword), title: 'Ganti Kata Sandi · SIMKlinik' },
  {
    path: 'staff',
    loadComponent: () => import('./features/staff/staff-layout').then((m) => m.StaffLayout),
    children: [
      // /staff tanpa halaman: layout mengarahkan ke halaman pertama sesuai peran.
      { path: '', pathMatch: 'full', children: [] },
      { path: 'owner', loadComponent: () => import('./features/administrasi/owner').then((m) => m.Owner), title: 'Semua Cabang · SimFaskes' },
      { path: 'dashboard', loadComponent: () => import('./features/administrasi/dashboard').then((m) => m.Dashboard), title: 'Dashboard · SIMKlinik' },
      { path: 'pendaftaran', loadComponent: () => import('./features/klinik/pendaftaran').then((m) => m.Pendaftaran), title: 'Pendaftaran · SIMKlinik' },
      { path: 'antrean', loadComponent: () => import('./features/klinik/antrean').then((m) => m.Antrean), title: 'Antrean · SIMKlinik' },
      { path: 'triage', loadComponent: () => import('./features/klinik/triage').then((m) => m.Triage), title: 'Triage · SIMKlinik' },
      { path: 'dokter', loadComponent: () => import('./features/klinik/pemeriksaan').then((m) => m.Pemeriksaan), title: 'Pemeriksaan · SIMKlinik' },
      { path: 'laboratorium', loadComponent: () => import('./features/klinik/laboratorium').then((m) => m.Laboratorium), title: 'Laboratorium · SIMKlinik' },
      { path: 'kasir', loadComponent: () => import('./features/kasir/kasir').then((m) => m.Kasir), title: 'Kasir · SIMKlinik' },
      { path: 'farmasi', loadComponent: () => import('./features/klinik/farmasi').then((m) => m.Farmasi), title: 'Farmasi · SIMKlinik' },
      { path: 'apotek', loadComponent: () => import('./features/apotek-operasional/apotek').then((m) => m.PesananApotekStaff), title: 'Pesanan Apotek · SIMKlinik' },
      { path: 'sinkron', loadComponent: () => import('./features/administrasi/sinkron').then((m) => m.Sinkron), title: 'Sinkronisasi · SIMKlinik' },
      { path: 'igd', loadComponent: () => import('./features/klinik/igd').then((m) => m.IgdPage), title: 'IGD · SIMKlinik' },
      { path: 'jasa-medis', loadComponent: () => import('./features/kasir/jasa-medis').then((m) => m.JasaMedis), title: 'Jasa Medis · SIMKlinik' },
      { path: 'rawat-inap', loadComponent: () => import('./features/klinik/rawat-inap').then((m) => m.RawatInapPage), title: 'Rawat Inap · SIMKlinik' },
      { path: 'kasir-apotek', loadComponent: () => import('./features/apotek-operasional/kasir-apotek').then((m) => m.KasirApotek), title: 'Kasir Apotek · SIMKlinik' },
      { path: 'narkotika', loadComponent: () => import('./features/apotek-operasional/narkotika').then((m) => m.Narkotika), title: 'Narkotika & Psikotropika · SIMKlinik' },
      { path: 'stok-farmasi', loadComponent: () => import('./features/apotek-operasional/stok-farmasi').then((m) => m.StokFarmasi), title: 'Stok Farmasi · SIMKlinik' },
      { path: 'laporan', loadComponent: () => import('./features/administrasi/laporan').then((m) => m.LaporanKlinik), title: 'Laporan Klinik · SIMKlinik' },
      { path: 'koreksi', loadComponent: () => import('./features/kasir/koreksi').then((m) => m.PersetujuanKoreksi), title: 'Koreksi Transaksi · SIMKlinik' },
      { path: 'akun', loadComponent: () => import('./features/administrasi/akun').then((m) => m.AkunPegawai), title: 'Akun Pegawai · SIMKlinik' },
      { path: 'master-poli', loadComponent: () => import('./features/klinik/master-poli').then((m) => m.MasterPoli), title: 'Master Poli · SIMKlinik' },
      { path: 'stok-apotek', loadComponent: () => import('./features/apotek-operasional/stok-apotek').then((m) => m.StokApotek), title: 'Stok Apotek · SIMKlinik' },
      { path: 'laporan-apotek', loadComponent: () => import('./features/apotek-operasional/laporan-apotek').then((m) => m.LaporanApotek), title: 'Laporan Apotek · SIMKlinik' },
      { path: 'transfer-stok', loadComponent: () => import('./features/apotek-operasional/transfer-stok').then((m) => m.TransferStok), title: 'Transfer Stok Pusat · SIMKlinik' },
      { path: 'jadwal-dokter', loadComponent: () => import('./features/klinik/jadwal-dokter').then((m) => m.JadwalDokter), title: 'Jadwal Dokter · SIMKlinik' },
      { path: 'master-layanan', loadComponent: () => import('./features/klinik/master-layanan').then((m) => m.MasterLayanan), title: 'Master Layanan · SIMKlinik' },
      { path: 'pengaturan-cabang', loadComponent: () => import('./features/administrasi/pengaturan-cabang').then((m) => m.PengaturanCabang), title: 'Pengaturan Cabang · SIMKlinik' },
    ],
  },

  // Panel manajemen: modul dari sistem ERP (data server cloud port 5180) dengan kerangka tampilan SimFaskes.
  // Alamat mengikuti ERP (misalnya /dashboard/ringkasan-seluruh-outlet, /hr/data-karyawan).
  { path: '', loadComponent: () => import('./erp/manajemen-layout').then((m) => m.ManajemenLayout), title: 'Manajemen · SIMKlinik', children: ERP_ROUTES },

  { path: '**', loadComponent: () => import('./features/tidak-ditemukan').then((m) => m.TidakDitemukan), title: 'Halaman tidak ditemukan' },
];
