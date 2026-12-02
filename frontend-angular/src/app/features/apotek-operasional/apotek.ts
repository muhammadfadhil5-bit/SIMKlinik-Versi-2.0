import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Bike, FileText, LucideAngularModule, Store } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { CARA_BAYAR, KATEGORI, ObatApotek, Pesanan, infoStatus, jamTanggal } from '../../data/apotek';
import { Kosong, PageHeader } from '../../shared/ui';

// Halaman petugas apotek: memproses pesanan online, memeriksa resep, dan mengatur stok.
// Alur: Resep diperiksa / Pesanan masuk -> Disiapkan -> Siap diambil atau Diantar kurir -> Selesai.

type Tab = 'tindakan' | 'disiapkan' | 'jalan' | 'selesai';

const TAB: { id: Tab; label: string; status: string[] }[] = [
  { id: 'tindakan', label: 'Perlu tindakan', status: ['MENUNGGU_RESEP', 'BARU'] },
  { id: 'disiapkan', label: 'Disiapkan', status: ['DIPROSES'] },
  { id: 'jalan', label: 'Siap diambil / dijemput', status: ['SIAP_DIAMBIL', 'DIKIRIM'] },
  { id: 'selesai', label: 'Selesai & batal', status: ['SELESAI', 'DITOLAK', 'DIBATALKAN'] },
];

/** Tombol aksi per status. "alasan" = wajib menulis catatan untuk pembeli. */
interface Aksi { ke: string; label: string; gaya: string; alasan?: boolean }

