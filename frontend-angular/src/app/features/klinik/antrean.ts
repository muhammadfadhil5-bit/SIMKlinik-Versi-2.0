import { Component, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Klinik } from '../../core/klinik';
import { Kunjungan } from '../../core/model';
import { STATUS } from '../../data/klinik-data';
import { Kosong, PageHeader, StatusBadge } from '../../shared/ui';

const SELESAI = ['COMPLETED', 'CANCELLED', 'NO_SHOW'];

@Component({
  selector: 'app-antrean',
  imports: [FormsModule, NgTemplateOutlet, RouterLink, PageHeader, Kosong, StatusBadge],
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
          <a class="btn btn-ghost" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [routerLink]="['/staff/cetak/tiket', k.id]" aria-label="Cetak tiket antrean">Tiket</a>
          <button type="button" class="btn btn-primary" [class]="besar ? 'btn-sm flex-1' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'WAITING', 'pasien hadir')">Hadir</button>
          <button type="button" class="btn btn-ghost text-error" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'CANCELLED', 'kunjungan dibatalkan')">Batal</button>
        }
        @case ('WAITING') {
          <a class="btn btn-ghost" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [routerLink]="['/staff/cetak/tiket', k.id]" aria-label="Cetak tiket antrean">Tiket</a>
          <button type="button" class="btn btn-primary" [class]="besar ? 'btn-sm flex-1' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'TRIAGE', 'pasien dipanggil ke triage')">Panggil</button>
          <button type="button" class="btn btn-ghost text-error" [class]="besar ? 'btn-sm flex-1 border-base-300' : 'btn-xs'" [disabled]="proses() === k.id" (click)="aksi(k, 'NO_SHOW', 'pasien tidak hadir')">Tidak hadir</button>
        }
        @default { <span class="text-xs text-base-content/70">{{ statusInfo[k.status].lokasi }}</span> }
      }
    </ng-template>

    <!-- Booking online: reservasi belum punya nomor antrean. Nomor diberikan saat pasien konfirmasi datang di loket. -->
    @if (semuaReservasi().length) {
      <section class="bg-base-100 border border-info/40 rounded-box mb-4 overflow-hidden">
        <div class="flex flex-wrap items-center justify-between gap-2 px-4 py-3 border-b border-base-300 bg-info/5">
          <div>
            <h2 class="font-extrabold">Booking online belum datang <span class="badge badge-sm badge-info">{{ semuaReservasi().length }}</span></h2>
            <p class="text-xs text-base-content/70">Cocokkan kode booking dari HP pasien, lalu konfirmasi. Nomor antrean diberikan sesuai urutan datang.</p>
          </div>
          <input type="search" class="input input-sm w-full sm:w-56" aria-label="Cari kode booking atau nama"
            placeholder="Kode booking / nama" [ngModel]="cariBooking()" (ngModelChange)="cariBooking.set($event)" />
        </div>
        <ul class="divide-y divide-base-300">
          @for (k of reservasi(); track k.id) {
            <li class="px-4 py-3 flex flex-wrap items-center gap-3">
              <span class="font-extrabold tabular-nums tracking-wider text-info">{{ k.kodeBooking }}</span>
              <span class="min-w-0 flex-1">
                <span class="block font-semibold truncate">{{ k.nama }}</span>
                <span class="block text-xs text-base-content/70">{{ klinik.namaPoli(k.poliId) }} · {{ k.penjamin }} · janji {{ k.jamJanji }}</span>
              </span>
              <span class="flex gap-1.5">
                <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() === k.id" (click)="konfirmasiDatang(k)">Konfirmasi datang</button>
                <button type="button" class="btn btn-sm btn-ghost text-error" [disabled]="proses() === k.id" (click)="aksi(k, 'NO_SHOW', 'booking ditandai tidak datang')">Tidak datang</button>
              </span>
            </li>
          } @empty {
            <li class="px-4 py-3 text-sm text-base-content/60">Tidak ada booking yang cocok dengan "{{ cariBooking() }}".</li>
          }
        </ul>
      </section>
    }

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
  private readonly router = inject(Router);
  protected readonly statusInfo = STATUS;
  protected readonly daftarStatus = Object.entries(STATUS);

  protected readonly poliId = signal(0);
  protected readonly status = signal('aktif');
  protected readonly proses = signal<number | null>(null);

  protected readonly cariBooking = signal('');
  /** Booking online yang pasiennya belum konfirmasi datang (belum punya nomor antrean). */
  protected readonly semuaReservasi = computed(() =>
    this.klinik.kunjungan().filter((k) => k.belumKonfirmasi && k.status === 'REGISTERED' && (this.poliId() === 0 || k.poliId === this.poliId()))
      .sort((a, b) => (a.jamJanji ?? '').localeCompare(b.jamJanji ?? '')));
  protected readonly reservasi = computed(() => {
    const kata = this.cariBooking().trim().toUpperCase();
    return kata ? this.semuaReservasi().filter((k) => (k.kodeBooking ?? '').includes(kata) || k.nama.toUpperCase().includes(kata)) : this.semuaReservasi();
  });

  protected readonly daftar = computed(() =>
    this.klinik.kunjungan().filter((k) => {
      if (k.belumKonfirmasi && k.status === 'REGISTERED') return false;  // tampil di kotak booking online
      const cocokPoli = this.poliId() === 0 || k.poliId === this.poliId();
      const s = this.status();
      const cocokStatus = s === 'aktif' ? !SELESAI.includes(k.status) : s === 'semua' || k.status === s;
      return cocokPoli && cocokStatus;
    }),
  );

  /** Pasien booking online sudah tiba: beri nomor antrean (di belakang yang sudah datang) dan tampilkan nomornya. */
  protected async konfirmasiDatang(k: Kunjungan) {
    this.proses.set(k.id);
    const ok = await this.klinik.pindahStatus(k.id, 'WAITING');
    this.proses.set(null);
    if (!ok) return;
    const baru = this.klinik.kunjungan().find((x) => x.id === k.id);
    this.cariBooking.set('');
    this.klinik.beriTahu(`${k.kodeBooking} dikonfirmasi. Nomor antrean ${k.nama}: ${baru?.tiket ?? '-'}.`);
    // Pasien booking online butuh tiket fisik dengan nomor antrean barunya: langsung buka halaman cetak.
    this.router.navigate(['/staff/cetak/tiket', k.id]);
  }

  protected async aksi(k: Kunjungan, tujuan: string, teks: string) {
    this.proses.set(k.id);
    await this.klinik.pindahStatus(k.id, tujuan, {}, `${k.tiket}: ${teks}.`);
    this.proses.set(null);
  }
}
