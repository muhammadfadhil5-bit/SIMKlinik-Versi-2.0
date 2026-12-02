import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../core/api';
import { Auth } from '../core/auth';
import { Klinik } from '../core/klinik';

export interface MasterTindakan { id: number; kode: string | null; kodeTarif: string | null; nama: string; tarif: number; aturanFee: string }
export interface PetugasKlinik { userId: string; nama: string; email: string | null; peran: 'Dokter' | 'Perawat' }
export interface TindakanPasien {
  id: number; konteks: 'RJ' | 'IGD' | 'RI'; refId: number; nomor: string; namaPasien: string; namaTindakan: string; kodeTarif: string | null; tarif: number;
  jumlah: number; totalFee: number; aturanFee: string | null; waktu: string; catatan: string | null; sumber: string; status: 'AKTIF' | 'BATAL';
  alasanBatal: string | null; dibatalkanOleh: string | null; dicatatOleh: string;
  petugas: { userId: string; nama: string; peran: string; fee: number }[];
  bhp: { obatId: number; nama: string; satuan: string; jumlah: number; harga: number; noBatch: string | null }[];
  subtotal: number;
}

const sekarangLokal = () => { const d = new Date(); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16); };

// Catatan tindakan pasien (RJ/kontrol pasca operasi, IGD, rawat inap): jenis dari Master Tindakan (tarif pusat), waktu,
// petugas pelaksana (beberapa dokter/perawat), BHP yang dipakai (stok farmasi berkurang), catatan.
// Tindakan masuk tagihan pasien dan menghasilkan jasa medis tiap petugas (dihitung server dari aturan Master Tarif).
@Component({
  selector: 'app-tindakan-layanan',
  imports: [FormsModule],
  template: `
    <h3 class="font-extrabold mt-5">Tindakan <span class="font-normal text-sm text-base-content/60">(masuk tagihan · jasa medis petugas)</span></h3>
    @if (daftar().length) {
      <ul class="mt-2 divide-y divide-base-300 border border-base-300 rounded-lg text-sm">
        @for (t of daftar(); track t.id) {
          <li class="px-3 py-2" [class.opacity-60]="t.status === 'BATAL'">
            <div class="flex flex-wrap justify-between gap-2">
              <span class="min-w-0">
                <b [class.line-through]="t.status === 'BATAL'">{{ t.namaTindakan }}</b>@if (t.jumlah > 1) { × {{ t.jumlah }} } · {{ jam(t.waktu) }}
                @if (tampilHarga()) { · {{ rupiah(t.tarif * t.jumlah) }} }
                <span class="block text-xs text-base-content/70">
                  @for (p of t.petugas; track p.userId; let last = $last) { {{ p.nama }} ({{ p.peran }}@if (tampilHarga()) { · fee {{ rupiah(p.fee) }} }){{ last ? '' : ', ' }} }
                </span>
                @if (t.bhp.length) { <span class="block text-xs">BHP: @for (b of t.bhp; track b.obatId; let last = $last) { {{ b.nama }} {{ b.jumlah }} {{ b.satuan }}{{ last ? '' : ', ' }} }</span> }
                @if (t.catatan) { <span class="block text-xs text-base-content/60">{{ t.catatan }}</span> }
                @if (t.status === 'BATAL') { <span class="block text-xs text-error">Dibatalkan {{ t.dibatalkanOleh }}: {{ t.alasanBatal }}</span> }
              </span>
              @if (t.status === 'AKTIF' && bolehBatal(t)) {
                <button type="button" class="btn btn-ghost btn-xs text-error" [disabled]="proses()" (click)="batal(t)">Batalkan</button>
              }
            </div>
          </li>
        }
      </ul>
    } @else { <p class="text-sm text-base-content/60 mt-1">Belum ada tindakan.</p> }

    @if (aktif() && pelaksana()) {
      @if (!form()) { <button type="button" class="btn btn-sm btn-outline btn-primary mt-2" (click)="bukaForm()">+ Catat tindakan</button> }
      @else {
        <div class="border border-primary/40 rounded-lg p-3 mt-2 grid gap-2 text-sm">
          <div class="grid sm:grid-cols-[1.6fr_70px_1fr] gap-2">
            <label class="block"><span class="block text-xs font-semibold mb-1">Jenis tindakan</span>
              <select class="select select-sm w-full" name="tdk" [(ngModel)]="isi.tindakanId">
                <option [ngValue]="0">Pilih tindakan</option>
                @for (m of master(); track m.id) { <option [ngValue]="m.id">{{ m.nama }}@if (tampilHarga()) { · {{ rupiah(m.tarif) }} }</option> }
              </select></label>
            <label class="block"><span class="block text-xs font-semibold mb-1">Jumlah</span><input type="number" min="1" max="50" class="input input-sm w-full" name="tdkJml" [(ngModel)]="isi.jumlah" /></label>
            <label class="block"><span class="block text-xs font-semibold mb-1">Waktu</span><input type="datetime-local" class="input input-sm w-full" name="tdkWaktu" [(ngModel)]="isi.waktu" /></label>
          </div>
          <div>
            <span class="block text-xs font-semibold mb-1">Petugas pelaksana (bisa lebih dari satu)</span>
            <div class="flex flex-wrap gap-x-4 gap-y-1">
              @for (p of petugas(); track p.userId) {
                <label class="flex items-center gap-1.5"><input type="checkbox" class="checkbox checkbox-xs" [checked]="dipilih(p.userId)" (change)="togglePetugas(p)" />
                  {{ p.nama }} <span class="text-xs text-base-content/60">({{ p.peran }})</span></label>
              }
            </div>
          </div>
          <div>
            <span class="block text-xs font-semibold mb-1">BHP / obat yang dipakai (stok farmasi berkurang)</span>
            @for (b of isi.bhp; track $index) {
              <div class="flex gap-2 mb-1">
                <select class="select select-xs flex-1" [name]="'bhp' + $index" [(ngModel)]="b.obatId">
                  @for (o of klinik.obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }} (stok {{ o.stok }})</option> }
                </select>
                <input type="number" min="1" class="input input-xs w-20" [name]="'bhpJml' + $index" [(ngModel)]="b.jumlah" />
                <button type="button" class="btn btn-ghost btn-xs" (click)="isi.bhp.splice($index, 1)">✕</button>
              </div>
            }
            <button type="button" class="btn btn-ghost btn-xs" (click)="isi.bhp.push({ obatId: klinik.obat()[0]?.id ?? 0, jumlah: 1 })">+ BHP</button>
          </div>
          <input class="input input-sm w-full" name="tdkCatatan" maxlength="500" placeholder="Catatan (opsional), mis. lokasi luka, kondisi" [(ngModel)]="isi.catatan" />
          <div class="flex gap-2">
            <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpan()">Simpan tindakan</button>
            <button type="button" class="btn btn-sm btn-ghost" (click)="form.set(false)">Batal</button>
          </div>
        </div>
      }
    }
    @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
  `,
})
export class TindakanLayanan {
  readonly konteks = input.required<'RJ' | 'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  /** Masih boleh mencatat tindakan baru (episode belum selesai). */
  readonly aktif = input(true);
  readonly tampilHarga = input(false);
  readonly berubah = output<TindakanPasien[]>();

  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  protected readonly daftar = signal<TindakanPasien[]>([]);
  protected readonly master = signal<MasterTindakan[]>([]);
  protected readonly petugas = signal<PetugasKlinik[]>([]);
  protected readonly form = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isi = this.kosong();
  private readonly peran = computed(() => this.auth.user()?.roles ?? []);
  protected readonly pelaksana = computed(() => this.peran().includes('Dokter') || this.peran().includes('Perawat'));

