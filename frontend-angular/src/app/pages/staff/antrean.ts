import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Klinik } from '../../core/klinik';
import { Kunjungan } from '../../core/model';
import { STATUS } from '../../data/klinik-data';
import { Kosong, PageHeader, StatusBadge } from '../../shared/ui';

const SELESAI = ['COMPLETED', 'CANCELLED', 'NO_SHOW'];

@Component({
  selector: 'app-antrean',
  imports: [FormsModule, NgTemplateOutlet, PageHeader, Kosong, StatusBadge],
  template: `
    <app-page-header judul="Antrean" sub="Ubah status kunjungan sesuai proses di klinik.">
      <div class="grid grid-cols-2 sm:flex sm:flex-wrap gap-2 w-full sm:w-auto">
        <input type="date" class="input input-sm w-full sm:w-40 col-span-2 sm:col-span-1" aria-label="Tanggal antrean" [ngModel]="klinik.tanggalAntrean()" (ngModelChange)="$event && klinik.tanggalAntrean.set($event)" />
        <select class="select select-sm w-full sm:w-40" aria-label="Saring poli" [ngModel]="poliId()" (ngModelChange)="poliId.set($event)">
          <option [ngValue]="0">Semua poli</option>
          @for (p of klinik.poli(); track p.id) { <option [ngValue]="p.id">{{ p.nama }}</option> }
        </select>
        <select class="select select-sm w-full sm:w-44" aria-label="Saring status" [ngModel]="status()" (ngModelChange)="status.set($event)">
          <option value="aktif">Sedang berjalan</option>
          <option value="semua">Semua status</option>
          @for (s of daftarStatus; track s[0]) { <option [value]="s[0]">{{ s[1].label }}</option> }
        </select>
      </div>
    </app-page-header>

    <!-- Tombol aksi dipakai di tabel (layar lebar) dan kartu (HP). -->
    <ng-template #tombolAksi let-k let-besar="besar">
      @switch (k.status) {
        @case ('REGISTERED') {
          <button type="button" class="btn btn-primary" [class]="besar ? 'btn-sm flex-1' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'WAITING', 'pasien hadir')">Hadir</button>
          <button type="button" class="btn btn-ghost text-error" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'CANCELLED', 'kunjungan dibatalkan')">Batal</button>
        }
        @case ('WAITING') {
          <button type="button" class="btn btn-primary" [class]="besar ? 'btn-sm flex-1' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'TRIAGE', 'pasien dipanggil ke triage')">Panggil</button>
          <button type="button" class="btn btn-ghost text-error" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'NO_SHOW', 'pasien tidak hadir')">Tidak hadir</button>
        }
        @default { <span class="text-xs text-base-content/70">{{ statusInfo[k.status].lokasi }}</span> }
      }
    </ng-template>

    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      @if (daftar().length === 0) {
        <app-kosong judul="Tidak ada antrean" sub="Daftarkan pasien atau ubah saringan untuk melihat kunjungan lain." />
      } @else {
        <!-- HP: kartu per pasien, tombol cukup besar untuk jempol -->
        <ul class="md:hidden divide-y divide-base-300">
          @for (k of daftar(); track k.id) {
            <li class="p-4">
              <div class="flex items-start gap-3">
                <span class="min-w-14 h-10 px-2 rounded-xl bg-primary/10 text-primary font-extrabold tabular-nums grid place-items-center">{{ k.tiket }}</span>
                <div class="min-w-0 flex-1">
                  <p class="font-semibold leading-snug">{{ k.nama }}</p>
                  <p class="text-xs text-base-content/70 mt-0.5">{{ klinik.namaPoli(k.poliId) }} · {{ k.penjamin }} · {{ k.jamJanji ?? k.jam }}</p>
                </div>
                <app-status-badge class="shrink-0" [status]="k.status" />
              </div>
              @if (k.status === 'REGISTERED' || k.status === 'WAITING') {
                <div class="flex gap-2 mt-3">
                  <ng-container *ngTemplateOutlet="tombolAksi; context: { $implicit: k, besar: true }" />
                </div>
              }
            </li>
          }
        </ul>
        <!-- Tablet dan layar lebar: tabel -->
        <div class="hidden md:block overflow-x-auto">
          <table class="table">
            <thead><tr><th>Tiket</th><th>Pasien</th><th>Poli</th><th>Daftar</th><th>Status</th><th class="text-right">Aksi</th></tr></thead>
            <tbody>
              @for (k of daftar(); track k.id) {
                <tr>
                  <td class="font-extrabold text-primary tabular-nums">{{ k.tiket }}</td>
                  <td class="whitespace-nowrap"><span class="font-semibold">{{ k.nama }}</span><span class="block text-xs text-base-content/70">{{ k.penjamin }}</span></td>
                  <td class="whitespace-nowrap">{{ klinik.namaPoli(k.poliId) }}</td>
                  <td class="tabular-nums">{{ k.jamJanji ?? k.jam }}</td>
                  <td><app-status-badge [status]="k.status" /></td>
                  <td>
                    <div class="flex justify-end gap-1.5 whitespace-nowrap">
                      <ng-container *ngTemplateOutlet="tombolAksi; context: { $implicit: k, besar: false }" />
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
})
export class Antrean {
  protected readonly klinik = inject(Klinik);
  protected readonly statusInfo = STATUS;
  protected readonly daftarStatus = Object.entries(STATUS);

  protected readonly poliId = signal(0);
  protected readonly status = signal('aktif');
  protected readonly proses = signal<number | null>(null);

  protected readonly daftar = computed(() =>
    this.klinik.kunjungan().filter((k) => {
      const cocokPoli = this.poliId() === 0 || k.poliId === this.poliId();
      const s = this.status();
      const cocokStatus = s === 'aktif' ? !SELESAI.includes(k.status) : s === 'semua' || k.status === s;
      return cocokPoli && cocokStatus;
    }),
  );

  protected async aksi(k: Kunjungan, tujuan: string, teks: string) {
    this.proses.set(k.id);
    await this.klinik.pindahStatus(k.id, tujuan, {}, `${k.tiket}: ${teks}.`);
    this.proses.set(null);
  }
}
