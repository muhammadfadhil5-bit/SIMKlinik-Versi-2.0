import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import { Api, ApiError } from '../core/api';
import { Consent, RekamMedisPasien, jamTanggal } from '../core/layanan';

/** Riwayat berobat seorang pasien (rawat jalan, IGD, rawat inap, consent). Dimuat saat dibuka supaya ringan. */
@Component({
  selector: 'app-riwayat-berobat',
  imports: [RouterLink],
  template: `
    <div class="rounded-box border border-base-300">
      <button type="button" class="w-full flex items-center justify-between px-3 py-2 text-sm font-bold" [attr.aria-expanded]="buka()" (click)="toggle()">
        Riwayat berobat pasien <span class="font-normal text-base-content/60">{{ buka() ? '▲' : '▼' }}</span>
      </button>
      @if (buka()) {
        <div class="px-3 pb-3 text-sm space-y-3 max-h-96 overflow-y-auto">
          @if (memuat()) { <span class="loading loading-spinner loading-sm"></span> }
          @if (galat()) { <p class="text-error">{{ galat() }}</p> }
          @if (data(); as d) {
            @if (!d.rawatJalan.length && !d.igd.length && !d.rawatInap.length) { <p class="text-base-content/60">Belum ada riwayat.</p> }
            @for (r of d.rawatInap; track r.id) {
              <div class="border-l-4 border-info pl-2">
                <p class="font-semibold">{{ jam(r.masuk) }} · Rawat inap {{ r.nomor }} · {{ r.kamar }}</p>
                <p>Masuk: {{ r.diagnosisMasuk }}@if (r.diagnosisAkhir) { · Akhir: {{ r.diagnosisAkhir }} }@if (r.caraPulang) { · {{ r.caraPulang }} }</p>
              </div>
            }
            @for (g of d.igd; track g.id) {
              <div class="border-l-4 border-error pl-2">
                <p class="font-semibold">{{ g.tanggal }} · IGD {{ g.nomor }} · triase {{ g.triase ?? '-' }}</p>
                <p>{{ g.keluhanUtama }}@if (g.diagnosisKerja) { · Dx: {{ g.diagnosisKerja }} }@if (g.disposisi) { · {{ g.disposisi }} }</p>
              </div>
            }
            @for (k of d.rawatJalan; track k.id) {
              @if (k.id !== kecualiKunjunganId()) {
                <div class="border-l-4 border-primary pl-2">
                  <p class="font-semibold">{{ k.tanggal }} · {{ k.poli }} · {{ k.dokter ?? '-' }}
                    @if (k.status === 'COMPLETED' || k.status === 'BILLING') { <a class="link link-primary text-xs font-normal ml-1" [routerLink]="['/staff/cetak/resume', k.id]">resume</a> }</p>
                  <p>@if (k.diagnosis) { Dx {{ k.diagnosis }} · }{{ k.asesmen || k.keluhan || '-' }}</p>
                  @if (k.resep.length) { <p class="text-base-content/70">Resep: {{ k.resep.join('; ') }}</p> }
                  @if (k.hasilLab.length) { <p class="text-base-content/70">Lab: {{ k.hasilLab.join('; ') }}</p> }
                </div>
              }
            }
            @if (d.consent.length) {
              <p class="font-semibold pt-1">Informed consent</p>
              @for (c of d.consent; track c.id) {
                <p class="text-base-content/80">{{ jam(c.waktu) }} · {{ c.tindakan }} · <b [class]="c.keputusan === 'SETUJU' ? 'text-success' : 'text-error'">{{ c.keputusan }}</b> ({{ c.namaPenandatangan }}, {{ c.hubungan }})</p>
              }
            }
          }
        </div>
      }
    </div>
  `,
})
export class RiwayatBerobat {
  readonly pasienId = input.required<number>();
  /** Kunjungan yang sedang dibuka tidak perlu ikut ditampilkan di riwayat. */
  readonly kecualiKunjunganId = input<number | null>(null);
  private readonly api = inject(Api);
  protected readonly jam = jamTanggal;
  protected readonly buka = signal(false);
  protected readonly memuat = signal(false);
  protected readonly galat = signal('');
  protected readonly data = signal<RekamMedisPasien | null>(null);

  constructor() {
    // Pasien berganti: tutup dan kosongkan supaya tidak menampilkan riwayat pasien lain.
    effect(() => { this.pasienId(); this.buka.set(false); this.data.set(null); });
  }

