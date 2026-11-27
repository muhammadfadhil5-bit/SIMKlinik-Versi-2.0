import { Routes } from '@angular/router';

// Setiap halaman dimuat saat dibuka saja (lazy), supaya halaman awal cepat tampil.
export const routes: Routes = [
  // Portal pasien (publik)
  { path: '', loadComponent: () => import('./pages/beranda/beranda').then((m) => m.Beranda), title: 'SIMKlinik · Klinik & Apotek' },
  { path: 'cabang/:kode', loadComponent: () => import('./pages/cabang/cabang').then((m) => m.Cabang) },
  { path: 'antrean', loadComponent: () => import('./pages/status-antrean/status-antrean').then((m) => m.StatusAntrean), title: 'Cek Antrean · SIMKlinik' },
  { path: 'apotek/lacak', loadComponent: () => import('./pages/apotek/lacak-pesanan').then((m) => m.LacakPesanan), title: 'Lacak Pesanan Obat · SIMKlinik' },
  { path: 'layar', loadComponent: () => import('./pages/layar/layar').then((m) => m.Layar), title: 'Layar Antrean · SIMKlinik' },

  // Petugas
  { path: 'staff/login', loadComponent: () => import('./pages/staff/login').then((m) => m.Login), title: 'Masuk Petugas · SIMKlinik' },
  {
    path: 'staff',
    loadComponent: () => import('./pages/staff/staff-layout').then((m) => m.StaffLayout),
    children: [
      // /staff tanpa halaman: layout mengarahkan ke halaman pertama sesuai peran.
      { path: '', pathMatch: 'full', children: [] },
      { path: 'owner', loadComponent: () => import('./pages/staff/owner').then((m) => m.Owner), title: 'Semua Cabang · SimFaskes' },
      { path: 'dashboard', loadComponent: () => import('./pages/staff/dashboard').then((m) => m.Dashboard), title: 'Dashboard · SIMKlinik' },
      { path: 'pendaftaran', loadComponent: () => import('./pages/staff/pendaftaran').then((m) => m.Pendaftaran), title: 'Pendaftaran · SIMKlinik' },
      { path: 'antrean', loadComponent: () => import('./pages/staff/antrean').then((m) => m.Antrean), title: 'Antrean · SIMKlinik' },
      { path: 'triage', loadComponent: () => import('./pages/staff/triage').then((m) => m.Triage), title: 'Triage · SIMKlinik' },
      { path: 'dokter', loadComponent: () => import('./pages/staff/pemeriksaan').then((m) => m.Pemeriksaan), title: 'Pemeriksaan · SIMKlinik' },
      { path: 'laboratorium', loadComponent: () => import('./pages/staff/laboratorium').then((m) => m.Laboratorium), title: 'Laboratorium · SIMKlinik' },
      { path: 'kasir', loadComponent: () => import('./pages/staff/kasir').then((m) => m.Kasir), title: 'Kasir · SIMKlinik' },
      { path: 'farmasi', loadComponent: () => import('./pages/staff/farmasi').then((m) => m.Farmasi), title: 'Farmasi · SIMKlinik' },
      { path: 'apotek', loadComponent: () => import('./pages/staff/apotek').then((m) => m.PesananApotekStaff), title: 'Pesanan Apotek · SIMKlinik' },
      { path: 'master-poli', loadComponent: () => import('./pages/staff/master-poli').then((m) => m.MasterPoli), title: 'Master Poli · SIMKlinik' },
    ],
  },

  { path: '**', loadComponent: () => import('./pages/tidak-ditemukan').then((m) => m.TidakDitemukan), title: 'Halaman tidak ditemukan' },
];