@Component({
  selector: 'app-pesanan-apotek-staff',
  imports: [FormsModule, LucideAngularModule, PageHeader, Kosong],
  template: `
    <app-page-header judul="Pesanan Apotek" sub="Pesanan obat online dari pembeli. Daftar diperbarui otomatis tiap 10 detik." />

    <div class="flex flex-wrap gap-2 mb-4" role="group" aria-label="Saring pesanan">
      @for (t of tab; track t.id) {
        <button type="button" class="btn btn-sm" [class]="tabAktif() === t.id ? 'btn-primary' : 'btn-ghost bg-base-100 border-base-300'" (click)="pilihTab(t.id)" [attr.aria-pressed]="tabAktif() === t.id">
          {{ t.label }} <span class="badge badge-sm">{{ jumlahTab()[t.id] }}</span>
        </button>
      }
    </div>

    <div class="grid grid-cols-1 lg:grid-cols-[320px_minmax(0,1fr)] gap-4 items-start">
      <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden" aria-label="Daftar pesanan">
        <ul class="divide-y divide-base-300 max-h-[70vh] overflow-y-auto">
          @for (p of daftar(); track p.id) {
            <li>
              <button type="button" class="w-full text-left px-4 py-3 flex gap-3 hover:bg-base-200 cursor-pointer" [class.bg-base-200]="p.id === terpilih()?.id" (click)="pilihId.set(p.id)">
                <lucide-icon [img]="p.metode === 'ANTAR' ? ikon.Bike : ikon.Store" class="size-4 mt-1 shrink-0 text-base-content/60" aria-hidden="true" />
                <span class="min-w-0 flex-1">
                  <span class="flex justify-between gap-2"><span class="font-bold tabular-nums">{{ p.kode }}</span><span class="text-xs text-base-content/60 tabular-nums">{{ jam(p.dibuatPada) }}</span></span>
                  <span class="block text-sm truncate">{{ p.namaPembeli }} · {{ rupiah(p.total) }}</span>
                  <span class="badge badge-xs mt-1 font-semibold" [class]="status(p.status, p.metode).badge">{{ status(p.status, p.metode).label }}</span>
                  @if (p.adaResep) { <span class="badge badge-xs badge-error badge-outline mt-1 ml-1">Resep</span> }
                </span>
              </button>
            </li>
          } @empty {
            <li><app-kosong judul="Tidak ada pesanan" /></li>
          }
        </ul>
      </section>

      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @if (terpilih(); as p) {
          <div class="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 class="text-xl font-extrabold tabular-nums">{{ p.kode }}</h2>
              <p class="text-sm text-base-content/70">Masuk {{ jam(p.dibuatPada) }} · {{ p.metode === 'ANTAR' ? 'Dijemput ojol pembeli' : 'Ambil sendiri' }} · Bayar {{ caraBayar[p.metodeBayar] ?? p.metodeBayar }}</p>
            </div>
            <span class="badge font-semibold" [class]="status(p.status, p.metode).badge">{{ status(p.status, p.metode).label }}</span>
          </div>

          <div class="grid xl:grid-cols-2 gap-5 mt-5 text-sm">
            <div>
              <h3 class="font-bold">Pembeli</h3>
              <p class="mt-1">{{ p.namaPembeli }}</p>
              <p><a class="link" [href]="'https://wa.me/62' + p.noHp.slice(1)" target="_blank" rel="noopener">{{ p.noHp }}</a> <span class="text-base-content/60">(WhatsApp)</span></p>
              @if (p.alamat) {
                <h3 class="font-bold mt-3">Alamat antar</h3>
                <p class="mt-1">{{ p.alamat }}</p>
                <p class="text-base-content/70">Kec. {{ p.kecamatan }} · ±{{ p.jarakKm }} km</p>
              }
              @if (p.catatan) { <h3 class="font-bold mt-3">Catatan pembeli</h3><p class="mt-1">{{ p.catatan }}</p> }
            </div>
            <div>
              <h3 class="font-bold">Obat</h3>
              <ul class="mt-1 space-y-1">
                @for (i of p.item; track i.obatId) {
                  <li class="flex justify-between gap-3">
                    <span>{{ i.jumlah }} × {{ i.namaObat }} @if (keras(i.obatId)) { <span class="badge badge-xs badge-error">Keras</span> }</span>
                    <span class="tabular-nums whitespace-nowrap">{{ rupiah(i.harga * i.jumlah) }}</span>
                  </li>
                }
              </ul>
              <dl class="mt-2 pt-2 border-t border-base-300 space-y-0.5">
                <div class="flex justify-between"><dt>Subtotal</dt><dd class="tabular-nums">{{ rupiah(p.subtotal) }}</dd></div>
                @if (p.ongkir > 0) {
                  <div class="flex justify-between"><dt>Ongkir ojol (ditagih ke pembeli)</dt><dd class="tabular-nums">{{ rupiah(p.ongkir) }}</dd></div>
                }
                <div class="flex justify-between font-extrabold"><dt>Total tagihan</dt><dd class="tabular-nums">{{ rupiah(p.total) }}</dd></div>
              </dl>
            </div>
          </div>

          @if (p.adaResep) {
            <div class="mt-5 border border-base-300 rounded-box p-4">
              <div class="flex items-center justify-between gap-3">
                <h3 class="font-bold text-sm flex items-center gap-1.5"><lucide-icon [img]="ikon.FileText" class="size-4 text-error" aria-hidden="true" /> Resep dari pembeli</h3>
                @if (!resep()) { <button type="button" class="btn btn-sm" (click)="lihatResep(p)">Lihat resep</button> }
              </div>
              @if (resep(); as r) {
                @if (r.pdf) {
                  <a class="link text-sm mt-2 inline-block" [href]="r.url" target="_blank" rel="noopener">Buka resep (PDF) di tab baru</a>
                } @else {
                  <img [src]="r.url" alt="Foto resep dokter dari pembeli" class="mt-3 max-h-96 rounded-lg border border-base-300" />
                }
              }
              <p class="text-xs text-base-content/65 mt-2">Cocokkan nama obat, dosis, tanggal, dan identitas dokter. Tolak dengan alasan jelas bila resep tidak terbaca atau tidak sesuai.</p>
            </div>
          }

          @if (p.catatanApoteker) { <p class="alert bg-base-200 border-0 text-sm mt-4"><b>Catatan ke pembeli:</b> {{ p.catatanApoteker }}</p> }

          @if (aksi(p).length) {
            <div class="mt-5 pt-5 border-t border-base-300">
              @if (p.metode === 'ANTAR' && p.status === 'DIPROSES') {
                <p class="alert alert-info alert-soft text-sm mb-3">Pembeli memesan ojol sendiri. Pastikan pembayaran QRIS sudah lunas sebelum menandai siap dijemput.</p>
              }
              @if (p.metode === 'ANTAR' && p.status === 'SIAP_DIAMBIL') {
                <p class="alert alert-info alert-soft text-sm mb-3">Serahkan obat hanya ke kurir ojol yang menyebutkan kode {{ p.kode }}.</p>
              }
              <label class="block">
                <span class="text-sm font-bold">Catatan untuk pembeli <span class="font-normal text-base-content/60">(wajib saat menolak)</span></span>
                <textarea class="textarea w-full mt-1" rows="2" maxlength="500" [ngModel]="catatan()" (ngModelChange)="catatan.set($event)" placeholder="Misalnya: resep tidak terbaca, mohon unggah ulang"></textarea>
              </label>
              <div class="flex flex-wrap gap-2 mt-3">
                @for (a of aksi(p); track a.ke) {
                  <button type="button" class="btn btn-sm" [class]="a.gaya" [disabled]="menyimpan()" (click)="ubahStatus(p, a)">{{ a.label }}</button>
                }
              </div>
            </div>
          }

          <h3 class="font-bold text-sm mt-6">Riwayat</h3>
          <ul class="text-sm mt-1 space-y-0.5">
            @for (r of p.riwayat; track $index) {
              <li class="flex justify-between max-w-sm"><span>{{ status(r.status, p.metode).label }}</span><span class="tabular-nums text-base-content/65">{{ jam(r.waktu) }}</span></li>
            }
          </ul>
        } @else {
          <app-kosong judul="Pilih pesanan" sub="Pesanan baru dari pembeli muncul di daftar sebelah kiri." />
        }
      </section>
    </div>

    <section class="bg-base-100 border border-base-300 rounded-box mt-4 overflow-hidden">
      <div class="px-5 pt-5 pb-3">
        <h2 class="font-extrabold">Stok dan harga obat</h2>
        <p class="text-sm text-base-content/70">Stok berkurang otomatis saat ada pesanan, dan kembali bila pesanan ditolak atau dibatalkan.</p>
      </div>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Obat</th><th class="hidden sm:table-cell">Golongan</th><th class="hidden sm:table-cell text-right">Harga</th><th class="text-right">Stok</th><th><span class="sm:hidden">Tampil</span><span class="hidden sm:inline">Tampil di katalog</span></th></tr></thead>
          <tbody>
            @for (o of obat(); track o.id) {
              <tr>
                <td><span class="font-semibold">{{ o.nama }}</span><span class="block text-xs text-base-content/60">{{ o.satuan }}<span class="sm:hidden"> · {{ rupiah(o.harga) }}</span></span></td>
                <td class="hidden sm:table-cell whitespace-nowrap">{{ kategori[o.kategori]?.label ?? o.kategori }}</td>
                <td class="hidden sm:table-cell text-right tabular-nums whitespace-nowrap">{{ rupiah(o.harga) }}</td>
                <td class="text-right">
                  <span class="inline-flex flex-col-reverse sm:flex-row items-end sm:items-center gap-1 sm:gap-1.5">
                    @if (o.stok < 20) { <span class="badge badge-xs badge-warning">Menipis</span> }
                    <input type="number" min="0" class="input input-sm sm:input-xs w-20 text-right tabular-nums" [value]="o.stok" #stok
                      (keydown.enter)="simpanObat(o, { stok: +stok.value })" (blur)="+stok.value !== o.stok && simpanObat(o, { stok: +stok.value })" [attr.aria-label]="'Stok ' + o.nama" />
                  </span>
                </td>
                <td><input type="checkbox" class="toggle toggle-primary sm:toggle-sm" [checked]="o.aktif" (change)="simpanObat(o, { aktif: $any($event.target).checked })" [attr.aria-label]="'Tampilkan ' + o.nama" /></td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class PesananApotekStaff {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);

  protected readonly ikon = { Bike, FileText, Store };
  protected readonly rupiah = rupiah;
  protected readonly jam = jamTanggal;
  protected readonly caraBayar = CARA_BAYAR;
  protected readonly kategori = KATEGORI;
  protected readonly tab = TAB;

  protected readonly pesanan = signal<Pesanan[]>([]);
  protected readonly obat = signal<ObatApotek[]>([]);
  protected readonly tabAktif = signal<Tab>('tindakan');
  protected readonly pilihId = signal<number | null>(null);
  protected readonly catatan = signal('');
  protected readonly menyimpan = signal(false);
  protected readonly resep = signal<{ url: string; pdf: boolean } | null>(null);

  protected readonly jumlahTab = computed(() =>
    Object.fromEntries(TAB.map((t) => [t.id, this.pesanan().filter((p) => t.status.includes(p.status)).length])) as Record<Tab, number>);
  protected readonly daftar = computed(() => {
    const st = TAB.find((t) => t.id === this.tabAktif())!.status;
    return this.pesanan().filter((p) => st.includes(p.status));
  });
  protected readonly terpilih = computed<Pesanan | null>(() => this.daftar().find((p) => p.id === this.pilihId()) ?? this.daftar()[0] ?? null);

  constructor() {
    this.muat();
    this.api.get<ObatApotek[]>('/apotek/petugas/obat').then((o) => this.obat.set(o)).catch(() => {});
    const t = setInterval(() => this.muat(), 10000);
    inject(DestroyRef).onDestroy(() => { clearInterval(t); this.lepasResep(); });

    // Ganti pesanan -> kosongkan catatan dan tutup resep sebelumnya.
    effect(() => {
      this.terpilih()?.id;
      untracked(() => { this.catatan.set(''); this.lepasResep(); });
    });
  }

  private async muat() {
    try { this.pesanan.set(await this.api.get<Pesanan[]>('/apotek/petugas/pesanan')); } catch { /* dicoba lagi di putaran berikutnya */ }
  }

  protected pilihTab(t: Tab) {
    this.tabAktif.set(t);
    this.pilihId.set(null);
  }

  protected status(s: string, metode?: string) {
    return infoStatus(s, metode);
  }

  protected keras(obatId: number) {
    return this.obat().find((o) => o.id === obatId)?.kategori === 'KERAS';
  }

  protected aksi(p: Pesanan): Aksi[] {
    switch (p.status) {
      case 'MENUNGGU_RESEP': return [
        { ke: 'DIPROSES', label: 'Resep valid, siapkan obat', gaya: 'btn-primary' },
        { ke: 'DITOLAK', label: 'Tolak resep', gaya: 'btn-error btn-outline', alasan: true },
      ];
      case 'BARU': return [
        { ke: 'DIPROSES', label: 'Siapkan obat', gaya: 'btn-primary' },
        { ke: 'DIBATALKAN', label: 'Batalkan', gaya: 'btn-ghost', alasan: true },
      ];
      case 'DIPROSES': return [
        p.metode === 'ANTAR'
          ? { ke: 'SIAP_DIAMBIL', label: 'Siap dijemput ojol', gaya: 'btn-primary' }
          : { ke: 'SIAP_DIAMBIL', label: 'Obat siap diambil', gaya: 'btn-primary' },
        { ke: 'DIBATALKAN', label: 'Batalkan', gaya: 'btn-ghost', alasan: true },
      ];
      case 'SIAP_DIAMBIL': return [
        p.metode === 'ANTAR'
          ? { ke: 'SELESAI', label: 'Sudah diserahkan ke kurir', gaya: 'btn-primary' }
          : { ke: 'SELESAI', label: 'Sudah diambil dan dibayar', gaya: 'btn-primary' },
        { ke: 'DIBATALKAN', label: p.metode === 'ANTAR' ? 'Batalkan (tidak dijemput)' : 'Batalkan (tidak diambil)', gaya: 'btn-ghost', alasan: true },
      ];
      case 'DIKIRIM': return [{ ke: 'SELESAI', label: 'Sudah diterima pembeli', gaya: 'btn-primary' }];
      default: return [];
    }
  }

  protected async ubahStatus(p: Pesanan, a: Aksi) {
    if (a.alasan && !this.catatan().trim()) {
      this.klinik.beriTahu('Tulis catatan untuk pembeli terlebih dahulu.', 'error');
      return;
    }
    this.menyimpan.set(true);
    try {
      const baru = await this.api.post<Pesanan>(`/apotek/petugas/pesanan/${p.id}/status`, { status: a.ke, catatan: this.catatan().trim() || null });
      this.pesanan.update((d) => d.map((x) => (x.id === baru.id ? baru : x)));
      this.klinik.beriTahu(`${p.kode}: ${this.status(a.ke, p.metode).label}.`);
      this.catatan.set('');
      if (['DITOLAK', 'DIBATALKAN'].includes(a.ke)) this.api.get<ObatApotek[]>('/apotek/petugas/obat').then((o) => this.obat.set(o)).catch(() => {});
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Status gagal diubah.', 'error');
    } finally {
      this.menyimpan.set(false);
    }
  }

  protected async lihatResep(p: Pesanan) {
    try {
      const file = await this.api.blob(`/apotek/petugas/pesanan/${p.id}/resep`);
      this.lepasResep();
      this.resep.set({ url: URL.createObjectURL(file), pdf: file.type === 'application/pdf' });
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Resep gagal dimuat.', 'error');
    }
  }

  private lepasResep() {
    const r = this.resep();
    if (r) URL.revokeObjectURL(r.url);
    this.resep.set(null);
  }

  protected async simpanObat(o: ObatApotek, ubah: { stok?: number; aktif?: boolean; alasan?: string }) {
    if (ubah.stok !== undefined && (!Number.isInteger(ubah.stok) || ubah.stok < 0)) {
      this.klinik.beriTahu('Stok harus angka bulat 0 atau lebih.', 'error');
      return;
    }
    if (ubah.stok !== undefined) {
      // Perubahan stok wajib beralasan: tercatat di kartu stok (penyesuaian) dan audit log.
      const alasan = prompt(`Alasan mengubah stok ${o.nama} dari ${o.stok} menjadi ${ubah.stok}? (mis. salah hitung, rusak, hilang)`);
      if (!alasan || alasan.trim().length < 5) {
        this.klinik.beriTahu('Perubahan stok dibatalkan: alasan wajib diisi (minimal 5 huruf).', 'error');
        this.obat.update((d) => [...d]);
        return;
      }
      ubah = { ...ubah, alasan: alasan.trim() };
    }
    try {
      const baru = await this.api.patch<ObatApotek>(`/apotek/petugas/obat/${o.id}`, ubah);
      this.obat.update((d) => d.map((x) => (x.id === baru.id ? baru : x)));
      this.klinik.beriTahu(`${o.nama} disimpan.`);
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Perubahan gagal disimpan.', 'error');
    }
  }
}
