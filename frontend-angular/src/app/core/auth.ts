import { Injectable, inject, signal } from '@angular/core';
import { Api, aturSaatSesiHabis, token } from './api';
import { HasilLogin, Pengguna } from './model';

/**
 * Menu petugas: alamat, label, peran yang bekerja di halaman itu, dan peran yang hanya boleh MELIHAT
 * (kepala klinik memantau semua pelayanan tanpa bisa mengisi/menyimpan; server juga menolak aksinya).
 */
export interface ItemMenu { to: string; label: string; peran: readonly string[]; lihat?: readonly string[] }
// Kepala klinik: tugas administratif penuh, tugas klinis (triage, pemeriksaan) hanya untuk dilihat.
const LIHAT_KEPALA = ['KepalaKlinik'];
/** Peran klinis: tugasnya tidak dibuka ke kepala klinik (kecuali akunnya juga diberi peran itu oleh HR). */
const PERAN_KLINIS = ['Dokter', 'Perawat'];

export const MENU: ItemMenu[] = [
  // Owner memantau semua cabang; halaman ini juga menjadi halaman pertamanya setelah login.
  { to: 'owner', label: 'Semua Cabang', peran: ['Owner'] },
  { to: 'dashboard', label: 'Dashboard', peran: ['Admin', 'KepalaKlinik'] },
  { to: 'laporan', label: 'Laporan Klinik', peran: ['KepalaKlinik', 'Admin'] },
  // Admin cabang (satu per cabang): akun staf, jadwal dokter, master layanan, profil/printer/backup/audit cabangnya.
  { to: 'akun', label: 'Akun Pegawai', peran: ['Admin'] },
  { to: 'jadwal-dokter', label: 'Jadwal Dokter', peran: ['Admin'] },
  { to: 'master-layanan', label: 'Master Layanan', peran: ['Admin'] },
  { to: 'pengaturan-cabang', label: 'Pengaturan Cabang', peran: ['Admin'] },
  // Permintaan koreksi dari kasir dan audit log perubahan transaksi (hanya kepala klinik).
  { to: 'koreksi', label: 'Koreksi Transaksi', peran: ['KepalaKlinik'] },
  { to: 'pendaftaran', label: 'Pendaftaran', peran: ['Pendaftaran', 'KepalaKlinik'] },
  { to: 'antrean', label: 'Antrean', peran: ['Pendaftaran', 'KepalaKlinik', 'Perawat'] },
  { to: 'triage', label: 'Triage', peran: ['Perawat'], lihat: LIHAT_KEPALA },
  { to: 'dokter', label: 'Pemeriksaan', peran: ['Dokter'], lihat: LIHAT_KEPALA },
  { to: 'laboratorium', label: 'Laboratorium', peran: ['Laboratorium', 'KepalaKlinik'] },
  { to: 'kasir', label: 'Kasir', peran: ['Kasir', 'KepalaKlinik'] },
  { to: 'farmasi', label: 'Farmasi', peran: ['Farmasi', 'KepalaKlinik'] },
  { to: 'apotek', label: 'Pesanan Apotek', peran: ['Apotek'] },
  { to: 'kasir-apotek', label: 'Kasir Apotek', peran: ['Apotek'] },
  { to: 'narkotika', label: 'Narkotika & Psikotropika', peran: ['Apotek'] },
  { to: 'stok-apotek', label: 'Stok Apotek', peran: ['Apotek', 'Admin'] },
  { to: 'laporan-apotek', label: 'Laporan Apotek', peran: ['Apotek', 'Admin'] },
  // Layanan lanjutan. IGD dan rawat inap hanya di cabang yang punya rawat inap (Klinik Utama).
  { to: 'igd', label: 'IGD', peran: ['Pendaftaran', 'Perawat', 'Dokter', 'Kasir', 'KepalaKlinik'] },
  { to: 'rawat-inap', label: 'Rawat Inap', peran: ['Pendaftaran', 'Perawat', 'Dokter', 'Kasir', 'KepalaKlinik'] },
  // Rekap jasa medis tindakan: petugas melihat miliknya, kepala klinik semua petugas cabang (rekap gaji di HR pusat).
  { to: 'jasa-medis', label: 'Jasa Medis', peran: ['Dokter', 'Perawat', 'KepalaKlinik'] },
  { to: 'stok-farmasi', label: 'Stok Farmasi', peran: ['Farmasi', 'KepalaKlinik', 'Admin'] },
  // Transfer stok dari gudang pusat: konfirmasi penerimaan (stok bertambah per batch). Hanya di mode outlet.
  { to: 'transfer-stok', label: 'Stok dari Pusat', peran: ['Farmasi', 'Apotek', 'Admin'], lihat: ['KepalaKlinik'] },
  { to: 'master-poli', label: 'Master Poli', peran: ['Admin'] },
  // Hanya di server lokal outlet ERP: status kiriman ke cloud dan simulasi internet mati.
  { to: 'sinkron', label: 'Sinkronisasi', peran: ['Admin', 'KepalaKlinik', 'Apotek', 'Pendaftaran', 'Kasir'] },
];