  constructor() {
    effect(() => { this.konteks(); this.refId(); this.galat.set(''); this.form.set(false); this.muat(); });
  }

  private kosong() {
    return { tindakanId: 0, jumlah: 1, waktu: sekarangLokal(), petugas: [] as { userId: string; peran: string }[], bhp: [] as { obatId: number; jumlah: number }[], catatan: '' };
  }

  async muat() {
    try {
      const d = await this.api.get<TindakanPasien[]>(`/tindakan?konteks=${this.konteks()}&refId=${this.refId()}`);
      this.daftar.set(d);
      this.berubah.emit(d);
    } catch { /* dicoba lagi */ }
  }

  protected async bukaForm() {
    this.isi = this.kosong();
    // Petugas yang login otomatis tercentang sebagai pelaksana.
    const saya = this.auth.user();
    try {
      const [m, p] = await Promise.all([this.api.get<MasterTindakan[]>(`/tindakan/master?konteks=${this.konteks()}&refId=${this.refId()}`), this.api.get<PetugasKlinik[]>('/tindakan/petugas')]);
      this.master.set(m); this.petugas.set(p);
      const aku = p.find((x) => x.userId === saya?.id);
      if (aku) this.isi.petugas.push({ userId: aku.userId, peran: aku.peran });
      this.form.set(true);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Master tindakan gagal dimuat.'); }
  }

  protected aturanTerpilih() { return this.master().find((m) => m.id === Number(this.isi.tindakanId)) ?? null; }
  protected dipilih(id: string) { return this.isi.petugas.some((p) => p.userId === id); }
  protected togglePetugas(p: PetugasKlinik) {
    const i = this.isi.petugas.findIndex((x) => x.userId === p.userId);
    if (i >= 0) this.isi.petugas.splice(i, 1); else this.isi.petugas.push({ userId: p.userId, peran: p.peran });
  }

  protected bolehBatal(t: TindakanPasien) {
    if (t.sumber !== 'MANUAL') return false;
    const r = this.peran();
    return r.includes('Dokter') || r.includes('KepalaKlinik') || (r.includes('Perawat') && t.dicatatOleh === this.auth.user()?.namaLengkap);
  }

  protected async simpan() {
    if (!this.isi.tindakanId) return this.galat.set('Pilih jenis tindakan.');
    if (!this.isi.petugas.length) return this.galat.set('Pilih minimal satu petugas pelaksana.');
    await this.jalankan(() => this.api.post<TindakanPasien[]>('/tindakan', {
      konteks: this.konteks(), refId: this.refId(), tindakanId: Number(this.isi.tindakanId), jumlah: Math.max(1, Math.floor(Number(this.isi.jumlah) || 1)),
      waktu: this.isi.waktu || null, petugas: this.isi.petugas, catatan: this.isi.catatan || null,
      bhp: this.isi.bhp.filter((b) => b.obatId && b.jumlah > 0).map((b) => ({ obatId: Number(b.obatId), jumlah: Math.floor(Number(b.jumlah)) })),
    }), 'Tindakan tercatat dan masuk tagihan.');
    if (!this.galat()) { this.form.set(false); this.api.get<typeof this.klinik.obat extends () => infer T ? T : never>('/pelayanan/obat').then((d) => this.klinik.obat.set(d)).catch(() => {}); }
  }

  protected batal(t: TindakanPasien) {
    const alasan = prompt(`Alasan membatalkan ${t.namaTindakan}? (tagihan & jasa medis ikut batal, BHP kembali ke stok)`);
    if (!alasan?.trim()) return;
    return this.jalankan(() => this.api.post<TindakanPasien[]>(`/tindakan/${t.id}/batal`, { alasan }), 'Tindakan dibatalkan.');
  }

  private async jalankan(aksi: () => Promise<TindakanPasien[]>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { const d = await aksi(); this.daftar.set(d); this.berubah.emit(d); this.klinik.beriTahu(pesan); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected jam(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
  protected rupiah(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
}