  protected async toggle() {
    this.buka.set(!this.buka());
    if (!this.buka() || this.data()) return;
    this.memuat.set(true);
    this.galat.set('');
    try { this.data.set(await this.api.get<RekamMedisPasien>(`/rekam-medis/pasien/${this.pasienId()}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Riwayat gagal dimuat.'); }
    finally { this.memuat.set(false); }
  }
}

const HUBUNGAN = ['Pasien sendiri', 'Suami/istri', 'Orang tua', 'Anak', 'Saudara', 'Wali'];

/** Informed consent: daftar persetujuan/penolakan tindakan untuk satu kunjungan, plus form menambah. */
@Component({
  selector: 'app-informed-consent',
  imports: [FormsModule],
  template: `
    <div class="rounded-box border border-base-300">
      <button type="button" class="w-full flex items-center justify-between px-3 py-2 text-sm font-bold" [attr.aria-expanded]="buka()" (click)="toggle()">
        Informed consent @if (daftar().length) { <span class="badge badge-sm">{{ daftar().length }}</span> }
        <span class="font-normal text-base-content/60 ml-auto">{{ buka() ? '▲' : '▼' }}</span>
      </button>
      @if (buka()) {
        <div class="px-3 pb-3 space-y-3 text-sm">
          @for (c of daftar(); track c.id) {
            <div class="rounded bg-base-200 p-2">
              <p><b>{{ c.tindakan }}</b> · <b [class]="c.keputusan === 'SETUJU' ? 'text-success' : 'text-error'">{{ c.keputusan }}</b></p>
              <p class="text-base-content/70">{{ c.namaPenandatangan }} ({{ c.hubungan }})@if (c.saksi) { · saksi {{ c.saksi }} } · {{ c.dokterNama }} · {{ jam(c.waktu) }}</p>
            </div>
          }
          @if (bolehTambah() && tenagaKesehatan()) {
            <form class="grid sm:grid-cols-2 gap-2" (ngSubmit)="simpan()" novalidate>
              <input class="input input-sm sm:col-span-2" name="tindakan" maxlength="300" placeholder="Tindakan (mis. heacting luka 3 jahitan)" [(ngModel)]="f.tindakan" />
              <textarea class="textarea textarea-sm sm:col-span-2" rows="2" name="risiko" maxlength="1000" placeholder="Penjelasan tujuan, risiko, dan alternatif yang disampaikan" [(ngModel)]="f.penjelasanRisiko"></textarea>
              <input class="input input-sm" name="penandatangan" maxlength="150" placeholder="Nama penandatangan" [(ngModel)]="f.namaPenandatangan" />
              <select class="select select-sm" name="hubungan" [(ngModel)]="f.hubungan">@for (h of hubungan; track h) { <option [value]="h">{{ h }}</option> }</select>
              <input class="input input-sm" name="saksi" maxlength="150" placeholder="Saksi (opsional)" [(ngModel)]="f.saksi" />
              <select class="select select-sm" name="keputusan" [(ngModel)]="f.keputusan"><option value="SETUJU">Setuju</option><option value="MENOLAK">Menolak</option></select>
              @if (galat()) { <p class="text-error text-xs sm:col-span-2">{{ galat() }}</p> }
              <button class="btn btn-sm btn-outline btn-primary sm:col-span-2" [disabled]="menyimpan()">Simpan consent</button>
            </form>
          }
        </div>
      }
    </div>
  `,
})
export class FormInformedConsent {
  readonly konteks = input.required<'RJ' | 'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  readonly bolehTambah = input(true);
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  /** Informed consent dicatat dokter / perawat yang menjelaskan tindakan (server juga hanya menerima dua peran ini). */
  protected readonly tenagaKesehatan = computed(() => (this.auth.user()?.roles ?? []).some((r) => r === 'Dokter' || r === 'Perawat'));
  protected readonly jam = jamTanggal;
  protected readonly hubungan = HUBUNGAN;
  protected readonly buka = signal(false);
  protected readonly daftar = signal<Consent[]>([]);
  protected readonly menyimpan = signal(false);
  protected readonly galat = signal('');
  protected f = this.kosong();

  constructor() {
    effect(() => { this.refId(); this.buka.set(false); this.daftar.set([]); this.f = this.kosong(); });
  }

  private kosong() { return { tindakan: '', penjelasanRisiko: '', namaPenandatangan: '', hubungan: HUBUNGAN[0], saksi: '', keputusan: 'SETUJU' }; }

  protected async toggle() {
    this.buka.set(!this.buka());
    if (this.buka()) this.daftar.set(await this.api.get<Consent[]>(`/rekam-medis/consent?konteks=${this.konteks()}&refId=${this.refId()}`).catch(() => []));
  }

  protected async simpan() {
    this.menyimpan.set(true);
    this.galat.set('');
    try {
      const c = await this.api.post<Consent>('/rekam-medis/consent', { ...this.f, saksi: this.f.saksi || null, konteks: this.konteks(), refId: this.refId() });
      this.daftar.update((d) => [c, ...d]);
      this.f = this.kosong();
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Consent gagal disimpan.'); }
    finally { this.menyimpan.set(false); }
  }
}
