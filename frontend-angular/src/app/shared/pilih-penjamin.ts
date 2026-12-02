import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../core/api';
import { Auth } from '../core/auth';
import { Klinik } from '../core/klinik';

export interface PilihanPenjamin { id: number | null; kategori: string; nama: string; nomorKartu: string | null; keterangan: string | null }

/** Label pilihan penjamin, mis. "Asuransi Swasta · Prudential · 123456". */
export const labelPenjamin = (p: PilihanPenjamin) =>
  p.kategori === 'Umum' ? 'Umum (bayar sendiri)' : `${p.kategori === 'BPJS Kesehatan' ? 'BPJS Kesehatan' : `Asuransi ${p.nama}`}${p.nomorKartu ? ' · ' + p.nomorKartu : ''}`;

// Pilih penjamin episode dari penjamin milik pasien (multi-penjamin). Default = penjamin episode sebelumnya (kategori).
// Pendaftaran / kepala klinik bisa menambah penjamin pasien (kartu BPJS, polis asuransi) langsung dari sini.
@Component({
  selector: 'app-pilih-penjamin',
  imports: [FormsModule],
  template: `
    <div class="flex gap-2 items-center">
      <select class="select select-sm flex-1" [name]="'penjamin' + pasienId()" [ngModel]="pilih()" (ngModelChange)="ubah($event)">
        @for (p of daftar(); track $index) { <option [ngValue]="$index">{{ label(p) }}</option> }
      </select>
      @if (bolehTambah()) { <button type="button" class="btn btn-sm btn-ghost" (click)="form.set(!form())">+ penjamin</button> }
    </div>
    @if (form()) {
      <div class="grid sm:grid-cols-[150px_1fr_1fr_auto] gap-2 mt-2 items-end text-sm">
        <select class="select select-sm" name="pjKat" [(ngModel)]="isi.kategori"><option value="BPJS Kesehatan">BPJS Kesehatan</option><option value="Asuransi Swasta">Asuransi swasta</option></select>
        @if (isi.kategori === 'Asuransi Swasta') { <input class="input input-sm" name="pjNama" maxlength="100" placeholder="Nama asuransi, mis. Prudential" [(ngModel)]="isi.nama" /> }
        @else { <span class="text-xs text-base-content/60 self-center">BPJS Kesehatan</span> }
        <input class="input input-sm" name="pjNo" maxlength="40" placeholder="No. kartu / polis" [(ngModel)]="isi.nomorKartu" />
        <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="tambah()">Simpan</button>
      </div>
    }
    @if (galat()) { <p class="text-error text-xs mt-1">{{ galat() }}</p> }
  `,
})
export class PilihPenjamin {
  readonly pasienId = input.required<number>();
  /** Kategori default (penjamin episode sebelumnya): Umum / BPJS Kesehatan / Asuransi Swasta. */
  readonly bawaan = input('Umum');
  readonly pilihan = output<PilihanPenjamin>();
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  private readonly klinik = inject(Klinik);
  protected readonly daftar = signal<PilihanPenjamin[]>([]);
  protected readonly pilih = signal(0);
  protected readonly form = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isi = { kategori: 'Asuransi Swasta', nama: '', nomorKartu: '' };
  protected readonly label = labelPenjamin;
  protected readonly bolehTambah = () => { const r = this.auth.user()?.roles ?? []; return r.includes('Pendaftaran') || r.includes('KepalaKlinik'); };

  constructor() { effect(() => { const id = this.pasienId(); const b = this.bawaan(); this.muat(id, b); }); }

  private async muat(id: number, bawaan: string, pilihId?: number | null) {
    try {
      const d = await this.api.get<PilihanPenjamin[]>(`/penjamin/pasien/${id}`);
      this.daftar.set(d);
      const i = pilihId !== undefined ? d.findIndex((p) => p.id === pilihId) : d.findIndex((p) => p.kategori === bawaan);
      this.ubah(i >= 0 ? i : 0);
    } catch { /* biarkan */ }
  }

  protected ubah(i: number) { this.pilih.set(i); const p = this.daftar()[i]; if (p) this.pilihan.emit(p); }

  protected async tambah() {
    this.proses.set(true); this.galat.set('');
    try {
      const nama = this.isi.kategori === 'BPJS Kesehatan' ? 'BPJS Kesehatan' : this.isi.nama;
      const d = await this.api.post<PilihanPenjamin[]>(`/penjamin/pasien/${this.pasienId()}`, { kategori: this.isi.kategori, nama, nomorKartu: this.isi.nomorKartu || null });
      const baru = d.find((p) => p.kategori === this.isi.kategori && p.nama === nama && (p.nomorKartu ?? '') === this.isi.nomorKartu);
      this.form.set(false); this.isi = { kategori: 'Asuransi Swasta', nama: '', nomorKartu: '' };
      await this.muat(this.pasienId(), this.bawaan(), baru?.id ?? null);
      this.klinik.beriTahu('Penjamin pasien ditambahkan.');
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Gagal menambah penjamin.'); }
    finally { this.proses.set(false); }
  }
}
