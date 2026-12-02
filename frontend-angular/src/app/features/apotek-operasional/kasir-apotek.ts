import { Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LucideAngularModule, Minus, Plus, Search, Trash2 } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { KATEGORI, ObatApotek } from '../../data/apotek';
import { PageHeader } from '../../shared/ui';
import { HasilSplitBayar, SplitBayar } from '../../shared/split-bayar';

export interface ItemStruk { namaObat: string; kategori: string; harga: number; jumlah: number; subtotal: number; id?: number; racikan?: string | null; diretur?: number }
export interface RacikanStruk { nama: string; bentuk: string; jumlahBungkus: number; aturanPakai: string | null; biayaRacik: number }
export interface Struk {
  id: number; nomor: string; waktu: string; namaApotek: string; alamatApotek: string | null; total: number; metodeBayar: string;
  dibayar: number; kembalian: number; namaPembeli: string | null;
  pembayaran?: { metode: string; label: string; nominal: number; diterima: number; kembalian: number; noReferensi: string | null }[] | null; noResep: string | null; dokterPenulis: string | null; namaPasien: string | null;
  kasir: string; item: ItemStruk[]; subtotal: number; diskon: number; promo: string | null; biayaRacik?: number; racikan?: RacikanStruk[];
}
interface Shift {
  id: number; userNama: string; dibukaPada: string; modalAwal: number; ditutupPada: string | null; uangFisik: number | null; totalTunai: number;
  totalQris: number; totalDebit: number; returTunai: number; kasSeharusnya: number; selisih: number; jumlahTransaksi: number; catatan: string | null; terbuka: boolean;
}
interface Bahan { obat: ObatApotek; jumlah: number }
interface Racikan { nama: string; bentuk: 'Puyer' | 'Kapsul'; jumlahBungkus: number; aturanPakai: string; bahan: Bahan[] }
interface ReturDto { id: number; nomor: string; nomorPenjualan: string; waktu: string; alasan: string; totalRefund: number; metodeBayar: string; olehNama: string;
  item: { namaObat: string; jumlah: number; kondisi: string; refund: number }[] }
interface HasilHitung { subtotal: number; diskon: number; promo: string | null; total: number; biayaRacik: number; tarifRacik: number }
interface Ringkasan { jumlahTransaksi: number; total: number; perMetode: Record<string, number>; transaksi: Struk[] }
interface Keranjang { obat: ObatApotek; jumlah: number }

const METODE = [{ id: 'TUNAI', label: 'Tunai' }, { id: 'QRIS', label: 'QRIS' }, { id: 'DEBIT', label: 'Debit' }];

