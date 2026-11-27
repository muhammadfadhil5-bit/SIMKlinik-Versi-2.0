import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Klinik } from '../../core/klinik';
import { Kunjungan } from '../../core/model';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

@Component({
  selector: 'app-form-triage',
  imports: [FormsModule, InfoPasien],
  template: `
    <form (ngSubmit)="simpan()" novalidate>
      <app-info-pasien [k]="k()" />
      <div class="grid grid-cols-2 lg:grid-cols-4 gap-3">
        @for (kolom of kolomVital; track kolom.nama) {
          <label class="block">
            <span class="block text-sm font-semibold mb-1.5">{{ kolom.label }}<span class="text-error"> *</span></span>
            <input class="input w-full" [name]="kolom.nama" [placeholder]="kolom.contoh" [attr.inputmode]="kolom.mode" [(ngModel)]="f[kolom.nama]" />
            @if (galat() && !f[kolom.nama]) { <span class="block text-xs text-error mt-1">Wajib diisi.</span> }
          </label>
        }
      </div>
      <div class="grid sm:grid-cols-2 gap-3 mt-3">
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Alergi</span><input class="input w-full" name="alergi" [(ngModel)]="f.alergi" /></label>
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Keluhan awal</span><input class="input w-full" name="keluhan" [(ngModel)]="f.keluhan" /></label>
      </div>
      <button class="btn btn-primary mt-5">Simpan dan kirim ke dokter</button>
    </form>
  `,
})
export class FormTriage implements OnInit {
  readonly k = input.required<Kunjungan>();
  private readonly klinik = inject(Klinik);

  protected readonly kolomVital = [
    { nama: 'tensi', label: 'Tensi (mmHg)', contoh: '120/80', mode: 'text' },
    { nama: 'nadi', label: 'Nadi (x/menit)', contoh: '80', mode: 'numeric' },
    { nama: 'suhu', label: 'Suhu (°C)', contoh: '36,5', mode: 'decimal' },
    { nama: 'berat', label: 'Berat (kg)', contoh: '60', mode: 'decimal' },
  ] as const;

  protected f = { tensi: '', nadi: '', suhu: '', berat: '', alergi: '-', keluhan: '' };
  protected readonly galat = signal(false);

  ngOnInit() {
    this.f.alergi = this.k().alergi ?? '-';
    this.f.keluhan = this.k().keluhan;
  }

  protected simpan() {
    const { keluhan, ...vital } = this.f;
    if (!(vital.tensi && vital.nadi && vital.suhu && vital.berat)) {
      this.galat.set(true);
      return;
    }
    const k = this.k();
    this.klinik.pindahStatus(k.id, 'IN_CONSULTATION', { vital, keluhan }, `${k.tiket} dikirim ke dokter.`);
  }
}

@Component({
  selector: 'app-triage',
  imports: [PageHeader, DaftarPasien, Kosong, FormTriage],
  template: `
    <app-page-header judul="Triage" sub="Catat tanda vital sebelum pasien masuk ke ruang dokter." />
    <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
      <app-daftar-pasien judul="Antrean triage" [daftar]="daftar()" [pilihId]="terpilih()[0]?.id" (pilih)="pilih.set($event)" kosong="Panggil pasien dari halaman Antrean." />
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @for (k of terpilih(); track k.id) { <app-form-triage [k]="k" /> } @empty { <app-kosong judul="Tidak ada pasien di triage" /> }
      </section>
    </div>
  `,
})
export class Triage {
  private readonly klinik = inject(Klinik);
  protected readonly pilih = signal<number | null>(null);
  protected readonly daftar = computed(() => this.klinik.kunjungan().filter((k) => k.status === 'TRIAGE'));
  /** Pasien terpilih dalam bentuk daftar berisi satu, supaya form dibuat ulang saat pasien berganti. */
  protected readonly terpilih = computed(() => {
    const k = this.daftar().find((x) => x.id === this.pilih()) ?? this.daftar()[0];
    return k ? [k] : [];
  });
}
