import { Component, DestroyRef, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../core/api';
import { cocokAlergi } from '../core/alergi';
import { Auth } from '../core/auth';
import { Klinik } from '../core/klinik';
import { punyaAlergi } from '../core/model';

export interface ResepLayanan {
  id: number; konteks: 'IGD' | 'RI'; refId: number; nomor: string; namaPasien: string; rm: string; alergi: string | null;
  obatId: number; namaObat: string; jumlah: number; aturan: string; harga: number; status: 'DIMINTA' | 'DISERAHKAN' | 'BATAL';
  peringatanAlergi: string | null; dimintaOleh: string; dimintaPada: string; diprosesOleh: string | null; diprosesPada: string | null;
  alasanBatal: string | null; racikan: string | null; bhp: boolean;
}

const LABEL = { DIMINTA: 'Menunggu farmasi', DISERAHKAN: 'Diserahkan', BATAL: 'Batal' };
const BADGE = { DIMINTA: 'badge-warning', DISERAHKAN: 'badge-success', BATAL: 'badge-ghost' };

// Resep obat pasien IGD / rawat inap: dokter meminta obat, farmasi menyerahkan, obat yang diserahkan masuk tagihan.
// Dipakai di halaman IGD dan Rawat Inap. Harga hanya ditampilkan bila tampilHarga (kasir), tidak ke dokter.
@Component({
  selector: 'app-resep-layanan',
  imports: [FormsModule],
  template: `
    <h3 class="font-extrabold mt-5">Resep obat <span class="font-normal text-sm text-base-content/60">(diserahkan farmasi, masuk tagihan)</span> @if (auth.lihatKlinis()) { <span class="badge badge-xs badge-info badge-soft align-middle ml-1">Mode lihat saja</span> }</h3>
    @if (daftar().length) {
      <ul class="mt-2 divide-y divide-base-300 border border-base-300 rounded-lg text-sm">
        @for (r of daftar(); track r.id) {
          <li class="px-3 py-2 flex flex-wrap items-center justify-between gap-2" [class.opacity-60]="r.status === 'BATAL'">
            <span class="min-w-0">
              @if (r.bhp) { <span class="badge badge-xs badge-info badge-soft mr-1">BHP</span> }@if (r.racikan) { <span class="badge badge-xs badge-secondary badge-soft mr-1">{{ r.racikan }}</span> }
              <b>{{ r.namaObat }}</b> · {{ r.jumlah }} · {{ r.aturan }}@if (tampilHarga()) { · {{ rupiah(r.harga * r.jumlah) }} }
              <span class="block text-xs text-base-content/60">{{ r.dimintaOleh }}, {{ jam(r.dimintaPada) }}@if (r.diprosesOleh) { · {{ r.status === 'BATAL' ? 'dibatalkan' : 'diserahkan' }} {{ r.diprosesOleh }} {{ jam(r.diprosesPada!) }} }@if (r.alasanBatal) { ({{ r.alasanBatal }}) }</span>
              @if (r.peringatanAlergi) { <span class="block text-xs text-error font-semibold">⚠ {{ r.peringatanAlergi }}</span> }
            </span>
            <span class="flex items-center gap-1.5">
              <span class="badge badge-sm" [class]="badge[r.status]">{{ label[r.status] }}</span>
              @if (r.status === 'DIMINTA' && dokter()) {
                <button type="button" class="btn btn-ghost btn-xs text-error" [disabled]="proses()" (click)="batal(r)">Batalkan</button>
              }
            </span>
          </li>
        }
      </ul>
      @if (tampilHarga() && totalDiserahkan() > 0) { <p class="text-sm text-right mt-1">Obat diserahkan: <b>{{ rupiah(totalDiserahkan()) }}</b></p> }
    } @else {
      <p class="text-sm text-base-content/60 mt-1">Belum ada resep.</p>
    }

    @if (aktif() && (dokter() || perawat())) {
      @if (punyaAlergi(alergi())) { <p class="text-xs text-error font-semibold mt-2">Pasien alergi: {{ alergi() }}.</p> }
      <div class="flex flex-wrap gap-3 mt-2 text-sm">
        @if (dokter()) { <label class="flex items-center gap-1.5"><input type="checkbox" class="checkbox checkbox-xs" name="bhpLayanan" [(ngModel)]="isi.bhp" /> BHP / alkes (kassa, cairan infus, spuit)</label> }
        @else { <span class="text-base-content/70">Perawat meminta BHP / alkes ke farmasi (resep obat oleh dokter).</span> }
        @if (dokter() && !isi.bhp) {
          <label class="flex items-center gap-1.5">Racikan <input class="input input-xs w-56" name="racikanLayanan" maxlength="100" placeholder="kosong = obat biasa, mis. Racikan 1 · puyer 10 bks" [(ngModel)]="isi.racikan" /></label>
        }
      </div>
      <div class="grid sm:grid-cols-[1.5fr_80px_1.3fr_auto] gap-2 mt-2 items-end">
        <label class="block"><span class="block text-xs font-semibold mb-1">Obat</span>
          <select class="select select-sm w-full" name="obatLayanan" [(ngModel)]="isi.obatId">
            @for (o of klinik.obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }} (stok {{ o.stok }})</option> }
          </select></label>
        <label class="block"><span class="block text-xs font-semibold mb-1">Jumlah</span><input type="number" min="1" class="input input-sm w-full" name="jumlahLayanan" [(ngModel)]="isi.jumlah" /></label>
        <label class="block"><span class="block text-xs font-semibold mb-1">Aturan pakai</span><input class="input input-sm w-full" name="aturanLayanan" maxlength="150" [(ngModel)]="isi.aturan" /></label>
        <button type="button" class="btn btn-sm btn-primary btn-outline" [disabled]="proses()" (click)="minta()">Minta ke farmasi</button>
      </div>
    }
    @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
  `,
})
export class ResepLayananPasien {
  /** IGD (refId = kunjungan IGD) atau RI (refId = rawat inap). */
  readonly konteks = input.required<'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  readonly alergi = input<string | null>(null);
  /** Masih boleh menambah resep (IGD belum dibayar / pasien masih dirawat). */
  readonly aktif = input(true);
  readonly tampilHarga = input(false);
  /** Total obat yang sudah diserahkan (untuk tagihan) dan apakah masih ada yang menunggu farmasi. */
  readonly berubah = output<{ total: number; menunggu: number }>();

  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  protected readonly auth = inject(Auth);
  protected readonly label = LABEL;
  protected readonly badge = BADGE;
  protected readonly punyaAlergi = punyaAlergi;

  protected readonly daftar = signal<ResepLayanan[]>([]);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isi = { obatId: 0, jumlah: 1, aturan: '3 x 1 sesudah makan', bhp: false, racikan: '' };
  protected readonly dokter = computed(() => (this.auth.user()?.roles ?? []).includes('Dokter'));
  protected readonly perawat = computed(() => (this.auth.user()?.roles ?? []).includes('Perawat'));
  protected readonly totalDiserahkan = computed(() =>
    this.daftar().filter((r) => r.status === 'DISERAHKAN').reduce((a, r) => a + r.harga * r.jumlah, 0));

  constructor() {
    effect(() => { this.konteks(); this.refId(); this.galat.set(''); this.muat(); });
    // Status berubah saat farmasi menyerahkan, jadi diperbarui berkala.
    const t = setInterval(() => this.muat(), 8000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private setDaftar(d: ResepLayanan[]) {
    this.daftar.set(d);
    this.berubah.emit({ total: this.totalDiserahkan(), menunggu: d.filter((r) => r.status === 'DIMINTA').length });
  }

  private async muat() {
    try { this.setDaftar(await this.api.get<ResepLayanan[]>(`/resep-layanan?konteks=${this.konteks()}&refId=${this.refId()}`)); }
    catch { /* dicoba lagi */ }
  }

  protected async minta() {
    const o = this.klinik.obat().find((x) => x.id === Number(this.isi.obatId)) ?? this.klinik.obat()[0];
    const jumlah = Math.floor(Number(this.isi.jumlah));
    if (!o) return this.galat.set('Pilih obat.');
    if (!jumlah || jumlah < 1) return this.galat.set('Jumlah obat minimal 1.');
    if (!this.isi.aturan.trim()) return this.galat.set('Isi aturan pakai.');
    // Peringatan alergi sama seperti resep rawat jalan: dokter harus mengonfirmasi.
    let peringatanAlergi: string | null = null;
    const cocok = cocokAlergi(this.alergi(), o.nama);
    if (cocok) {
      if (!confirm(`PERINGATAN ALERGI\n\nPasien tercatat alergi: ${this.alergi()}\n${o.nama} cocok dengan alergi "${cocok}".\n\nTetap minta obat ini?`)) {
        return this.galat.set(`${o.nama} tidak jadi diminta karena alergi.`);
      }
      peringatanAlergi = `Alergi ${cocok}, tetap diresepkan dokter`;
    }
    const bhp = this.isi.bhp || !this.dokter();
    await this.jalankan(() => this.api.post<ResepLayanan[]>('/resep-layanan', {
      konteks: this.konteks(), refId: this.refId(), obatId: o.id, jumlah, aturan: this.isi.aturan, peringatanAlergi,
      bhp, racikan: bhp ? null : this.isi.racikan.trim() || null,
    }), `${o.nama} diminta ke farmasi.`);
    this.isi.jumlah = 1;
  }

  protected batal(r: ResepLayanan) {
    if (!confirm(`Batalkan permintaan ${r.namaObat}?`)) return;
    return this.jalankan(() => this.api.post<ResepLayanan[]>(`/resep-layanan/${r.id}/batal`, { alasan: 'Dibatalkan dokter' }), 'Permintaan obat dibatalkan.');
  }

  private async jalankan(aksi: () => Promise<ResepLayanan[]>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { this.setDaftar(await aksi()); this.klinik.beriTahu(pesan); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected jam(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }
  protected rupiah(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
}
