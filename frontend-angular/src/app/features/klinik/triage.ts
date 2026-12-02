import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { Kunjungan, TandaVital } from '../../core/model';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

@Component({
  selector: 'app-form-triage',
  imports: [FormsModule, InfoPasien],
  template: `
    <form (ngSubmit)="simpan()" novalidate>
      <app-info-pasien [k]="k()" />
      <fieldset class="contents" [disabled]="lihat()" [class.mode-lihat]="lihat()">
      <div class="grid grid-cols-2 lg:grid-cols-4 gap-3">
        @for (kolom of kolomVital; track kolom.nama) {
          <label class="block">
            <span class="block text-sm font-semibold mb-1.5">{{ kolom.label }}@if (kolom.wajib) {<span class="text-error"> *</span>}</span>
            <input class="input w-full" [name]="kolom.nama" [placeholder]="kolom.contoh" [attr.inputmode]="kolom.mode" [(ngModel)]="f[kolom.nama]" />
            @if (galat() && kolom.wajib && !f[kolom.nama]) { <span class="block text-xs text-error mt-1">Wajib diisi.</span> }
          </label>
        }
        <div class="block">
          <span class="block text-sm font-semibold mb-1.5">IMT</span>
          <p class="input w-full bg-base-200 tabular-nums" aria-live="polite">{{ imt() ? imt()!.nilai + ' · ' + imt()!.kategori : '-' }}</p>
        </div>
        <label class="block">
          <span class="block text-sm font-semibold mb-1.5">Skala nyeri (0–10)</span>
          <select class="select w-full" name="nyeri" [(ngModel)]="f.nyeri">
            <option value="">-</option>
            @for (n of skalaNyeri; track n.nilai) { <option [value]="n.nilai">{{ n.nilai }} · {{ n.arti }}</option> }
          </select>
        </label>
      </div>

      <!-- Alergi wajib ditanyakan; hasilnya disimpan ke data pasien dan muncul di kunjungan berikutnya -->
      <fieldset class="rounded-box border border-base-300 p-3 mt-3">
        <legend class="text-sm font-semibold px-1">Alergi obat / makanan<span class="text-error"> *</span></legend>
        <div class="flex flex-wrap gap-x-5 gap-y-2">
          <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="radio" class="radio radio-sm" name="adaAlergi" value="tidak" [(ngModel)]="adaAlergi" /> Tidak ada alergi</label>
          <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="radio" class="radio radio-sm radio-error" name="adaAlergi" value="ada" [(ngModel)]="adaAlergi" /> Ada alergi</label>
        </div>
        @if (adaAlergi === 'ada') {
          <input class="input w-full mt-2" name="alergi" maxlength="200" placeholder="Mis. Amoksisilin (gatal), seafood" [(ngModel)]="teksAlergi" />
        }
        @if (alergiTersimpan()) {
          <p class="text-xs text-base-content/60 mt-1.5">Tercatat dari kunjungan sebelumnya: <b>{{ k().alergi }}</b>. Tanyakan ulang, ubah bila berbeda.</p>
        }
        @if (galat() && !alergiValid()) { <span class="block text-xs text-error mt-1">Tanyakan alergi pasien, lalu pilih salah satu.</span> }
      </fieldset>
      <label class="block mt-3"><span class="block text-sm font-semibold mb-1.5">Keluhan awal</span><input class="input w-full" name="keluhan" [(ngModel)]="f.keluhan" /></label>
      <button class="btn btn-primary mt-5">Simpan dan kirim ke dokter</button>
      </fieldset>
    </form>
  `,
})
export class FormTriage implements OnInit {
  /** Kepala klinik membuka halaman ini hanya untuk memantau: isian dan tombol dinonaktifkan. */
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Perawat'));
  private readonly auth = inject(Auth);
  readonly k = input.required<Kunjungan>();
  private readonly klinik = inject(Klinik);