// Kasir apotek: penjualan langsung di toko (obat bebas dan dengan resep) + struk + rekap harian (tutup kasir).
@Component({
  selector: 'app-kasir-apotek',
  imports: [FormsModule, LucideAngularModule, RouterLink, PageHeader, SplitBayar],
  template: `
    <app-page-header judul="Kasir Apotek" sub="Penjualan langsung di toko. Obat keras, narkotika, dan psikotropika wajib dengan resep.">
      <div role="tablist" class="tabs tabs-box tabs-sm">
        <button role="tab" class="tab" [class.tab-active]="!lihatRekap()" (click)="lihatRekap.set(false)">Transaksi baru</button>
        <button role="tab" class="tab" [class.tab-active]="lihatRekap()" (click)="lihatRekap.set(true); muatRekap()">Riwayat transaksi</button>
      </div>
    </app-page-header>

    <!-- Shift kasir: penjualan & retur hanya bisa di dalam shift yang terbuka (dicek juga di server). -->
    @if (!shiftDimuat()) {
      <span class="loading loading-spinner text-primary"></span>
    } @else if (!shift()) {
      <section class="bg-base-100 border border-warning rounded-box p-4 mb-4 flex flex-wrap items-end gap-3">
        <div class="flex-1 min-w-60"><h2 class="font-extrabold">Buka shift dulu</h2><p class="text-sm text-base-content/70">Hitung uang di laci sebagai modal awal. Penjualan dan retur baru bisa dicatat setelah shift dibuka.</p></div>
        <label class="block"><span class="text-xs font-semibold">Modal awal (Rp)</span><input type="number" min="0" class="input input-sm w-40" name="modal" [(ngModel)]="modalAwal" /></label>
        <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="bukaShift()">Buka shift</button>
      </section>
    } @else if (shift(); as sh) {
      <section class="bg-base-100 border border-base-300 rounded-box p-3 mb-4 flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
        <span class="badge badge-success badge-soft">Shift terbuka</span>
        <span>{{ sh.userNama }} · sejak {{ jam(sh.dibukaPada) }}</span>
        <span>Modal {{ rp(sh.modalAwal) }}</span><span>Tunai {{ rp(sh.totalTunai) }}</span><span>QRIS {{ rp(sh.totalQris) }}</span><span>Debit {{ rp(sh.totalDebit) }}</span>
        @if (sh.returTunai) { <span>Retur tunai −{{ rp(sh.returTunai) }}</span> }
        <span class="font-bold">Kas seharusnya {{ rp(sh.kasSeharusnya) }}</span>
        <span class="flex-1"></span>
        <button type="button" class="btn btn-xs btn-outline" (click)="formTutup.set(!formTutup())">Tutup shift</button>
      </section>
      @if (formTutup()) {
        <section class="bg-base-100 border border-warning rounded-box p-4 mb-4 space-y-2">
          <h2 class="font-extrabold">Tutup shift</h2>
          <div class="flex flex-wrap items-end gap-3">
            <label class="block"><span class="text-xs font-semibold">Uang fisik di laci (Rp)</span><input type="number" min="0" class="input input-sm w-44" name="fisik" [(ngModel)]="uangFisik" /></label>
            @if (uangFisik !== null) {
              <p class="text-sm">Selisih: <b [class.text-error]="selisihTutup() !== 0" [class.text-success]="selisihTutup() === 0">{{ selisihTutup() > 0 ? '+' : '' }}{{ rp(selisihTutup()) }}</b></p>
            }
            <input class="input input-sm flex-1 min-w-60" maxlength="300" name="catatanTutup" placeholder="Catatan (wajib bila ada selisih)" [(ngModel)]="catatanTutup" />
            <button type="button" class="btn btn-sm btn-warning" [disabled]="proses() || uangFisik === null" (click)="tutupShift()">Tutup shift</button>
          </div>
        </section>
      }
    }
    @if (shiftTerakhir(); as st) {
      <section role="status" class="alert alert-info alert-soft mb-4 block text-sm">
        <p class="font-bold">Shift ditutup · {{ st.jumlahTransaksi }} transaksi</p>
        <p>Tunai {{ rp(st.totalTunai) }} · QRIS {{ rp(st.totalQris) }} · Debit {{ rp(st.totalDebit) }} · Retur tunai {{ rp(st.returTunai) }}</p>
        <p>Kas seharusnya {{ rp(st.kasSeharusnya) }} · Uang fisik {{ rp(st.uangFisik ?? 0) }} · <b>Selisih {{ rp(st.selisih) }}</b>@if (st.catatan) { · {{ st.catatan }} }</p>
        <button type="button" class="btn btn-xs mt-1" (click)="shiftTerakhir.set(null)">Tutup ringkasan</button>
      </section>
    }

    @if (lihatRekap()) {
      <div class="flex items-center gap-2 mb-3">
        <label class="text-sm font-semibold" for="tglRekap">Tanggal</label>
        <input id="tglRekap" type="date" class="input input-sm w-auto" name="tglRekap" [(ngModel)]="tanggalRekap" (ngModelChange)="muatRekap()" />
      </div>
      @if (rekap(); as r) {
        <div class="grid gap-3 sm:grid-cols-4 mb-4">
          <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Transaksi</p><p class="text-3xl font-extrabold">{{ r.jumlahTransaksi }}</p></section>
          <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Total penjualan</p><p class="text-2xl font-extrabold">{{ rp(r.total) }}</p></section>
          @for (m of metode; track m.id) {
            @if (r.perMetode[m.id]) { <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">{{ m.label }}</p><p class="text-xl font-extrabold">{{ rp(r.perMetode[m.id]) }}</p></section> }
          }
        </div>
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <table class="table table-sm">
            <thead><tr><th>Jam</th><th>Nomor</th><th>Isi</th><th>Metode</th><th class="text-right">Total</th><th></th></tr></thead>
            <tbody>
              @for (t of r.transaksi; track t.id) {
                <tr>
                  <td class="tabular-nums">{{ jam(t.waktu) }}</td><td class="font-semibold">{{ t.nomor }}</td>
                  <td>{{ t.item.length }} item@if (t.noResep) { <span class="badge badge-xs badge-error badge-outline ml-1">resep</span> }</td>
                  <td>{{ t.metodeBayar }}</td><td class="text-right tabular-nums">{{ rp(t.total) }}</td>
                  <td class="whitespace-nowrap"><a class="link link-primary text-xs" [routerLink]="['/staff/cetak/struk', t.id]">struk</a>
                    @if (shift() && bisaDiretur(t)) { <button type="button" class="btn btn-xs btn-ghost ml-1" (click)="bukaRetur(t)">Retur</button> }</td>
                </tr>
                @if (returUntuk()?.id === t.id) {
                  <tr><td colspan="6">
                    <!-- Retur pasien dari struk ini: alasan wajib; racikan & narkotika/psikotropika tidak bisa diretur. -->
                    <div class="rounded-box border border-warning p-3 space-y-2 bg-base-100">
                      @for (it of t.item; track it.id) {
                        <div class="flex flex-wrap items-center gap-2 text-sm">
                          <span class="flex-1 min-w-40">{{ it.namaObat }} <span class="text-xs text-base-content/60">dibeli {{ it.jumlah }}@if (it.diretur) { · sudah diretur {{ it.diretur }} }</span></span>
                          @if (itemBisaDiretur(it)) {
                            <input type="number" min="0" [max]="it.jumlah - (it.diretur ?? 0)" class="input input-xs w-20" [attr.aria-label]="'Jumlah retur ' + it.namaObat"
                              [ngModel]="isiRetur[it.id!]?.jumlah ?? 0" (ngModelChange)="aturRetur(it.id!, 'jumlah', $event)" />
                            <select class="select select-xs w-28" [attr.aria-label]="'Kondisi ' + it.namaObat" [ngModel]="isiRetur[it.id!]?.kondisi ?? 'BAIK'" (ngModelChange)="aturRetur(it.id!, 'kondisi', $event)">
                              <option value="BAIK">Baik (stok)</option><option value="RUSAK">Rusak</option>
                            </select>
                          } @else { <span class="text-xs text-base-content/60">{{ it.racikan ? 'bahan racikan' : 'tidak bisa diretur' }}</span> }
                        </div>
                      }
                      <div class="flex flex-wrap gap-2">
                        <input class="input input-sm flex-1 min-w-60" maxlength="300" name="alasanRetur" placeholder="Alasan retur (wajib)" [(ngModel)]="alasanRetur" />
                        <button type="button" class="btn btn-sm btn-warning" [disabled]="proses()" (click)="simpanRetur(t)">Proses retur</button>
                        <button type="button" class="btn btn-sm btn-ghost" (click)="returUntuk.set(null)">Batal</button>
                      </div>
                    </div>
                  </td></tr>
                }
              } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-6">Tidak ada transaksi pada tanggal ini.</td></tr> }
            </tbody>
          </table>
        </section>
        @if (daftarRetur().length) {
          <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto mt-4">
            <h2 class="font-extrabold px-4 pt-4">Retur hari ini</h2>
            <table class="table table-sm">
              <thead><tr><th>Jam</th><th>Nomor</th><th>Struk asal</th><th>Obat</th><th>Alasan</th><th class="text-right">Refund</th></tr></thead>
              <tbody>
                @for (rt of daftarRetur(); track rt.id) {
                  <tr><td>{{ jam(rt.waktu) }}</td><td class="font-semibold">{{ rt.nomor }}</td><td>{{ rt.nomorPenjualan }}</td>
                    <td class="text-xs">@for (i of rt.item; track $index) { <div>{{ i.namaObat }} ×{{ i.jumlah }} ({{ i.kondisi }})</div> }</td>
                    <td class="text-xs">{{ rt.alasan }}</td><td class="text-right tabular-nums">{{ rp(rt.totalRefund) }} {{ rt.metodeBayar }}</td></tr>
                }
              </tbody>
            </table>
          </section>
        }
      }
    } @else if (shift()) {
      <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_380px] gap-4 items-start">
        <section class="bg-base-100 border border-base-300 rounded-box p-4">
          <label class="input w-full"><lucide-icon [img]="ikon.Search" class="size-4 opacity-60" />
            <input type="search" placeholder="Cari obat" [ngModel]="cari()" (ngModelChange)="cari.set($event)" /></label>
          <ul class="mt-3 divide-y divide-base-300 max-h-[60vh] overflow-y-auto">
            @for (o of hasil(); track o.id) {
              <li class="flex items-center gap-3 py-2">
                <span class="size-2.5 rounded-full shrink-0" [class]="kategori[o.kategori]?.titik ?? 'bg-base-300'" [title]="kategori[o.kategori]?.label"></span>
                <span class="min-w-0 flex-1">
                  <span class="block font-semibold truncate">{{ o.nama }}</span>
                  <span class="block text-xs text-base-content/60">{{ o.satuan }} · stok {{ o.stok }}@if (o.perluResep) { · <b class="text-error">{{ kategori[o.kategori]?.label }}</b> }</span>
                </span>
                <span class="tabular-nums text-sm">{{ rp(o.harga) }}</span>
                <button type="button" class="btn btn-sm btn-primary btn-square" [disabled]="o.stok < 1 || !o.aktif" (click)="tambah(o)" [attr.aria-label]="'Tambah ' + o.nama">
                  <lucide-icon [img]="ikon.Plus" class="size-4" /></button>
                @if (racikanAktif() !== null) {
                  <button type="button" class="btn btn-sm btn-outline btn-square" [disabled]="o.stok < 1 || !o.aktif" (click)="tambahBahan(o)" [attr.aria-label]="'Tambah ke racikan ' + o.nama" title="Tambah sebagai bahan racikan">R</button>
                }
              </li>
            }
          </ul>
        </section>

        <section class="bg-base-100 border border-base-300 rounded-box p-4 space-y-3">
          <h2 class="font-extrabold">Keranjang</h2>
          @for (k of keranjang(); track k.obat.id) {
            <div class="flex items-center gap-2 text-sm">
              <span class="flex-1 min-w-0"><span class="block truncate font-semibold">{{ k.obat.nama }}</span><span class="text-xs text-base-content/60">{{ rp(k.obat.harga) }} × {{ k.jumlah }}</span></span>
              <button type="button" class="btn btn-xs btn-square" (click)="ubah(k, -1)" aria-label="Kurangi"><lucide-icon [img]="ikon.Minus" class="size-3" /></button>
              <input type="number" min="1" class="input input-xs w-14 text-center" [name]="'j' + k.obat.id" [ngModel]="k.jumlah" (ngModelChange)="setJumlah(k, $event)" />
              <button type="button" class="btn btn-xs btn-square" (click)="ubah(k, 1)" aria-label="Tambah"><lucide-icon [img]="ikon.Plus" class="size-3" /></button>
              <button type="button" class="btn btn-xs btn-ghost btn-square text-error" (click)="hapus(k)" aria-label="Hapus"><lucide-icon [img]="ikon.Trash2" class="size-3" /></button>
            </div>
          } @empty { @if (!racikan().length) { <p class="text-sm text-base-content/60">Belum ada obat. Klik tombol + di daftar obat.</p> } }

          <!-- Racikan dari resep: bahan (jumlah total), bentuk, jumlah bungkus/kapsul. Jasa racik dari tarif pusat. -->
          @for (rc of racikan(); track $index; let n = $index) {
            <div class="rounded-box border p-2 space-y-1" [class.border-primary]="racikanAktif() === n" [class.border-base-300]="racikanAktif() !== n">
              <div class="flex items-center gap-1">
                <input class="input input-xs flex-1" maxlength="60" [attr.aria-label]="'Nama racikan ' + (n + 1)" [(ngModel)]="rc.nama" (ngModelChange)="segarkanRacikan()" />
                <select class="select select-xs w-24" [attr.aria-label]="'Bentuk racikan ' + (n + 1)" [(ngModel)]="rc.bentuk"><option value="Puyer">Puyer</option><option value="Kapsul">Kapsul</option></select>
                <input type="number" min="1" max="200" class="input input-xs w-16" title="Jumlah bungkus/kapsul" [attr.aria-label]="'Jumlah bungkus racikan ' + (n + 1)" [(ngModel)]="rc.jumlahBungkus" (ngModelChange)="segarkanRacikan()" />
                <button type="button" class="btn btn-xs btn-ghost text-error" (click)="hapusRacikan(n)" aria-label="Hapus racikan">×</button>
              </div>
              @for (b of rc.bahan; track b.obat.id) {
                <div class="flex items-center gap-1 text-xs pl-2">
                  <span class="flex-1 truncate">{{ b.obat.nama }}</span>
                  <input type="number" min="1" class="input input-xs w-16" [attr.aria-label]="'Jumlah bahan ' + b.obat.nama" [(ngModel)]="b.jumlah" (ngModelChange)="segarkanRacikan()" />
                  <button type="button" class="btn btn-xs btn-ghost" (click)="hapusBahan(n, b)" aria-label="Hapus bahan">×</button>
                </div>
              } @empty { <p class="text-xs text-base-content/60 pl-2">Klik tombol R di daftar obat untuk menambah bahan.</p> }
              <input class="input input-xs w-full" maxlength="150" placeholder="Aturan pakai (mis. 3×1 bungkus)" [attr.aria-label]="'Aturan pakai racikan ' + (n + 1)" [(ngModel)]="rc.aturanPakai" />
              @if (racikanAktif() !== n) { <button type="button" class="btn btn-xs btn-ghost" (click)="racikanAktif.set(n)">Pilih untuk tambah bahan</button> }
            </div>
          }
          <button type="button" class="btn btn-xs btn-outline" (click)="tambahRacikan()">+ Racikan (resep)</button>

          @if (promo(); as pr) {
            @if (pr.diskon > 0 || pr.biayaRacik > 0) {
              <p class="flex justify-between text-sm border-t border-base-300 pt-2"><span>Obat</span><span class="tabular-nums">{{ rp(pr.subtotal - pr.biayaRacik) }}</span></p>
            }
            @if (pr.biayaRacik > 0) { <p class="flex justify-between text-sm"><span>Jasa racik ({{ rp(pr.tarifRacik) }}/bungkus)</span><span class="tabular-nums">{{ rp(pr.biayaRacik) }}</span></p> }
            @if (pr.diskon > 0) { <p class="flex justify-between text-sm text-success font-semibold"><span>Promo: {{ pr.promo }}</span><span class="tabular-nums">−{{ rp(pr.diskon) }}</span></p> }
          }
          <p class="flex justify-between font-extrabold text-lg border-t border-base-300 pt-2"><span>Total</span><span class="tabular-nums">{{ rp(total()) }}</span></p>

          @if (perluResep()) {
            <div class="rounded-box border border-error/40 bg-error/5 p-3 space-y-2">
              <p class="text-sm font-bold text-error">Data resep wajib{{ adaTerkendali() ? ' (narkotika/psikotropika: dicatat di buku register)' : '' }}</p>
              <input class="input input-sm w-full" name="noResep" maxlength="50" placeholder="Nomor resep" [(ngModel)]="resep.noResep" />
              <input class="input input-sm w-full" name="dokter" maxlength="150" placeholder="Dokter penulis resep" [(ngModel)]="resep.dokter" />
              <input class="input input-sm w-full" name="pasien" maxlength="150" placeholder="Nama pasien" [(ngModel)]="resep.namaPasien" />
              @if (adaTerkendali()) { <input class="input input-sm w-full" name="alamat" maxlength="300" placeholder="Alamat pasien" [(ngModel)]="resep.alamatPasien" /> }
            </div>
          }

          <input class="input input-sm w-full" name="pembeli" maxlength="150" placeholder="Nama pembeli (opsional)" [(ngModel)]="namaPembeli" />
          <!-- Split payment: beberapa metode untuk satu penjualan; sisa & kembalian realtime (divalidasi lagi di server) -->
          @if (total() > 0) { <app-split-bayar [total]="total()" (berubah)="split.set($event)" /> }
          @if (galat()) { <p role="alert" class="text-error text-sm">{{ galat() }}</p> }
          <button type="button" class="btn btn-primary btn-block" [disabled]="(!keranjang().length && !racikan().length) || proses() || !split()?.valid" (click)="bayar()">
            {{ proses() ? 'Menyimpan...' : 'Bayar & buat struk' }}</button>

          @if (struk(); as s) {
            <div class="rounded-box bg-success/10 border border-success/40 p-3 text-sm">
              <p class="font-bold">{{ s.nomor }} tersimpan · {{ rp(s.total) }}@if (s.kembalian) { · kembalian {{ rp(s.kembalian) }} }</p>
              <a class="btn btn-sm btn-success mt-2" [routerLink]="['/staff/cetak/struk', s.id]">Cetak struk</a>
            </div>
          }
        </section>
      </div>
    }
  `,
})
export class KasirApotek {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { Minus, Plus, Search, Trash2 };
  protected readonly kategori = KATEGORI;
  protected readonly metode = METODE;
  protected readonly rp = rupiah;

