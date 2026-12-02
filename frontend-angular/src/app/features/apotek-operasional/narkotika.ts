import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { KATEGORI } from '../../data/apotek';
import { PageHeader } from '../../shared/ui';

interface ObatTerkendali { id: number; nama: string; kategori: string; satuan: string; stok: number; saldoRegister: number }
interface Catatan {
  id: number; obatId: number; obat: string; kategori: string; waktu: string; jenis: string; jumlah: number; saldo: number;
  noDokumen: string | null; dokter: string | null; namaPasien: string | null; alamatPasien: string | null; keterangan: string | null; oleh: string;
}
interface Rekap { obatId: number; obat: string; kategori: string; satuan: string; saldoAwal: number; masuk: number; keluar: number; penyesuaian: number; saldoAkhir: number }
type Tab = 'stok' | 'register' | 'terima' | 'rekap';

const LABEL_JENIS: Record<string, string | undefined> = { SALDO_AWAL: 'Saldo awal', MASUK: 'Penerimaan', KELUAR: 'Pengeluaran (resep)', PENYESUAIAN: 'Penyesuaian' };
const bulanIni = () => new Date().toISOString().slice(0, 7);

// Buku register narkotika & psikotropika apotek: saldo per obat, catatan setiap mutasi, penerimaan dari PBF, dan rekap bulanan (SIPNAP).
@Component({
  selector: 'app-narkotika',
  imports: [FormsModule, PageHeader],
  template: `
    <app-page-header judul="Narkotika & Psikotropika" sub="Buku register: setiap penerimaan, pengeluaran dengan resep, dan penyesuaian stok. Bahan laporan SIPNAP bulanan." />
    <div role="tablist" class="tabs tabs-box w-fit mb-4">
      <button role="tab" class="tab" [class.tab-active]="tab() === 'stok'" (click)="buka('stok')">Saldo</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'register'" (click)="buka('register')">Buku register</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'terima'" (click)="buka('terima')">Penerimaan</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'rekap'" (click)="buka('rekap')">Rekap bulanan</button>
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @switch (tab()) {
      @case ('stok') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <table class="table">
            <thead><tr><th>Obat</th><th>Golongan</th><th class="text-right">Stok</th><th class="text-right">Saldo register</th><th>Keterangan</th></tr></thead>
            <tbody>
              @for (o of obat(); track o.id) {
                <tr>
                  <td class="font-semibold">{{ o.nama }} <span class="text-xs font-normal text-base-content/60">/{{ o.satuan }}</span></td>
                  <td><span class="badge badge-sm" [class]="kategori[o.kategori]?.badge">{{ kategori[o.kategori]?.label }}</span></td>
                  <td class="text-right tabular-nums">{{ o.stok }}</td><td class="text-right tabular-nums">{{ o.saldoRegister }}</td>
                  <td>@if (o.stok === o.saldoRegister) { <span class="text-success text-sm">Sesuai</span> } @else { <span class="text-error text-sm font-semibold">Selisih {{ o.stok - o.saldoRegister }}, periksa catatan</span> }</td>
                </tr>
              } @empty { <tr><td colspan="5" class="text-center text-base-content/60 py-6">Belum ada narkotika/psikotropika.</td></tr> }
            </tbody>
          </table>
        </section>
      }
      @case ('register') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="p-4 border-b border-base-300 flex flex-wrap gap-2">
            <select class="select select-sm" name="fObat" [(ngModel)]="filterObat" (ngModelChange)="muatRegister()">
              <option [ngValue]="null">Semua obat</option>
              @for (o of obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }}</option> }
            </select>
            <input type="month" class="input input-sm" name="fBulan" [(ngModel)]="filterBulan" (ngModelChange)="muatRegister()" />
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Waktu</th><th>Obat</th><th>Jenis</th><th class="text-right">Jumlah</th><th class="text-right">Saldo</th><th>No. resep / faktur</th><th>Dokter</th><th>Pasien / pemasok</th><th>Oleh</th></tr></thead>
              <tbody>
                @for (c of register(); track c.id) {
                  <tr>
                    <td class="whitespace-nowrap tabular-nums">{{ waktu(c.waktu) }}</td><td>{{ c.obat }}</td><td>{{ labelJenis[c.jenis] ?? c.jenis }}</td>
                    <td class="text-right tabular-nums font-bold" [class]="c.jumlah >= 0 ? 'text-success' : 'text-error'">{{ c.jumlah > 0 ? '+' : '' }}{{ c.jumlah }}</td>
                    <td class="text-right tabular-nums">{{ c.saldo }}</td><td>{{ c.noDokumen ?? '-' }}</td><td>{{ c.dokter ?? '-' }}</td>
                    <td>@if (c.namaPasien) { {{ c.namaPasien }}<br><span class="text-xs text-base-content/60">{{ c.alamatPasien }}</span> } @else { {{ c.keterangan ?? '-' }} }</td>
                    <td>{{ c.oleh }}</td>
                  </tr>
                } @empty { <tr><td colspan="9" class="text-center text-base-content/60 py-6">Tidak ada catatan untuk saringan ini.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
      @case ('terima') {
        <section class="bg-base-100 border border-base-300 rounded-box p-5 max-w-xl">
          <h2 class="font-extrabold mb-3">Penerimaan dari PBF</h2>
          <form class="grid sm:grid-cols-2 gap-3" (ngSubmit)="terima()" novalidate>
            <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Obat</span>
              <select class="select w-full" name="tObat" [(ngModel)]="masuk.obatId">@for (o of obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }} (stok {{ o.stok }})</option> }</select></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Jumlah</span><input type="number" min="1" class="input w-full" name="tJumlah" [(ngModel)]="masuk.jumlah" /></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">No. faktur / SP</span><input class="input w-full" name="tFaktur" maxlength="50" [(ngModel)]="masuk.noFaktur" /></label>
            <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Pemasok (PBF)</span><input class="input w-full" name="tPbf" maxlength="150" [(ngModel)]="masuk.pemasok" /></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">No. batch</span><input class="input w-full" name="tBatch" maxlength="50" [(ngModel)]="masuk.noBatch" /></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Kedaluwarsa</span><input type="date" class="input w-full" name="tEd" [(ngModel)]="masuk.kedaluwarsa" /></label>
            <button class="btn btn-primary sm:col-span-2" [disabled]="proses()">Catat penerimaan</button>
          </form>
        </section>
      }
      @case ('rekap') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="p-4 border-b border-base-300 flex flex-wrap gap-2 items-center">
            <input type="month" class="input input-sm" name="rBulan" [(ngModel)]="bulanRekap" (ngModelChange)="muatRekap()" />
            <button type="button" class="btn btn-sm" (click)="cetak()">Cetak</button>
            <button type="button" class="btn btn-sm btn-primary" [disabled]="kirimSipnap()" (click)="kirimKePusat()">{{ kirimSipnap() ? 'Mengirim…' : 'Kirim SIPNAP ke pusat' }}</button>
            <span class="text-xs text-base-content/60">Saldo akhir = saldo awal + penerimaan − pengeluaran ± penyesuaian.</span>
          </div>
          <div class="overflow-x-auto">
            <table class="table">
              <thead><tr><th>Obat</th><th>Golongan</th><th>Satuan</th><th class="text-right">Saldo awal</th><th class="text-right">Penerimaan</th><th class="text-right">Pengeluaran</th><th class="text-right">Penyesuaian</th><th class="text-right">Saldo akhir</th></tr></thead>
              <tbody>
                @for (r of rekap(); track r.obatId) {
                  <tr class="tabular-nums">
                    <td class="font-semibold">{{ r.obat }}</td><td>{{ kategori[r.kategori]?.label }}</td><td>{{ r.satuan }}</td>
                    <td class="text-right">{{ r.saldoAwal }}</td><td class="text-right">{{ r.masuk }}</td><td class="text-right">{{ r.keluar }}</td>
                    <td class="text-right">{{ r.penyesuaian }}</td><td class="text-right font-bold">{{ r.saldoAkhir }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
  `,
})
export class Narkotika {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly kategori = KATEGORI;
  protected readonly labelJenis = LABEL_JENIS;