/** Owner memakai cloud ERP saat mode outlet; Sinkronisasi hanya ada di mode outlet. */
export const menuBerlaku = (to: string, modeOutlet: boolean, rawatInap = true, apotek = false) =>
  (modeOutlet ? to !== 'owner' : !['sinkron', 'transfer-stok'].includes(to)) && (rawatInap || !['igd', 'rawat-inap'].includes(to))
  // Outlet apotek tidak punya poli dan dokter.
  && (!apotek || !['jadwal-dokter', 'master-poli', 'jasa-medis'].includes(to))
  // Halaman khusus apotek tidak tampil di cabang klinik.
  && (apotek || !['stok-apotek', 'laporan-apotek'].includes(to));

export const bolehBuka = (item: ItemMenu, roles: string[]) =>
  item.peran.some((p) => roles.includes(p)) || (item.lihat ?? []).some((p) => roles.includes(p));

/** true = pengguna membuka halaman ini hanya untuk melihat (bukan peran yang bekerja di halaman itu). */
export const hanyaLihat = (item: ItemMenu, roles: string[]) =>
  !item.peran.some((p) => roles.includes(p)) && (item.lihat ?? []).some((p) => roles.includes(p));

export const HALAMAN_GANTI_PASSWORD = '/staff/ganti-password';

/** Ke mana pengguna diarahkan setelah masuk: ganti password dulu bila masih memakai password awal. */
export const tujuanSetelahMasuk = (u: Pengguna, modeOutlet = false) =>
  u.wajibGantiPassword ? HALAMAN_GANTI_PASSWORD : halamanAwal(u.roles, modeOutlet);

/** Halaman pertama yang boleh dibuka sesuai peran pengguna. */
export const halamanAwal = (roles: string[], modeOutlet = false) => {
  // Di server lokal outlet, laporan semua cabang ada di cloud ERP, jadi halaman owner dilewati.
  const pertama = MENU.find((m) => bolehBuka(m, roles) && menuBerlaku(m.to, modeOutlet));
  return pertama ? `/staff/${pertama.to}` : '/staff/login';
};

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly api = inject(Api);

  readonly user = signal<Pengguna | null>(null);

  /** Pengguna tidak punya peran ini (mis. kepala klinik membuka halaman kasir): tampilkan saja, tanpa aksi. */
  hanyaLihat(peranHalaman: string) { return !this.bisa(peranHalaman); }

  /**
   * Pengguna boleh mengerjakan tugas peran ini: punya perannya (satu akun bisa punya beberapa peran, haknya digabung),
   * atau kepala klinik untuk tugas administratif. Tugas klinis (Dokter, Perawat) tidak dibuka ke kepala klinik.
   */
  bisa(peran: string) {
    const roles = this.user()?.roles ?? [];
    return roles.includes(peran) || (roles.includes('KepalaKlinik') && !PERAN_KLINIS.includes(peran));
  }

  /** Kepala klinik tanpa peran klinis: bagian klinis di IGD / rawat inap tampil sebagai "Mode lihat saja". */
  lihatKlinis() {
    const roles = this.user()?.roles ?? [];
    return roles.includes('KepalaKlinik') && !roles.some((r) => PERAN_KLINIS.includes(r));
  }
  /** true selama token tersimpan sedang diperiksa ke server saat halaman dibuka ulang. */
  readonly memuat = signal(Boolean(token.ambil()));
  readonly sesiHabis = signal(false);

  constructor() {
    aturSaatSesiHabis(() => {
      token.hapus();
      this.user.set(null);
      this.sesiHabis.set(true);
    });

    // Saat halaman dibuka ulang, cek apakah token yang tersimpan masih berlaku.
    if (token.ambil()) {
      this.api.get<Pengguna>('/auth/me')
        .then((u) => this.user.set(u))
        .catch(() => token.hapus())
        .finally(() => this.memuat.set(false));
    }
  }

  async masuk(userName: string, password: string): Promise<Pengguna> {
    const hasil = await this.api.post<HasilLogin>('/auth/login', { userName, password });
    token.simpan(hasil.token);
    this.sesiHabis.set(false);
    this.user.set(hasil.user);
    return hasil.user;
  }

  /** Ganti password sendiri. Server memberi token baru (tanpa tanda "wajib ganti password"). */
  async gantiPassword(passwordLama: string, passwordBaru: string): Promise<Pengguna> {
    const hasil = await this.api.post<HasilLogin>('/auth/ganti-password', { passwordLama, passwordBaru });
    token.simpan(hasil.token);
    this.user.set(hasil.user);
    return hasil.user;
  }

  keluar() {
    token.hapus();
    this.user.set(null);
  }
}
