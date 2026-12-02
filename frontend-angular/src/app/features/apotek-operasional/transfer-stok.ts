import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, PackageCheck, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { PageHeader } from '../../shared/ui';

type Tab = 'minta' | 'permintaan' | 'transfer' | 'batch' | 'kartu';
interface StokMin { id: number; kodePusat: string | null; nama: string; satuan: string; stok: number; stokMinimum: number; menipis: boolean; permintaanAktif: string | null }
interface Permintaan { id: number; kode: string; namaObat: string; jumlah: number; catatan: string | null; status: string; catatanPusat: string | null; dibuatPada: string; diperbaruiPada: string | null; olehNama: string | null }
interface ItemTransfer {
  id: number; kodeObat: string; namaObat: string; satuan: string | null; noBatch: string; kedaluwarsa: string;
  jumlahKirim: number; jumlahDiterima: number | null; catatan: string | null; adaDiMaster: boolean;
}
interface Transfer {
  id: number; nomor: string; status: string; dibuatPusatPada: string | null; dibuatOleh: string | null; catatanPusat: string | null;
  diterimaCabangPada: string; dikonfirmasiPada: string | null; dikonfirmasiOleh: string | null; catatanPenerimaan: string | null; item: ItemTransfer[];
}
interface Batch { id: number; obat: string; noBatch: string; kedaluwarsa: string | null; sisa: number; sumber: string; diterimaPada: string }
interface Kartu { id: number; obat: string; jenis: string; jumlah: number; stokSesudah: number; noBatch: string | null; keterangan: string | null; waktu: string; olehNama: string | null }

