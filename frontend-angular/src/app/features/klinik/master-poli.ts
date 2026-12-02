import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { Api } from '../../core/api';
import { Outlet } from '../../core/outlet';
import { Poli, TarifCloud } from '../../core/model';
import { PageHeader } from '../../shared/ui';

interface FormPoli {
  id: number | null;
  kode: string;
  nama: string;
  prefix: string;
  tarif: string;
  deskripsi: string;
  aktif: boolean;
  kodeTarifErp: string;
}

const KOSONG: FormPoli = { id: null, kode: '', nama: '', prefix: '', tarif: '', deskripsi: '', aktif: true, kodeTarifErp: '' };

@Component({
  selector: 'app-master-poli',
  imports: [FormsModule, PageHeader],
  template: `
    <app-page-header judul="Master Poli" sub="Poli yang dinonaktifkan tidak muncul pada pendaftaran baru, tetapi riwayatnya tetap tersimpan." />
    @if (galat()['umum']) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat()['umum'] }}</p> }
    <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)] gap-4 items-start">
      <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
        <!-- HP: kartu per poli -->
        <ul class="md:hidden divide-y divide-base-300">
          @for (p of klinik.poli(); track p.id) {
            <li class="p-4" [class.opacity-60]="!p.aktif">
              <div class="flex items-start gap-3">
                <span class="size-10 shrink-0 rounded-xl bg-primary/10 text-primary font-extrabold grid place-items-center">{{ p.prefix }}</span>
                <div class="min-w-0 flex-1">
                  <p class="font-semibold leading-snug">{{ p.nama }}</p>
                  <p class="text-xs text-base-content/70">{{ p.kode }} · {{ rupiah(p.tarif) }}</p>
                </div>
                <span class="badge badge-sm" [class]="p.aktif ? 'badge-success' : 'badge-ghost'">{{ p.aktif ? 'Aktif' : 'Nonaktif' }}</span>
              </div>
              <div class="flex gap-2 mt-3">
                <button type="button" class="btn btn-sm flex-1 border-base-300 bg-base-100" (click)="ubah(p)">Ubah</button>
                <button type="button" class="btn btn-sm flex-1 border-base-300 bg-base-100" [disabled]="prosesId() === p.id" (click)="gantiAktif(p)">{{ p.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button>
              </div>
            </li>
          }
        </ul>
        <div class="hidden md:block overflow-x-auto">
          <table class="table">
            <thead><tr><th>Kode</th><th>Nama</th><th>Antrean</th><th class="text-right">Tarif</th><th>Status</th><th class="text-right">Aksi</th></tr></thead>
            <tbody>
              @for (p of klinik.poli(); track p.id) {
                <tr [class.opacity-60]="!p.aktif">
                  <td class="font-bold">{{ p.kode }}</td><td class="whitespace-nowrap">{{ p.nama }}</td><td>{{ p.prefix }}</td>
                  <td class="text-right tabular-nums">{{ rupiah(p.tarif) }}@if (p.kodeTarifErp) { <span class="block text-[10px] text-base-content/60">tarif pusat</span> }</td>
                  <td><span class="badge badge-sm" [class]="p.aktif ? 'badge-success' : 'badge-ghost'">{{ p.aktif ? 'Aktif' : 'Nonaktif' }}</span></td>
                  <td>
                    <div class="flex justify-end gap-1 whitespace-nowrap">
                      <button type="button" class="btn btn-xs btn-ghost" (click)="ubah(p)">Ubah</button>
                      <button type="button" class="btn btn-xs btn-ghost" [disabled]="prosesId() === p.id" (click)="gantiAktif(p)">{{ p.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </section>
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        <form id="form-poli" (ngSubmit)="simpan()" class="space-y-3 scroll-mt-20" novalidate>
          <h2 class="font-extrabold">{{ f.id ? 'Ubah ' + f.nama : 'Tambah poli' }}</h2>
          <div class="grid grid-cols-2 gap-3">
            <label class="block">
              <span class="block text-sm font-semibold mb-1.5">Kode<span class="text-error"> *</span></span>
              <input class="input w-full uppercase" maxlength="10" name="kode" [(ngModel)]="f.kode" />
              @if (galat()['kode']) { <span class="block text-xs text-error mt-1">{{ galat()['kode'] }}</span> }
            </label>
            <label class="block">
              <span class="block text-sm font-semibold mb-1.5">Huruf antrean<span class="text-error"> *</span></span>
              <input class="input w-full uppercase" maxlength="1" name="prefix" [(ngModel)]="f.prefix" />
              @if (galat()['prefix']) { <span class="block text-xs text-error mt-1">{{ galat()['prefix'] }}</span> }
            </label>
          </div>
          <label class="block">
            <span class="block text-sm font-semibold mb-1.5">Nama poli<span class="text-error"> *</span></span>
            <input class="input w-full" maxlength="100" name="nama" [(ngModel)]="f.nama" />
            @if (galat()['nama']) { <span class="block text-xs text-error mt-1">{{ galat()['nama'] }}</span> }
          </label>
          @if (outlet.modeOutlet()) {
            <label class="block">
              <span class="block text-sm font-semibold mb-1.5">Ikuti tarif pusat (ERP)</span>
              <select class="select w-full" name="kodeTarifErp" [(ngModel)]="f.kodeTarifErp" (ngModelChange)="pilihTarifPusat($event)">
                <option value="">Tidak, atur tarif sendiri</option>
                @for (t of tarifPusat(); track t.kode) { <option [value]="t.kode">{{ t.nama }} · {{ rupiah(t.harga) }}</option> }
              </select>
              <span class="block text-xs text-base-content/60 mt-1">Bila dipilih, tarif diperbarui otomatis saat pusat mengubah Master Tarif.</span>
            </label>
          }
          <label class="block">
            <span class="block text-sm font-semibold mb-1.5">Tarif konsultasi<span class="text-error"> *</span></span>
            <input type="number" min="1" class="input w-full" name="tarif" [(ngModel)]="f.tarif" [readOnly]="!!f.kodeTarifErp" [class.bg-base-200]="!!f.kodeTarifErp" />
            @if (galat()['tarif']) { <span class="block text-xs text-error mt-1">{{ galat()['tarif'] }}</span> }
          </label>
          <label class="block">
            <span class="block text-sm font-semibold mb-1.5">Deskripsi</span>
            <textarea class="textarea w-full" rows="2" maxlength="500" name="deskripsi" [(ngModel)]="f.deskripsi"></textarea>
          </label>
          <div class="flex gap-2">
            <button class="btn btn-primary flex-1" [disabled]="mengirim()">{{ mengirim() ? 'Menyimpan...' : 'Simpan' }}</button>
            @if (f.id) { <button type="button" class="btn btn-ghost" (click)="batal()">Batal</button> }
          </div>
        </form>
      </section>
    </div>
  `,
})
export class MasterPoli {
  protected readonly klinik = inject(Klinik);
  protected readonly outlet = inject(Outlet);
  private readonly api = inject(Api);
  protected readonly rupiah = rupiah;
  /** Tarif dari Master Tarif cloud ERP (hanya di server outlet; kosong bila belum pernah tersambung). */
  protected readonly tarifPusat = signal<TarifCloud[]>([]);