  protected readonly kolomVital = [
    { nama: 'tensi', label: 'Tensi (mmHg)', contoh: '120/80', mode: 'text', wajib: true },
    { nama: 'nadi', label: 'Nadi (x/menit)', contoh: '80', mode: 'numeric', wajib: true },
    { nama: 'suhu', label: 'Suhu (°C)', contoh: '36,5', mode: 'decimal', wajib: true },
    { nama: 'berat', label: 'Berat (kg)', contoh: '60', mode: 'decimal', wajib: true },
    { nama: 'tinggi', label: 'Tinggi (cm)', contoh: '165', mode: 'decimal', wajib: false },
    { nama: 'napas', label: 'Napas (x/menit)', contoh: '20', mode: 'numeric', wajib: false },
    { nama: 'spo2', label: 'SpO2 (%)', contoh: '98', mode: 'numeric', wajib: false },
  ] as const;
  protected readonly skalaNyeri = [
    { nilai: '0', arti: 'tidak nyeri' }, { nilai: '1', arti: 'ringan' }, { nilai: '2', arti: 'ringan' }, { nilai: '3', arti: 'ringan' },
    { nilai: '4', arti: 'sedang' }, { nilai: '5', arti: 'sedang' }, { nilai: '6', arti: 'sedang' },
    { nilai: '7', arti: 'berat' }, { nilai: '8', arti: 'berat' }, { nilai: '9', arti: 'berat' }, { nilai: '10', arti: 'sangat berat' },
  ];

  protected f = { tensi: '', nadi: '', suhu: '', berat: '', tinggi: '', napas: '', spo2: '', nyeri: '', keluhan: '' };
  /** '' = belum ditanyakan (wajib dipilih), 'tidak' = tidak ada alergi, 'ada' = ada (isi teksAlergi). */
  protected adaAlergi: '' | 'tidak' | 'ada' = '';
  protected teksAlergi = '';
  protected readonly galat = signal(false);
  /** Alergi yang sudah tercatat di data pasien dari kunjungan sebelumnya. */
  protected readonly alergiTersimpan = computed(() => { const a = this.k().alergi; return !!a && a !== '-'; });

  ngOnInit() {
    const a = this.k().alergi;
    if (a === 'Tidak ada') this.adaAlergi = 'tidak';
    else if (a && a !== '-') { this.adaAlergi = 'ada'; this.teksAlergi = a; }
    this.f.keluhan = this.k().keluhan;
  }

  /**
   * IMT = berat (kg) / tinggi (m)². Kategori memakai batas Kemenkes untuk dewasa Indonesia.
   * Pasien di bawah 18 tahun dinilai dengan grafik pertumbuhan anak, jadi hanya angkanya yang ditampilkan.
   */
  protected imt() {
    const berat = angka(this.f.berat), tinggi = angka(this.f.tinggi) / 100;
    if (!(berat > 0 && tinggi > 0.3)) return null;
    const n = berat / (tinggi * tinggi);
    const lahir = this.k().tglLahir;
    const anak = !!lahir && Date.now() - new Date(lahir).getTime() < 18 * 365.25 * 864e5;
    const kategori = anak ? 'anak: pakai grafik pertumbuhan'
      : n < 17 ? 'sangat kurus' : n < 18.5 ? 'kurus' : n <= 25 ? 'normal' : n <= 27 ? 'gemuk' : 'obesitas';
    return { nilai: n.toFixed(1).replace('.', ','), kategori };
  }

  protected alergiValid() { return this.adaAlergi === 'tidak' || (this.adaAlergi === 'ada' && this.teksAlergi.trim().length > 0); }

  protected simpan() {
    const { keluhan, ...ukur } = this.f;
    if (!(ukur.tensi && ukur.nadi && ukur.suhu && ukur.berat) || !this.alergiValid()) {
      this.galat.set(true);
      return;
    }
    const imt = this.imt();
    const vital: TandaVital = {
      ...ukur, imt: imt ? `${imt.nilai} (${imt.kategori})` : '',
      alergi: this.adaAlergi === 'tidak' ? 'Tidak ada' : this.teksAlergi.trim(),
    };
    const k = this.k();
    this.klinik.pindahStatus(k.id, 'IN_CONSULTATION', { vital, keluhan }, `${k.tiket} dikirim ke dokter.`);
  }
}

/** "36,5" atau "36.5" -> 36.5; kosong/tidak valid -> NaN. */
function angka(s: string) { return parseFloat((s ?? '').replace(',', '.')); }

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
