import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { jamSekarang } from '../../core/format';
import { pakaiPapan } from '../../core/klinik';
import { CABANG } from '../../data/cabang';
import { Logo } from '../../shared/logo';

// /layar?cabang=klinik-pratama : layar TV di ruang tunggu, menampilkan nomor yang sedang dilayani per poli.
// Tanpa ?cabang= menampilkan Klinik Utama.
@Component({
  selector: 'app-layar',
  imports: [Logo],
  template: `
    <div class="min-h-screen bg-neutral text-neutral-content p-5 sm:p-8 flex flex-col">
      <header class="flex items-center justify-between">
        <div class="flex items-center gap-4">
          <app-logo [terang]="true" />
          <span class="text-lg font-bold text-neutral-content/80">{{ klinik().nama }}</span>
        </div>
        <p class="text-3xl font-extrabold tabular-nums">{{ jam() }}</p>
      </header>
      <h1 class="sr-only">Layar antrean ruang tunggu</h1>
      @if (antrean.gagal()) { <p role="alert" class="alert alert-warning mt-5">Data antrean belum bisa dimuat.</p> }
      <main class="grid lg:grid-cols-3 gap-4 mt-6 flex-1">
        @for (p of antrean.papan(); track p.poliId) {
          <section class="bg-white/5 border border-white/15 rounded-box p-6 flex flex-col">
            <h2 class="text-2xl font-extrabold">{{ p.nama }}</h2>
            <p class="text-sm font-bold text-secondary mt-6">Sedang dilayani</p>
            <p class="text-7xl xl:text-8xl font-extrabold tabular-nums text-secondary mt-1">{{ p.sedangDilayani ?? '-' }}</p>
            <p class="text-sm font-bold text-neutral-content/75 mt-8">Berikutnya</p>
            @if (p.berikutnya.length) {
              <ul class="flex flex-wrap gap-2 mt-2">
                @for (t of p.berikutnya; track t) { <li class="bg-white/10 rounded-lg px-4 py-2 text-xl font-extrabold tabular-nums">{{ t }}</li> }
              </ul>
            } @else {
              <p class="mt-2 text-neutral-content/75">Tidak ada antrean</p>
            }
          </section>
        }
      </main>
    </div>
  `,
})
export class Layar {
  /** Slug cabang dari ?cabang= (diisi otomatis oleh router). */
  readonly cabang = input<string>();
  protected readonly klinik = computed(() =>
    CABANG.find((c) => c.kode === this.cabang() && c.jenis === 'klinik' && c.kodeFasilitas) ?? CABANG.find((c) => c.kodeFasilitas === 'KLINIK01')!);
  protected readonly antrean = pakaiPapan(() => this.klinik().kodeFasilitas);
  protected readonly jam = signal(jamSekarang());

  constructor() {
    const t = setInterval(() => this.jam.set(jamSekarang()), 20000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }
}
