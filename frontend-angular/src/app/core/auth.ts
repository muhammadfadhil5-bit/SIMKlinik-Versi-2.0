import { Injectable, inject, signal } from '@angular/core';
import { Api, aturSaatSesiHabis, token } from './api';
import { HasilLogin, Pengguna } from './model';

/** Menu petugas: alamat, label, dan peran yang boleh membukanya. */
export const MENU = [
  // Owner memantau semua cabang; halaman ini juga menjadi halaman pertamanya setelah login.
  { to: 'owner', label: 'Semua Cabang', peran: ['Owner', 'SuperAdmin'] },
  { to: 'dashboard', label: 'Dashboard', peran: ['SuperAdmin', 'KepalaKlinik'] },
  { to: 'pendaftaran', label: 'Pendaftaran', peran: ['Pendaftaran'] },
  { to: 'antrean', label: 'Antrean', peran: ['Pendaftaran', 'KepalaKlinik', 'Perawat'] },
  { to: 'triage', label: 'Triage', peran: ['Perawat'] },
  { to: 'dokter', label: 'Pemeriksaan', peran: ['Dokter'] },
  { to: 'laboratorium', label: 'Laboratorium', peran: ['Laboratorium'] },
  { to: 'kasir', label: 'Kasir', peran: ['Kasir'] },
  { to: 'farmasi', label: 'Farmasi', peran: ['Farmasi'] },
  { to: 'apotek', label: 'Pesanan Apotek', peran: ['Apotek'] },
  { to: 'master-poli', label: 'Master Poli', peran: ['SuperAdmin'] },
] as const;

export type ItemMenu = (typeof MENU)[number];

export const bolehBuka = (item: ItemMenu, roles: string[]) => item.peran.some((p) => roles.includes(p));

/** Halaman pertama yang boleh dibuka sesuai peran pengguna. */
export const halamanAwal = (roles: string[]) => {
  const pertama = MENU.find((m) => bolehBuka(m, roles));
  return pertama ? `/staff/${pertama.to}` : '/staff/login';
};

@Injectable({ providedIn: 'root' })
export class Auth {
  private readonly api = inject(Api);

  readonly user = signal<Pengguna | null>(null);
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

  keluar() {
    token.hapus();
    this.user.set(null);
  }
}
