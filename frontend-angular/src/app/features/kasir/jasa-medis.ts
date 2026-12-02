import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { PageHeader } from '../../shared/ui';

interface Baris { tindakanId: number; waktu: string; konteks: string; namaPasien: string; tindakan: string; peran: string; fee: number; status: string; alasanBatal: string | null }
interface Petugas { userId: string; nama: string; peran: string; jumlahTindakan: number; totalFee: number; feeBatal: number; rincian: Baris[] | null }
interface Rekap { periode: string; total: number; petugas: Petugas[] }

const KONTEKS: Record<string, string | undefined> = { RJ: 'Rawat jalan', IGD: 'IGD', RI: 'Rawat inap' };

// Rekap jasa medis (fee tindakan) per bulan. Dokter/perawat melihat miliknya; kepala klinik melihat semua petugas cabang.
// Nilainya ikut terkirim ke cloud ERP dan langsung masuk komponen jasa medis payroll (HR menerbitkan slip, Keuangan membayar).
@Component({
  selector: 'app-jasa-medis',
  imports: [FormsModule, PageHeader],
  template: `
    <app-page-header judul="Jasa Medis" [sub]="semua() ? 'Rekap jasa medis tindakan semua petugas cabang per bulan.' : 'Rekap jasa medis tindakan Anda per bulan (komponen gaji di payroll pusat).'" />
    <div class="flex items-end gap-2 mb-4">
      <label class="block"><span class="text-xs font-semibold">Periode</span><input type="month" class="input input-sm" [(ngModel)]="periode" /></label>
      <button type="button" class="btn btn-sm btn-primary" (click)="muat()">Tampilkan</button>
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }
    @if (data(); as d) {
      <section class="bg-base-100 border border-base-300 rounded-box p-4 mb-4">
        <p class="text-sm text-base-content/70">Total jasa medis {{ d.periode }}</p>
        <p class="text-3xl font-extrabold">{{ rp(d.total) }}</p>
      </section>
      @for (p of d.petugas; track p.userId) {
        <section class="bg-base-100 border border-base-300 rounded-box mb-3 overflow-x-auto">
          <div class="flex flex-wrap justify-between gap-2 px-4 pt-3">
            <p class="font-extrabold">{{ p.nama }} <span class="badge badge-sm">{{ p.peran }}</span></p>
            <p class="text-sm">{{ p.jumlahTindakan }} tindakan · <b>{{ rp(p.totalFee) }}</b>@if (p.feeBatal) { <span class="text-error"> · batal {{ rp(p.feeBatal) }}</span> }</p>
          </div>
          <table class="table table-sm">
            <thead><tr><th>Waktu</th><th>Layanan</th><th>Pasien</th><th>Tindakan</th><th>Sebagai</th><th class="text-right">Fee</th></tr></thead>
            <tbody>
              @for (b of p.rincian ?? []; track b.tindakanId) {
                <tr [class.opacity-50]="b.status !== 'AKTIF'">
                  <td class="text-xs">{{ jam(b.waktu) }}</td><td>{{ konteks[b.konteks] ?? b.konteks }}</td><td>{{ b.namaPasien }}</td>
                  <td>{{ b.tindakan }}@if (b.status !== 'AKTIF') { <span class="block text-xs text-error">Batal: {{ b.alasanBatal }}</span> }</td>
                  <td>{{ b.peran }}</td><td class="text-right tabular-nums" [class.line-through]="b.status !== 'AKTIF'">{{ rp(b.fee) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </section>
      } @empty { <p class="text-sm text-base-content/60">Belum ada jasa medis pada periode ini.</p> }
    }
  `,
})
export class JasaMedis {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  protected readonly konteks = KONTEKS;
  protected readonly data = signal<Rekap | null>(null);
  protected readonly galat = signal('');
  protected periode = (() => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`; })();
  /** Kepala klinik (bukan dokter/perawat) melihat rekap semua petugas. */
  protected readonly semua = computed(() => {
    const r = this.auth.user()?.roles ?? [];
    return r.includes('KepalaKlinik') && !r.includes('Dokter') && !r.includes('Perawat');
  });

  constructor() { this.muat(); }

  protected async muat() {
    this.galat.set('');
    try { this.data.set(await this.api.get<Rekap>(`/jasa-medis${this.semua() ? '' : '/saya'}?periode=${this.periode}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Rekap gagal dimuat.'); }
  }

  protected rp(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
  protected jam(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