  protected readonly obat = signal<ObatApotek[]>([]);
  protected readonly cari = signal('');
  protected readonly keranjang = signal<Keranjang[]>([]);
  protected readonly lihatRekap = signal(false);
  protected readonly rekap = signal<Ringkasan | null>(null);
  protected readonly struk = signal<Struk | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected resep = { noResep: '', dokter: '', namaPasien: '', alamatPasien: '' };
  protected namaPembeli = '';
  protected metodeBayar = 'TUNAI';
  protected readonly split = signal<HasilSplitBayar | null>(null);
  protected dibayar: number | null = null;
  /** Tanggal riwayat transaksi (default hari ini, waktu lokal). */
  protected tanggalRekap = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);

  protected readonly hasil = computed(() => {
    const kata = this.cari().trim().toLowerCase();
    return this.obat().filter((o) => o.aktif !== false && (!kata || o.nama.toLowerCase().includes(kata)));
  });
  protected readonly subtotal = computed(() => this.keranjang().reduce((s, k) => s + k.obat.harga * k.jumlah, 0));
  /** Promo pusat yang berlaku untuk isi keranjang (dihitung server; angka final tetap dihitung ulang saat bayar). */
  protected readonly promo = signal<HasilHitung | null>(null);
  protected readonly total = computed(() => this.promo()?.total ?? this.subtotal());
  private jedaPromo?: ReturnType<typeof setTimeout>;
  protected readonly perluResep = computed(() => this.keranjang().some((k) => k.obat.perluResep) || this.racikan().length > 0);
  protected readonly adaTerkendali = computed(() => this.keranjang().some((k) => k.obat.terkendali) || this.racikan().some((r) => r.bahan.some((b) => b.obat.terkendali)));

  // ---- Shift ----
  protected readonly shift = signal<Shift | null>(null);
  protected readonly shiftDimuat = signal(false);
  protected readonly shiftTerakhir = signal<Shift | null>(null);
  protected readonly formTutup = signal(false);
  protected modalAwal = 0;
  protected uangFisik: number | null = null;
  protected catatanTutup = '';
  protected selisihTutup() { return (Number(this.uangFisik) || 0) - (this.shift()?.kasSeharusnya ?? 0); }

  // ---- Racikan ----
  protected readonly racikan = signal<Racikan[]>([]);
  protected readonly racikanAktif = signal<number | null>(null);

  // ---- Retur ----
  protected readonly returUntuk = signal<Struk | null>(null);
  protected readonly daftarRetur = signal<ReturDto[]>([]);
  protected isiRetur: Record<number, { jumlah: number; kondisi: string }> = {};
  protected alasanRetur = '';
  /** Pilihan uang cepat: pas, lalu pecahan di atasnya. */
  protected readonly uangCepat = computed(() => {
    const t = this.total();
    if (!t) return [];
    return [...new Set([t, ...[10000, 20000, 50000, 100000].map((p) => Math.ceil(t / p) * p)])].sort((a, b) => a - b).slice(0, 4);
  });

  constructor() {
    this.muatObat();
    this.muatShift();
    effect(() => {
      const isi = this.keranjang().map((k) => ({ obatId: k.obat.id, jumlah: k.jumlah }));
      const rc = this.payloadRacikan();
      clearTimeout(this.jedaPromo);
      if (!isi.length && !rc.length) { this.promo.set(null); return; }
      this.jedaPromo = setTimeout(() => this.api.post<HasilHitung>('/apotek/kasir/hitung', { item: isi, racikan: rc })
        .then((h) => this.promo.set(h)).catch(() => this.promo.set(null)), 250);
    });
  }

  private async muatShift() {
    try { this.shift.set(await this.api.get<Shift | null>('/apotek/kasir/shift')); } catch { /* biarkan */ }
    this.shiftDimuat.set(true);
  }

  protected async bukaShift() {
    await this.jalankan(async () => { this.shift.set(await this.api.post<Shift>('/apotek/kasir/shift/buka', { modalAwal: Number(this.modalAwal) || 0 })); }, 'Shift dibuka.');
  }

  protected async tutupShift() {
    await this.jalankan(async () => {
      const s = await this.api.post<Shift>('/apotek/kasir/shift/tutup', { uangFisik: Number(this.uangFisik), catatan: this.catatanTutup || null });
      this.shiftTerakhir.set(s);
      this.shift.set(null);
      this.formTutup.set(false);
      this.uangFisik = null;
      this.catatanTutup = '';
    }, 'Shift ditutup.');
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); }
    catch (e) { const m = e instanceof ApiError ? e.message : 'Perintah gagal.'; this.galat.set(m); this.klinik.beriTahu(m, 'error'); }
    finally { this.proses.set(false); }
  }

  // ---- Racikan ----
  private readonly payloadRacikan = computed(() => this.racikan().filter((r) => r.bahan.length)
    .map((r) => ({ nama: r.nama, bentuk: r.bentuk, jumlahBungkus: Number(r.jumlahBungkus) || 1, aturanPakai: r.aturanPakai || null,
      bahan: r.bahan.map((b) => ({ obatId: b.obat.id, jumlah: Number(b.jumlah) || 1 })) })));
  protected segarkanRacikan() { this.racikan.update((r) => [...r]); }
  protected tambahRacikan() {
    this.struk.set(null);
    this.racikan.update((r) => [...r, { nama: `Racikan ${r.length + 1}`, bentuk: 'Puyer', jumlahBungkus: 10, aturanPakai: '', bahan: [] }]);
    this.racikanAktif.set(this.racikan().length - 1);
  }
  protected hapusRacikan(n: number) { this.racikan.update((r) => r.filter((_, i) => i !== n)); this.racikanAktif.set(this.racikan().length ? 0 : null); }
  protected tambahBahan(o: ObatApotek) {
    const n = this.racikanAktif();
    if (n === null) return;
    this.racikan.update((list) => list.map((r, i) => i !== n ? r : r.bahan.some((b) => b.obat.id === o.id) ? r : { ...r, bahan: [...r.bahan, { obat: o, jumlah: 1 }] }));
  }
  protected hapusBahan(n: number, b: Bahan) { this.racikan.update((list) => list.map((r, i) => i !== n ? r : { ...r, bahan: r.bahan.filter((x) => x !== b) })); }

  // ---- Retur ----
  protected itemBisaDiretur(it: ItemStruk) { return !it.racikan && !['NARKOTIKA', 'PSIKOTROPIKA'].includes(it.kategori) && it.jumlah - (it.diretur ?? 0) > 0; }
  protected bisaDiretur(t: Struk) { return t.item.some((it) => this.itemBisaDiretur(it)); }
  protected bukaRetur(t: Struk) { this.isiRetur = {}; this.alasanRetur = ''; this.returUntuk.set(t); }
  protected aturRetur(id: number, kolom: 'jumlah' | 'kondisi', nilai: string | number) {
    const lama = this.isiRetur[id] ?? { jumlah: 0, kondisi: 'BAIK' };
    this.isiRetur[id] = kolom === 'jumlah' ? { ...lama, jumlah: Number(nilai) || 0 } : { ...lama, kondisi: String(nilai) };
  }
  protected async simpanRetur(t: Struk) {
    const item = Object.entries(this.isiRetur).filter(([, v]) => v.jumlah > 0).map(([id, v]) => ({ itemId: Number(id), jumlah: v.jumlah, kondisi: v.kondisi }));
    if (!item.length) return this.galat.set('Isi jumlah obat yang diretur.');
    if (!confirm(`Proses retur dari struk ${t.nomor}? Uang dikembalikan lewat ${t.metodeBayar}.`)) return;
    await this.jalankan(async () => {
      await this.api.post('/apotek/kasir/retur', { penjualanId: t.id, item, alasan: this.alasanRetur });
      this.returUntuk.set(null);
      await Promise.all([this.muatRekap(), this.muatShift(), this.muatObat()]);
    }, 'Retur tersimpan, stok dan kas shift diperbarui.');
  }

  protected kembalian() { return (Number(this.dibayar) || 0) - this.total(); }
  protected jam(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }

  private async muatObat() {
    try { this.obat.set(await this.api.get<ObatApotek[]>('/apotek/petugas/obat')); } catch { /* biarkan */ }
  }

  protected async muatRekap() {
    try {
      const [r, rt] = await Promise.all([this.api.get<Ringkasan>(`/apotek/kasir/penjualan?tanggal=${this.tanggalRekap}`),
        this.api.get<ReturDto[]>(`/apotek/kasir/retur?tanggal=${this.tanggalRekap}`)]);
      this.rekap.set(r);
      this.daftarRetur.set(rt);
    } catch { /* biarkan */ }
  }

  protected tambah(o: ObatApotek) {
    this.struk.set(null);
    this.keranjang.update((k) => {
      const ada = k.find((x) => x.obat.id === o.id);
      if (ada) return k.map((x) => (x.obat.id === o.id ? { ...x, jumlah: Math.min(x.jumlah + 1, o.stok) } : x));
      return [...k, { obat: o, jumlah: 1 }];
    });
  }
  protected ubah(k: Keranjang, d: number) { this.setJumlah(k, k.jumlah + d); }
  protected setJumlah(k: Keranjang, n: number | string) {
    const j = Math.max(1, Math.min(Number(n) || 1, k.obat.stok));
    this.keranjang.update((list) => list.map((x) => (x.obat.id === k.obat.id ? { ...x, jumlah: j } : x)));
  }
  protected hapus(k: Keranjang) { this.keranjang.update((list) => list.filter((x) => x.obat.id !== k.obat.id)); }

  protected async bayar() {
    if (!this.split()?.valid) return this.galat.set('Pembayaran belum lunas atau ada isian yang belum benar.');
    this.segarkanRacikan(); // pastikan isian racikan terbaru (bentuk, aturan pakai) ikut terkirim
    this.proses.set(true);
    this.galat.set('');
    try {
      const s = await this.api.post<Struk>('/apotek/kasir/jual', {
        item: this.keranjang().map((k) => ({ obatId: k.obat.id, jumlah: k.jumlah })), racikan: this.payloadRacikan(),
        pembayaran: this.split()!.baris,
        namaPembeli: this.namaPembeli || null, resep: this.perluResep() ? this.resep : null,
      });
      this.struk.set(s);
      this.keranjang.set([]);
      this.racikan.set([]);
      this.racikanAktif.set(null);
      await this.muatShift();
      this.resep = { noResep: '', dokter: '', namaPasien: '', alamatPasien: '' };
      this.namaPembeli = '';
      this.dibayar = null;
      this.klinik.beriTahu(`Penjualan ${s.nomor} tersimpan.`);
      await this.muatObat();
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Penjualan gagal disimpan.');
    } finally {
      this.proses.set(false);
    }
  }
}