// Transfer stok dari gudang pusat ke cabang ini. Dokumen datang otomatis dari pusat (notifikasi realtime);
// petugas mengisi jumlah yang benar-benar diterima, lalu stok bertambah per batch dan status dikirim balik ke pusat.
@Component({
  selector: 'app-transfer-stok',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Stok dari Pusat" sub="Minta stok ke Gudang Pusat, lalu konfirmasi obat yang dikirim. Stok bertambah per batch setelah dikonfirmasi.">
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    <div role="tablist" class="tabs tabs-box mb-4 w-fit">
      <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'minta'" (click)="pilih('minta')">Minta stok @if (jumlahMenipis()) { <span class="badge badge-sm badge-error ml-1">{{ jumlahMenipis() }}</span> }</button>
      <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'permintaan'" (click)="pilih('permintaan')">Permintaan saya</button>
      <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'transfer'" (click)="pilih('transfer')">Dokumen transfer @if (menunggu()) { <span class="badge badge-sm badge-warning ml-1">{{ menunggu() }}</span> }</button>
      <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'batch'" (click)="pilih('batch')">Stok per batch</button>
      <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'kartu'" (click)="pilih('kartu')">Kartu stok</button>
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @switch (tab()) {
      @case ('minta') {
        <!-- Stok di bawah minimum → Farmasi/Apoteker meminta ke Gudang Pusat (bukan membeli sendiri ke supplier). -->
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="flex flex-wrap items-center gap-2 p-4 border-b border-base-300">
            <p class="text-sm flex-1 min-w-60">Isi <b>stok minimum</b> tiap obat. Obat di bawah minimum ditandai merah. Centang obat, isi jumlah, lalu kirim permintaan ke Gudang Pusat.</p>
            <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [checked]="hanyaMenipis()" (change)="hanyaMenipis.set(!hanyaMenipis())" /> Hanya yang menipis</label>
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th></th><th>Obat</th><th class="text-right">Stok</th><th class="text-right">Minimum</th><th class="text-right">Jumlah diminta</th><th>Status</th></tr></thead>
              <tbody>
                @for (o of daftarMinta(); track o.id) {
                  <tr>
                    <td><input type="checkbox" class="checkbox checkbox-sm" [disabled]="!o.kodePusat || !bolehMinta()" [checked]="!!pilihan[o.id]" (change)="centang(o)" [attr.aria-label]="'Pilih ' + o.nama" /></td>
                    <td><span class="font-semibold">{{ o.nama }}</span><span class="block text-xs text-base-content/60">{{ o.kodePusat ?? 'tidak ada di master pusat' }} · {{ o.satuan }}</span></td>
                    <td class="text-right tabular-nums" [class.text-error]="o.menipis" [class.font-bold]="o.menipis">{{ o.stok }}</td>
                    <td class="text-right">
                      @if (bolehMinta()) {
                        <input type="number" min="0" class="input input-xs w-20 text-right" [value]="o.stokMinimum" (change)="aturMinimum(o, $any($event.target).value)" [attr.aria-label]="'Stok minimum ' + o.nama" />
                      } @else { {{ o.stokMinimum }} }
                    </td>
                    <td class="text-right">
                      @if (pilihan[o.id] !== undefined) {
                        <input type="number" min="1" class="input input-xs w-24 text-right" [ngModel]="pilihan[o.id]" (ngModelChange)="pilihan[o.id] = $event" [attr.aria-label]="'Jumlah diminta ' + o.nama" />
                      } @else { - }
                    </td>
                    <td class="text-xs">
                      @if (o.permintaanAktif) { <span class="badge badge-sm badge-info badge-soft">Sudah diminta · {{ o.permintaanAktif }}</span> }
                      @else if (o.menipis) { <span class="badge badge-sm badge-error badge-soft">Menipis</span> }
                    </td>
                  </tr>
                } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-6">Tidak ada obat{{ hanyaMenipis() ? ' yang menipis' : '' }}.</td></tr> }
              </tbody>
            </table>
          </div>
          @if (bolehMinta()) {
            <div class="flex flex-wrap items-center gap-2 p-4 border-t border-base-300">
              <input class="input input-sm flex-1 min-w-60" maxlength="300" placeholder="Catatan untuk gudang pusat (opsional)" aria-label="Catatan permintaan" [ngModel]="catatanMinta" (ngModelChange)="catatanMinta = $event" />
              <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || !jumlahDipilih()" (click)="kirimPermintaan()">Kirim permintaan ({{ jumlahDipilih() }} obat)</button>
            </div>
          }
        </section>
      }
      @case ('permintaan') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <table class="table table-sm">
            <thead><tr><th>Waktu</th><th>Obat</th><th class="text-right">Jumlah</th><th>Status</th><th>Catatan pusat</th><th>Oleh</th></tr></thead>
            <tbody>
              @for (p of permintaan(); track p.id) {
                <tr>
                  <td class="text-xs whitespace-nowrap">{{ waktu(p.dibuatPada) }}<span class="block text-base-content/50 font-mono">{{ p.kode }}</span></td>
                  <td class="font-semibold">{{ p.namaObat }}@if (p.catatan) { <span class="block text-xs font-normal text-base-content/60">{{ p.catatan }}</span> }</td>
                  <td class="text-right tabular-nums">{{ p.jumlah }}</td>
                  <td><span class="badge badge-sm" [class]="warnaPermintaan(p.status)">{{ p.status }}</span></td>
                  <td class="text-xs">{{ p.catatanPusat ?? '-' }}</td>
                  <td class="text-xs">{{ p.olehNama }}</td>
                </tr>
              } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-6">Belum ada permintaan stok.</td></tr> }
            </tbody>
          </table>
          <p class="text-xs text-base-content/60 p-3">Alur: Menunggu dikirim (offline) → Menunggu Approval Pusat → Dikirim ke Cabang (lihat tab Dokumen transfer) / Menunggu Pembelian (stok gudang kosong, sedang dibeli) / Ditolak → Diterima Cabang.</p>
        </section>
      }
      @case ('transfer') {
        @for (t of transfer(); track t.id) {
          <section class="bg-base-100 border border-base-300 rounded-box mb-3 overflow-hidden" [class.border-warning]="t.status === 'Dikirim'">
            <div class="flex flex-wrap items-center gap-2 px-4 pt-3 pb-2">
              <h2 class="font-extrabold">{{ t.nomor }}</h2>
              <span class="badge badge-sm" [class]="warnaStatus(t.status)">{{ t.status }}</span>
              <span class="text-xs text-base-content/60 flex-1">dikirim {{ t.dibuatPusatPada ?? '-' }} oleh {{ t.dibuatOleh ?? 'pusat' }}</span>
              @if (t.dikonfirmasiPada) { <span class="text-xs text-base-content/60">dikonfirmasi {{ waktu(t.dikonfirmasiPada) }} · {{ t.dikonfirmasiOleh }}</span> }
            </div>
            @if (t.catatanPusat) { <p class="text-sm px-4 pb-2">Catatan pusat: {{ t.catatanPusat }}</p> }
            <div class="overflow-x-auto">
              <table class="table table-sm">
                <thead><tr><th>Obat</th><th>Batch</th><th>Kedaluwarsa</th><th class="text-right">Dikirim</th><th class="text-right">Diterima</th><th>Catatan</th></tr></thead>
                <tbody>
                  @for (i of t.item; track i.id) {
                    <tr>
                      <td><span class="font-semibold">{{ i.namaObat }}</span><span class="block text-xs text-base-content/60">{{ i.kodeObat }}@if (!i.adaDiMaster) { · <span class="text-error">belum ada di master cabang</span> }</span></td>
                      <td class="font-mono text-xs">{{ i.noBatch }}</td>
                      <td class="tabular-nums">{{ i.kedaluwarsa }}</td>
                      <td class="text-right tabular-nums">{{ i.jumlahKirim }} {{ i.satuan }}</td>
                      <td class="text-right">
                        @if (t.status === 'Dikirim') {
                          <input type="number" min="0" [max]="i.jumlahKirim" class="input input-sm w-24 text-right" [attr.aria-label]="'Jumlah diterima ' + i.namaObat"
                            [ngModel]="isian[i.id]?.jumlah" (ngModelChange)="isi(i.id, 'jumlah', $event)" />
                        } @else { <span class="tabular-nums" [class.text-error]="i.jumlahDiterima !== i.jumlahKirim">{{ i.jumlahDiterima ?? '-' }}</span> }
                      </td>
                      <td>
                        @if (t.status === 'Dikirim') {
                          <input class="input input-sm w-full min-w-40" maxlength="200" placeholder="wajib bila jumlah beda" [attr.aria-label]="'Catatan ' + i.namaObat"
                            [ngModel]="isian[i.id]?.catatan" (ngModelChange)="isi(i.id, 'catatan', $event)" />
                        } @else { <span class="text-xs">{{ i.catatan ?? '' }}</span> }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (t.status === 'Dikirim') {
              <div class="flex flex-wrap items-center gap-2 p-4 border-t border-base-300">
                <input class="input input-sm flex-1 min-w-60" maxlength="300" placeholder="Catatan penerimaan (opsional)" aria-label="Catatan penerimaan"
                  [ngModel]="catatan[t.id]" (ngModelChange)="catatan[t.id] = $event" />
                <button type="button" class="btn btn-sm btn-ghost" (click)="semuaSesuai(t)">Isi sesuai kiriman</button>
                <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="konfirmasi(t)">
                  <lucide-icon [img]="ikon.PackageCheck" class="size-4" /> Konfirmasi penerimaan
                </button>
              </div>
            } @else if (t.catatanPenerimaan) { <p class="text-sm px-4 pb-3">Catatan penerimaan: {{ t.catatanPenerimaan }}</p> }
          </section>
        } @empty {
          <p class="text-center text-base-content/60 py-10 bg-base-100 border border-base-300 rounded-box">Belum ada transfer dari pusat.</p>
        }
      }
      @case ('batch') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <table class="table table-sm">
            <thead><tr><th>Obat</th><th>Batch</th><th>Kedaluwarsa</th><th class="text-right">Sisa</th><th>Asal</th><th>Masuk</th></tr></thead>
            <tbody>
              @for (b of batch(); track b.id) {
                <tr [class.text-error]="hampirKedaluwarsa(b.kedaluwarsa)">
                  <td class="font-semibold">{{ b.obat }}</td><td class="font-mono text-xs">{{ b.noBatch }}</td><td class="tabular-nums">{{ b.kedaluwarsa ?? '-' }}</td>
                  <td class="text-right tabular-nums">{{ b.sisa }}</td><td class="text-xs">{{ b.sumber }}</td><td class="text-xs">{{ waktu(b.diterimaPada) }}</td>
                </tr>
              } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-6">Belum ada stok per batch.</td></tr> }
            </tbody>
          </table>
          <p class="text-xs text-base-content/60 p-3">Obat keluar (resep/penjualan) otomatis diambil dari batch yang kedaluwarsa paling dulu (FEFO). Merah = kedaluwarsa ≤ 3 bulan.</p>
        </section>
      }
      @case ('kartu') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <table class="table table-sm">
            <thead><tr><th>Waktu</th><th>Obat</th><th>Jenis</th><th class="text-right">Jumlah</th><th class="text-right">Stok</th><th>Batch</th><th>Keterangan</th></tr></thead>
            <tbody>
              @for (k of kartu(); track k.id) {
                <tr>
                  <td class="text-xs whitespace-nowrap">{{ waktu(k.waktu) }}</td><td class="font-semibold">{{ k.obat }}</td><td class="text-xs">{{ k.jenis }}</td>
                  <td class="text-right tabular-nums" [class.text-success]="k.jumlah > 0" [class.text-error]="k.jumlah < 0">{{ k.jumlah > 0 ? '+' : '' }}{{ k.jumlah }}</td>
                  <td class="text-right tabular-nums">{{ k.stokSesudah }}</td><td class="font-mono text-xs">{{ k.noBatch ?? '-' }}</td>
                  <td class="text-xs">{{ k.keterangan }}@if (k.olehNama) { · {{ k.olehNama }} }</td>
                </tr>
              } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Belum ada mutasi stok.</td></tr> }
            </tbody>
          </table>
        </section>
      }
    }
  `,
})
export class TransferStok {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { PackageCheck, RefreshCw };
  protected readonly tab = signal<Tab>('minta');
  private readonly auth = inject(Auth);
  protected readonly stokMin = signal<StokMin[]>([]);
  protected readonly permintaan = signal<Permintaan[]>([]);
  protected readonly hanyaMenipis = signal(true);
  protected pilihan: Record<number, number | undefined> = {};
  protected catatanMinta = '';
  protected readonly daftarMinta = () => this.stokMin().filter((o) => !this.hanyaMenipis() || o.menipis || this.pilihan[o.id] !== undefined);
  protected readonly jumlahMenipis = () => this.stokMin().filter((o) => o.menipis && !o.permintaanAktif).length;
  protected readonly jumlahDipilih = () => Object.values(this.pilihan).filter((v) => v !== undefined).length;
  /** Yang meminta stok: Farmasi (klinik), Apoteker (apotek), atau Admin cabang. Kepala Klinik hanya melihat. */
  protected readonly bolehMinta = () => ['Farmasi', 'Apotek', 'Admin'].some((p) => this.auth.user()?.roles.includes(p));
  protected readonly transfer = signal<Transfer[]>([]);
  protected readonly batch = signal<Batch[]>([]);
  protected readonly kartu = signal<Kartu[]>([]);
  protected readonly menunggu = signal(0);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isian: Record<number, { jumlah: number | null; catatan: string }> = {};
  protected catatan: Record<number, string> = {};

  constructor() {
    this.muat();
    // Dokumen baru masuk lewat sinkron realtime; muat ulang berkala supaya muncul tanpa refresh.
    const t = setInterval(() => { if (['transfer', 'permintaan'].includes(this.tab()) && !this.proses()) this.muat(true); }, 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  protected pilih(t: Tab) { this.tab.set(t); this.galat.set(''); this.muat(); }

  protected async muat(diam = false) {
    try {
      switch (this.tab()) {
        case 'transfer': {
          const d = await this.api.get<Transfer[]>('/transfer-stok');
          this.transfer.set(d);
          this.menunggu.set(d.filter((t) => t.status === 'Dikirim').length);
          break;
        }
        case 'minta': this.stokMin.set(await this.api.get<StokMin[]>('/transfer-stok/stok-minimum')); break;
        case 'permintaan': this.permintaan.set(await this.api.get<Permintaan[]>('/transfer-stok/permintaan')); break;
        case 'batch': this.batch.set(await this.api.get<Batch[]>('/transfer-stok/batch')); break;
        case 'kartu': this.kartu.set(await this.api.get<Kartu[]>('/transfer-stok/kartu-stok')); break;
      }
    } catch (e) { if (!diam) this.galat.set(e instanceof ApiError ? e.message : 'Data gagal dimuat.'); }
  }

  protected isi(id: number, kolom: 'jumlah' | 'catatan', nilai: string | number) {
    const lama = this.isian[id] ?? { jumlah: null, catatan: '' };
    this.isian[id] = kolom === 'jumlah' ? { ...lama, jumlah: nilai === '' || nilai === null ? null : Number(nilai) } : { ...lama, catatan: String(nilai) };
  }

  protected semuaSesuai(t: Transfer) { for (const i of t.item) this.isian[i.id] = { jumlah: i.jumlahKirim, catatan: this.isian[i.id]?.catatan ?? '' }; }

  protected async konfirmasi(t: Transfer) {
    const kosong = t.item.filter((i) => this.isian[i.id]?.jumlah == null);
    if (kosong.length) { this.galat.set(`Isi jumlah diterima untuk: ${kosong.map((i) => i.namaObat).join(', ')} (isi 0 bila tidak datang).`); return; }
    const beda = t.item.filter((i) => this.isian[i.id]!.jumlah !== i.jumlahKirim);
    if (!confirm(`Konfirmasi penerimaan ${t.nomor}?${beda.length ? `\n\n${beda.length} obat jumlahnya berbeda dengan yang dikirim.` : ''}\n\nStok akan bertambah dan tidak bisa diubah lagi.`)) return;
    this.proses.set(true);
    this.galat.set('');
    try {
      await this.api.post(`/transfer-stok/${t.id}/konfirmasi`, {
        item: t.item.map((i) => ({ itemId: i.id, jumlahDiterima: this.isian[i.id]!.jumlah, catatan: this.isian[i.id]!.catatan || null })),
        catatan: this.catatan[t.id] || null,
      });
      this.klinik.beriTahu(`${t.nomor} dikonfirmasi. Stok bertambah dan status dikirim ke pusat.`);
      await this.muat();
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Konfirmasi gagal.'); }
    finally { this.proses.set(false); }
  }

  protected centang(o: StokMin) {
    if (this.pilihan[o.id] !== undefined) { delete this.pilihan[o.id]; return; }
    // Usulan jumlah: sampai 2× stok minimum.
    this.pilihan[o.id] = Math.max(o.stokMinimum * 2 - o.stok, 1);
  }

  protected async aturMinimum(o: StokMin, nilai: string) {
    const n = Math.max(0, Math.round(Number(nilai) || 0));
    try { await this.api.put(`/transfer-stok/stok-minimum/${o.id}`, { stokMinimum: n }); await this.muat(true); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Stok minimum gagal disimpan.'); }
  }

  protected async kirimPermintaan() {
    const item = Object.entries(this.pilihan).filter(([, v]) => v !== undefined).map(([id, jumlah]) => ({ obatId: Number(id), jumlah: Number(jumlah) }));
    if (item.some((i) => !(i.jumlah > 0))) { this.galat.set('Isi jumlah diminta untuk setiap obat yang dicentang.'); return; }
    this.proses.set(true);
    this.galat.set('');
    try {
      await this.api.post('/transfer-stok/permintaan', { item, catatan: this.catatanMinta || null });
      this.pilihan = {};
      this.catatanMinta = '';
      this.klinik.beriTahu(`${item.length} permintaan stok dikirim ke Gudang Pusat (tersimpan dulu bila offline).`);
      await this.muat();
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Permintaan gagal dikirim.'); }
    finally { this.proses.set(false); }
  }

  protected warnaPermintaan(s: string) {
    return s === 'Dikirim ke Cabang' || s.startsWith('Diterima') ? 'badge-success badge-soft' : s === 'Ditolak' ? 'badge-error badge-soft'
      : s === 'Menunggu Pembelian' ? 'badge-warning badge-soft' : 'badge-info badge-soft';
  }

  protected warnaStatus(s: string) {
    return s === 'Dikirim' ? 'badge-warning badge-soft' : s === 'Diterima' ? 'badge-success badge-soft' : s === 'Dibatalkan' ? 'badge-ghost' : 'badge-error badge-soft';
  }
  protected hampirKedaluwarsa(k: string | null) {
    if (!k) return false;
    const batas = new Date(); batas.setMonth(batas.getMonth() + 3);
    return k < batas.toISOString().slice(0, 10);
  }
  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
