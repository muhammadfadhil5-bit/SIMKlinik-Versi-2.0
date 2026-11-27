import { Component, Signal, computed, inject, input } from '@angular/core';
import { Klinik } from '../core/klinik';

/** Sumber data poli: service Klinik (petugas) atau data satu cabang (portal pasien). */
export interface SumberPoli {
  status: Signal<'memuat' | 'siap' | 'gagal'>;
  muat(paksa?: boolean): Promise<void>;
}

// Pesan saat data poli sedang dimuat atau gagal dimuat. Tidak tampil apa-apa saat data siap.
@Component({
  selector: 'app-status-poli',
  template: `
    @switch (aktif().status()) {
      @case ('memuat') {
        <p class="flex items-center gap-2 text-sm py-3 text-base-content/70">
          <span class="loading loading-spinner loading-sm" aria-hidden="true"></span> Memuat data poli...
        </p>
      }
      @case ('gagal') {
        <div role="alert" class="alert alert-warning my-3">
          <span>Data poli belum bisa dimuat. Pastikan server API sudah menyala.</span>
          <button type="button" class="btn btn-sm" (click)="aktif().muat(true)">Coba lagi</button>
        </div>
      }
    }
  `,
})
export class StatusPoli {
  /** Kosong: memakai data poli petugas dari service Klinik. */
  readonly sumber = input<SumberPoli>();
  private readonly klinik = inject(Klinik);
  protected readonly aktif = computed<SumberPoli>(() => this.sumber() ?? this.klinik);
}
