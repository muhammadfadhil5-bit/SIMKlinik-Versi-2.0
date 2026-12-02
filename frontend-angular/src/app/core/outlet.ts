import { Injectable, inject, signal } from '@angular/core';
import { Api } from './api';

// Mode server yang menyajikan aplikasi ini (lihat backend Outlet/Outlet.cs):
// - "gabungan": semua cabang di satu server (cara lama, port 5052).
// - "outlet"  : server lokal satu outlet ERP (Klinik Utama 5181, Klinik Pratama 5182, Apotek 5183).

export interface InfoOutlet {
  mode: 'gabungan' | 'outlet' | 'portal';
  kode: string | null;
  nama: string | null;
  jenis: 'klinik' | 'apotek' | null;
  erpId: string | null;
  rawatInap: boolean;
  cloudUrl: string | null;
  /** Mode portal: alamat server tiap outlet (untuk halaman masuk petugas). */
  tautan?: { nama: string; url: string }[] | null;
}

/** Slug halaman cabang publik untuk setiap kode fasilitas (lihat data/cabang.ts). */
export const SLUG_CABANG: Record<string, string> = {
  KLINIK01: 'klinik-utama',
  KLINIK02: 'klinik-pratama',
  APOTEK01: 'apotek-1',
};

@Injectable({ providedIn: 'root' })
export class Outlet {
  private readonly api = inject(Api);
  readonly info = signal<InfoOutlet>({ mode: 'gabungan', kode: null, nama: null, jenis: null, erpId: null, rawatInap: true, cloudUrl: null });

  /** true = aplikasi ini berjalan sebagai server lokal satu outlet ERP. */
  modeOutlet() {
    return this.info().mode === 'outlet';
  }

  /** true = portal pusat (landing utama), data cabang diambil dari server outlet. */
  modePortal() {
    return this.info().mode === 'portal';
  }

  /** Dipanggil sekali saat aplikasi dibuka. Bila gagal, aplikasi tetap berjalan sebagai mode gabungan. */
  async muat() {
    try {
      this.info.set(await this.api.get<InfoOutlet>('/outlet-info'));
    } catch {
      /* backend lama tanpa /outlet-info: mode gabungan */
    }
  }
}
