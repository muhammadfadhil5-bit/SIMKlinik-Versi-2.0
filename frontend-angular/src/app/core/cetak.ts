import { Injectable, inject, signal } from '@angular/core';
import { Api } from './api';

export interface PengaturanCetak { lebarStrukMm: number; ukuranLabel: string; kopStruk: string | null; catatanKaki: string | null; cetakOtomatis: boolean }

const BAWAAN: PengaturanCetak = { lebarStrukMm: 80, ukuranLabel: '50x30', kopStruk: null, catatanKaki: null, cetakOtomatis: true };

/**
 * Pengaturan printer cabang (diatur admin cabang di Pengaturan Cabang → Printer).
 * Dipakai halaman cetak struk & tiket: lebar kertas, teks kop, catatan kaki, dan cetak otomatis.
 */
@Injectable({ providedIn: 'root' })
export class Cetak {
  private readonly api = inject(Api);
  readonly atur = signal<PengaturanCetak>(BAWAAN);

  /** Ambil pengaturan terbaru; bila gagal pakai bawaan (80 mm, cetak otomatis) supaya kasir tetap bisa mencetak. */
  async muat(): Promise<PengaturanCetak> {
    try { this.atur.set(await this.api.get<PengaturanCetak>('/pengaturan-cetak')); } catch { /* pakai bawaan */ }
    this.terapkanUkuranKertas(this.atur().lebarStrukMm);
    return this.atur();
  }

  /** Lebar isi struk dalam mm (kertas dikurangi margin printer). */
  lebarIsi() { return this.atur().lebarStrukMm === 58 ? '48mm' : '72mm'; }

  /** @page tidak bisa diikat dari komponen, jadi pasang satu elemen style di head. */
  private terapkanUkuranKertas(mm: number) {
    let el = document.getElementById('cetak-ukuran-kertas') as HTMLStyleElement | null;
    if (!el) { el = document.createElement('style'); el.id = 'cetak-ukuran-kertas'; document.head.appendChild(el); }
    el.textContent = `@media print { @page { size: ${mm}mm auto; margin: 0; } }`;
  }
}
