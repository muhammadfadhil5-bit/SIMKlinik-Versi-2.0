import { Component, computed, inject, input, output } from '@angular/core';
import { Inbox, LucideAngularModule } from 'lucide-angular';
import { Klinik } from '../core/klinik';
import { Kunjungan, punyaAlergi } from '../core/model';
import { STATUS } from '../data/klinik-data';

// Komponen kecil yang dipakai banyak halaman petugas.

@Component({
  selector: 'app-status-badge',
  template: `<span class="badge badge-sm whitespace-nowrap font-semibold" [class]="info().badge">{{ info().label }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<string>();
  protected readonly info = computed(() => STATUS[this.status()] ?? { label: this.status(), badge: 'badge-ghost' });
}

/** Judul halaman. Tombol atau saringan di kanan dimasukkan sebagai isi komponen. */
@Component({
  selector: 'app-page-header',
  template: `
    <div class="flex flex-wrap items-end justify-between gap-3 mb-6">
      <div>
        <h1 class="text-2xl font-extrabold tracking-tight">{{ judul() }}</h1>
        @if (sub()) { <p class="text-sm text-base-content/70 mt-1">{{ sub() }}</p> }
      </div>
      <ng-content />
    </div>
  `,
})
export class PageHeader {
  readonly judul = input.required<string>();
  readonly sub = input<string>();
}

@Component({
  selector: 'app-kosong',
  imports: [LucideAngularModule],
  template: `
    <div class="flex flex-col items-center text-center py-12 px-4 text-base-content/70">
      <lucide-icon [img]="ikon" class="size-9 mb-3 text-base-content/40" aria-hidden="true" />
      <p class="font-bold text-base-content">{{ judul() }}</p>
      @if (sub()) { <p class="text-sm mt-1 max-w-sm">{{ sub() }}</p> }
    </div>
  `,
})
export class Kosong {
  readonly judul = input.required<string>();
  readonly sub = input<string>();
  protected readonly ikon = Inbox;
}

/** Daftar pasien di sisi kiri halaman triage, dokter, lab, farmasi, dan kasir. */
@Component({
  selector: 'app-daftar-pasien',
  imports: [Kosong],
  template: `
    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      <h2 class="font-bold px-4 py-3 border-b border-base-300 flex items-center justify-between">
        {{ judul() }} <span class="badge badge-sm badge-neutral">{{ daftar().length }}</span>
      </h2>
      @if (daftar().length === 0) {
        <app-kosong judul="Belum ada pasien" [sub]="kosong()" />
      } @else {
        <ul class="divide-y divide-base-300">
          @for (k of daftar(); track k.id) {
            <li>
              <button type="button" (click)="pilih.emit(k.id)" [attr.aria-pressed]="pilihId() === k.id"
                class="w-full text-left px-4 py-3 flex items-center gap-3 transition-colors cursor-pointer"
                [class]="pilihId() === k.id ? 'bg-primary/10' : 'hover:bg-base-200'">
                <span class="font-extrabold text-primary tabular-nums w-14 shrink-0">{{ k.tiket }}</span>
                <span class="min-w-0">
                  <span class="block font-semibold truncate">{{ k.nama }}</span>
                  <span class="block text-xs text-base-content/70 truncate">{{ klinik.namaPoli(k.poliId) }} · {{ k.penjamin }}</span>
                </span>
              </button>
            </li>
          }
        </ul>
      }
    </section>
  `,
})
export class DaftarPasien {
  readonly judul = input.required<string>();
  readonly daftar = input.required<Kunjungan[]>();
  readonly pilihId = input<number | undefined>();
  readonly kosong = input<string>();
  readonly pilih = output<number>();
  protected readonly klinik = inject(Klinik);
}

@Component({
  selector: 'app-info-pasien',
  imports: [StatusBadge],
  template: `
    <div class="flex flex-wrap items-center justify-between gap-3 pb-4 mb-4 border-b border-base-300">
      <div>
        <p class="text-xl font-extrabold">{{ k().nama }}</p>
        <p class="text-sm text-base-content/70">{{ k().rm }} · {{ klinik.namaPoli(k().poliId) }} · {{ k().penjamin }}</p>
        <!-- Alergi dari data pasien (diisi perawat saat triage), tampil di semua halaman pelayanan -->
        @if (punyaAlergi(k().alergi)) {
          <p role="alert" class="badge badge-error mt-1.5 h-auto py-1 font-bold">⚠ Alergi: {{ k().alergi }}</p>
        } @else if (k().alergi === 'Tidak ada') {
          <p class="badge badge-ghost badge-sm mt-1.5">Tidak ada alergi</p>
        } @else {
          <p class="badge badge-warning badge-soft badge-sm mt-1.5">Alergi belum ditanyakan</p>
        }
      </div>
      <div class="text-right">
        <p class="text-2xl font-extrabold text-primary tabular-nums">{{ k().tiket }}</p>
        <app-status-badge [status]="k().status" />
      </div>
    </div>
  `,
})
export class InfoPasien {
  readonly k = input.required<Kunjungan>();
  protected readonly punyaAlergi = punyaAlergi;
  protected readonly klinik = inject(Klinik);
}

const WARNA_PESAN = { success: 'alert-success', info: 'alert-info', error: 'alert-error', warning: 'alert-warning' };

@Component({
  selector: 'app-toast',
  template: `
    @if (klinik.pesan(); as p) {
      <div class="toast toast-end z-[80]" role="status">
        <div class="alert shadow-lg max-w-xs whitespace-normal" [class]="warna[p.jenis]"><span>{{ p.teks }}</span></div>
      </div>
    }
  `,
})
export class Toast {
  protected readonly klinik = inject(Klinik);
  protected readonly warna = WARNA_PESAN;
}
