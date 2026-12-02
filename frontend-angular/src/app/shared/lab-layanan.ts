import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../core/api';
import { Auth } from '../core/auth';
import { Klinik } from '../core/klinik';

export interface LabLayanan {
  id: number; konteks: 'IGD' | 'RI'; refId: number; nomor: string; namaPasien: string; rm: string; pemeriksaanId: number; nama: string; harga: number;
  rujukan: string | null; status: 'DIMINTA' | 'SELESAI' | 'BATAL'; hasil: string | null; catatan: string | null; dimintaOleh: string; dimintaPada: string;
  diprosesOleh: string | null; diprosesPada: string | null; alasanBatal: string | null;
}

// Order lab pasien IGD / rawat inap: dokter meminta, petugas lab mengisi hasil (halaman Laboratorium). Masuk tagihan bila tidak dibatalkan.
@Component({
  selector: 'app-lab-layanan',
  imports: [FormsModule],
  template: `
    <h3 class="font-extrabold mt-5">Pemeriksaan lab <span class="font-normal text-sm text-base-content/60">(masuk tagihan)</span></h3>
    @if (daftar().length) {
      <ul class="mt-2 divide-y divide-base-300 border border-base-300 rounded-lg text-sm">
        @for (l of daftar(); track l.id) {
          <li class="px-3 py-2 flex flex-wrap justify-between gap-2" [class.opacity-60]="l.status === 'BATAL'">
            <span class="min-w-0"><b>{{ l.nama }}</b>@if (tampilHarga()) { · {{ rp(l.harga) }} } · {{ l.dimintaOleh }}
              @if (l.hasil) { <span class="block">Hasil: {{ l.hasil }} @if (l.rujukan) { <span class="text-base-content/60">(rujukan {{ l.rujukan }})</span> }</span> }
              @if (l.alasanBatal) { <span class="block text-xs text-error">Batal: {{ l.alasanBatal }}</span> }
            </span>
            <span class="flex items-center gap-1.5">
              <span class="badge badge-sm" [class]="l.status === 'SELESAI' ? 'badge-success' : l.status === 'BATAL' ? 'badge-ghost' : 'badge-warning'">{{ l.status === 'DIMINTA' ? 'Menunggu hasil' : l.status === 'SELESAI' ? 'Selesai' : 'Batal' }}</span>
              @if (l.status === 'DIMINTA' && dokter()) { <button type="button" class="btn btn-ghost btn-xs text-error" [disabled]="proses()" (click)="batal(l)">Batalkan</button> }
            </span>
          </li>
        }
      </ul>
    } @else { <p class="text-sm text-base-content/60 mt-1">Belum ada order lab.</p> }
    @if (aktif() && dokter()) {
      <div class="flex gap-2 mt-2">
        <select class="select select-sm flex-1" name="labLayanan" [(ngModel)]="pilih">
          <option [ngValue]="0">Pilih pemeriksaan</option>
          @for (l of klinik.lab(); track l.id) { <option [ngValue]="l.id">{{ l.nama }}</option> }
        </select>
        <button type="button" class="btn btn-sm btn-outline btn-primary" [disabled]="!pilih || proses()" (click)="order()">Minta ke lab</button>
      </div>
    }
    @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
  `,
})
export class LabLayananPasien {
  readonly konteks = input.required<'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  readonly aktif = input(true);
  readonly tampilHarga = input(false);
  readonly berubah = output<void>();
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  protected readonly daftar = signal<LabLayanan[]>([]);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected pilih = 0;
  protected readonly dokter = computed(() => (this.auth.user()?.roles ?? []).includes('Dokter'));

  constructor() { effect(() => { this.konteks(); this.refId(); this.galat.set(''); this.muat(); }); }

  private async muat() {
    try { this.daftar.set(await this.api.get<LabLayanan[]>(`/lab-layanan?konteks=${this.konteks()}&refId=${this.refId()}`)); } catch { /* biarkan */ }
  }

  protected order() { return this.jalankan(() => this.api.post<LabLayanan[]>('/lab-layanan', { konteks: this.konteks(), refId: this.refId(), pemeriksaanId: Number(this.pilih) }), 'Order lab terkirim.'); }

  protected batal(l: LabLayanan) {
    const alasan = prompt(`Alasan membatalkan order ${l.nama}?`);
    if (!alasan?.trim()) return;
    return this.jalankan(() => this.api.post<LabLayanan[]>(`/lab-layanan/${l.id}/batal`, { alasan }), 'Order lab dibatalkan.');
  }

  private async jalankan(aksi: () => Promise<LabLayanan[]>, pesan: string) {
    this.proses.set(true); this.galat.set('');
    try { this.daftar.set(await aksi()); this.pilih = 0; this.klinik.beriTahu(pesan); this.berubah.emit(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected rp(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
}