  constructor() {
    if (this.outlet.modeOutlet()) this.api.get<TarifCloud[]>('/sinkron/tarif-cloud').then((t) => this.tarifPusat.set(t)).catch(() => {});
  }

  protected pilihTarifPusat(kode: string) {
    const t = this.tarifPusat().find((x) => x.kode === kode);
    if (t) this.f.tarif = String(t.harga);
  }

  protected f: FormPoli = { ...KOSONG };
  protected readonly galat = signal<Record<string, string>>({});
  protected readonly mengirim = signal(false);
  protected readonly prosesId = signal<number | null>(null);

  protected ubah(p: Poli) {
    this.f = { ...p, tarif: String(p.tarif), deskripsi: p.deskripsi ?? '', kodeTarifErp: p.kodeTarifErp ?? '' };
    this.galat.set({});
    // Di HP form ada di bawah daftar: gulir ke form supaya petugas langsung melihatnya.
    if (!matchMedia('(min-width: 1024px)').matches) document.getElementById('form-poli')?.scrollIntoView({ behavior: 'smooth' });
  }

  protected batal() {
    this.f = { ...KOSONG };
    this.galat.set({});
  }

  protected async simpan() {
    const kode = this.f.kode.trim().toUpperCase();
    const prefix = this.f.prefix.trim().toUpperCase();
    const g: Record<string, string> = {};
    if (!kode) g['kode'] = 'Kode wajib diisi.';
    if (this.f.nama.trim().length < 3) g['nama'] = 'Nama minimal 3 huruf.';
    if (!/^[A-Z]$/.test(prefix)) g['prefix'] = 'Isi satu huruf.';
    if (!(Number(this.f.tarif) > 0)) g['tarif'] = 'Tarif harus lebih dari 0.';
    this.galat.set(g);
    if (Object.keys(g).length) return;

    this.mengirim.set(true);
    try {
      await this.klinik.simpanPoli({
        id: this.f.id, kode, prefix, nama: this.f.nama.trim(), tarif: Number(this.f.tarif),
        deskripsi: this.f.deskripsi, aktif: this.f.aktif, kodeTarifErp: this.f.kodeTarifErp || null,
      });
      this.klinik.beriTahu(this.f.id ? 'Poli berhasil diubah.' : 'Poli baru ditambahkan.');
      this.f = { ...KOSONG };
    } catch (e) {
      this.tampilkanGagal(e);
    } finally {
      this.mengirim.set(false);
    }
  }

  protected async gantiAktif(p: Poli) {
    this.prosesId.set(p.id);
    this.galat.set({});
    try {
      await this.klinik.simpanPoli({ ...p, aktif: !p.aktif });
      this.klinik.beriTahu(`${p.nama} ${p.aktif ? 'dinonaktifkan' : 'diaktifkan'}.`, 'info');
    } catch (e) {
      this.galat.set({ umum: e instanceof ApiError ? e.message : 'Perubahan gagal.' });
    } finally {
      this.prosesId.set(null);
    }
  }

  private tampilkanGagal(e: unknown) {
    const err = e instanceof ApiError ? e : new ApiError('Penyimpanan gagal.', 0);
    if (err.status === 409 && err.message.startsWith('Kode')) this.galat.set({ kode: err.message });
    else if (err.status === 409 && err.message.startsWith('Huruf')) this.galat.set({ prefix: err.message });
    else this.galat.set({ umum: err.message });
  }
}