  protected readonly tab = signal<Tab>('stok');
  protected readonly obat = signal<ObatTerkendali[]>([]);
  protected readonly register = signal<Catatan[]>([]);
  protected readonly rekap = signal<Rekap[]>([]);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected filterObat: number | null = null;
  protected filterBulan = bulanIni();
  protected bulanRekap = bulanIni();
  protected masuk = { obatId: 0, jumlah: 0, noFaktur: '', pemasok: '', noBatch: '', kedaluwarsa: '' };

  constructor() { this.muatObat(); }

  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }

  protected buka(t: Tab) {
    this.tab.set(t);
    this.galat.set('');
    if (t === 'register') this.muatRegister();
    if (t === 'rekap') this.muatRekap();
    if (t === 'stok') this.muatObat();
  }

  private async muatObat() {
    try {
      const o = await this.api.get<ObatTerkendali[]>('/apotek/kasir/terkendali');
      this.obat.set(o);
      if (!this.masuk.obatId) this.masuk.obatId = o[0]?.id ?? 0;
    } catch { /* biarkan */ }
  }

  protected async muatRegister() {
    const q = new URLSearchParams();
    if (this.filterObat) q.set('obatId', String(this.filterObat));
    if (this.filterBulan) q.set('bulan', this.filterBulan);
    try { this.register.set(await this.api.get<Catatan[]>(`/apotek/kasir/register?${q}`)); } catch { /* biarkan */ }
  }

  protected readonly kirimSipnap = signal(false);
  /** Rekap bulan ini masuk antrean kiriman ke pusat (tersimpan saat offline, terkirim otomatis saat online). */
  protected async kirimKePusat() {
    if (!confirm(`Kirim rekap SIPNAP ${this.bulanRekap} ke pusat? Kirim ulang bulan yang sama akan memperbarui laporan di pusat.`)) return;
    this.kirimSipnap.set(true);
    try {
      await this.api.post(`/apotek/kasir/register/rekap/kirim?bulan=${this.bulanRekap}`, {});
      this.klinik.beriTahu(`Rekap SIPNAP ${this.bulanRekap} masuk antrean kiriman ke pusat.`);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Rekap gagal dikirim.'); }
    finally { this.kirimSipnap.set(false); }
  }

  protected async muatRekap() {
    try { this.rekap.set(await this.api.get<Rekap[]>(`/apotek/kasir/register/rekap?bulan=${this.bulanRekap}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Rekap gagal dimuat.'); }
  }

  protected async terima() {
    if (!(Number(this.masuk.jumlah) > 0)) return this.galat.set('Jumlah minimal 1.');
    this.proses.set(true);
    this.galat.set('');
    try {
      await this.api.post('/apotek/kasir/register/terima', { ...this.masuk, jumlah: Number(this.masuk.jumlah) });
      this.klinik.beriTahu('Penerimaan tercatat di buku register.');
      this.masuk = { ...this.masuk, jumlah: 0, noFaktur: '', pemasok: '', noBatch: '', kedaluwarsa: '' };
      await this.muatObat();
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Penerimaan gagal dicatat.'); }
    finally { this.proses.set(false); }
  }

  protected cetak() { window.print(); }
}
