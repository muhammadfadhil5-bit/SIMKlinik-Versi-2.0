import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';

export interface Rincian { metode: string; diterima: number; dikembalikan: number; transaksi: number }
export interface ShiftKasir {
  id: number; userNama: string; dibukaPada: string; modalAwal: number; ditutupPada: string | null; uangFisik: number | null; totalTunai: number;
  totalQris: number; totalDebit: number; returTunai: number; kasSeharusnya: number; selisih: number; jumlahTransaksi: number; catatan: string | null;
  terbuka: boolean; rincian: Rincian[] | null;
}

// Bar shift kasir (klinik): buka dengan modal awal, ringkasan berjalan per metode bayar, tutup dengan uang fisik.
// Pembayaran rawat jalan, IGD, dan rawat inap ditolak server bila kasir belum membuka shift.
@Component({
  selector: 'app-shift-bar',
  imports: [FormsModule],
  template: `
    @if (!dimuat()) {
      <span class="loading loading-spinner loading-sm text-primary"></span>
    } @else if (!shift()) {
      @if (!hanyaLihat()) {
        <section class="bg-base-100 border border-warning rounded-box p-4 mb-4 flex flex-wrap items-end gap-3">
          <div class="flex-1 min-w-60"><h2 class="font-extrabold">Buka shift kasir</h2><p class="text-sm text-base-content/70">Hitung uang di laci sebagai modal awal. Pembayaran (rawat jalan, IGD, rawat inap) baru bisa diterima setelah shift dibuka. Pasien BPJS tidak memerlukan shift.</p></div>
          <label class="block"><span class="text-xs font-semibold">Modal awal (Rp)</span><input type="number" min="0" class="input input-sm w-40" name="modal" [(ngModel)]="modal" /></label>
          <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="buka()">Buka shift</button>
        </section>
      }
    } @else if (shift(); as s) {
      <section class="bg-base-100 border border-base-300 rounded-box p-3 mb-4 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
        <span class="badge badge-success badge-soft">Shift terbuka</span>
        <span>{{ s.userNama }} · sejak {{ jam(s.dibukaPada) }} · modal {{ rp(s.modalAwal) }}</span>
        @for (r of s.rincian ?? []; track r.metode) { <span>{{ r.metode }} {{ rp(r.diterima) }}@if (r.dikembalikan) { (−{{ rp(r.dikembalikan) }}) }</span> }
        <span class="font-bold">Kas seharusnya {{ rp(s.kasSeharusnya) }}</span>
        <span class="flex-1"></span>
        <button type="button" class="btn btn-xs btn-ghost" (click)="muat()">Segarkan</button>
        <button type="button" class="btn btn-xs btn-outline" (click)="formTutup.set(!formTutup())">Tutup shift</button>
      </section>
      @if (formTutup()) {
        <section class="bg-base-100 border border-warning rounded-box p-4 mb-4 flex flex-wrap items-end gap-3">
          <label class="block"><span class="text-xs font-semibold">Uang fisik di laci (Rp)</span><input type="number" min="0" class="input input-sm w-44" name="fisik" [(ngModel)]="fisik" /></label>
          @if (fisik !== null) { <p class="text-sm">Selisih: <b [class.text-error]="selisih() !== 0" [class.text-success]="selisih() === 0">{{ selisih() > 0 ? '+' : '' }}{{ rp(selisih()) }}</b></p> }
          <input class="input input-sm flex-1 min-w-60" maxlength="300" name="catatan" placeholder="Catatan (wajib bila ada selisih)" [(ngModel)]="catatan" />
          <button type="button" class="btn btn-sm btn-warning" [disabled]="proses() || fisik === null" (click)="tutup()">Tutup shift</button>
        </section>
      }
    }
    @if (ringkasan(); as st) {
      <section role="status" class="alert alert-info alert-soft mb-4 block text-sm">
        <p class="font-bold">Shift ditutup · {{ st.jumlahTransaksi }} transaksi</p>
        <p>@for (r of st.rincian ?? []; track r.metode) { {{ r.metode }} {{ rp(r.diterima) }}@if (r.dikembalikan) { (dikembalikan {{ rp(r.dikembalikan) }}) } · }</p>
        <p>Kas seharusnya {{ rp(st.kasSeharusnya) }} · Uang fisik {{ rp(st.uangFisik ?? 0) }} · <b>Selisih {{ rp(st.selisih) }}</b>@if (st.catatan) { · {{ st.catatan }} }</p>
        <button type="button" class="btn btn-xs mt-1" (click)="ringkasan.set(null)">Tutup ringkasan</button>
      </section>
    }
  `,
})
export class ShiftBar {
  /** Kepala Klinik yang hanya memantau tidak membuka shift dari bar ini. */
  readonly hanyaLihat = input(false);
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly rp = rupiah;
  protected readonly shift = signal<ShiftKasir | null>(null);
  protected readonly dimuat = signal(false);
  protected readonly ringkasan = signal<ShiftKasir | null>(null);
  protected readonly formTutup = signal(false);
  protected readonly proses = signal(false);
  protected modal = 0;
  protected fisik: number | null = null;
  protected catatan = '';

  constructor() {
    this.muat();
    // Ringkasan berjalan ikut berubah setelah pembayaran di halaman ini, IGD, atau rawat inap.
    const t = setInterval(() => { if (!this.proses() && !this.formTutup()) this.muat(); }, 15000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  async muat() {
    try { this.shift.set(await this.api.get<ShiftKasir | null>('/shift')); } catch { /* biarkan */ }
    this.dimuat.set(true);
  }

  protected selisih() { return (Number(this.fisik) || 0) - (this.shift()?.kasSeharusnya ?? 0); }

  protected async buka() {
    await this.jalankan(async () => { this.shift.set(await this.api.post<ShiftKasir>('/shift/buka', { modalAwal: Number(this.modal) || 0 })); }, 'Shift dibuka.');
  }

  protected async tutup() {
    await this.jalankan(async () => {
      this.ringkasan.set(await this.api.post<ShiftKasir>('/shift/tutup', { uangFisik: Number(this.fisik), catatan: this.catatan || null }));
      this.shift.set(null);
      this.formTutup.set(false);
      this.fisik = null;
      this.catatan = '';
    }, 'Shift ditutup.');
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    try { await aksi(); this.klinik.beriTahu(pesan); }
    catch (e) { this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Perintah gagal.', 'error'); }
    finally { this.proses.set(false); }
  }

  protected jam(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }
}
