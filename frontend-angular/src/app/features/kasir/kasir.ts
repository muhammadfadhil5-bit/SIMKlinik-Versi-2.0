import { Component, DestroyRef, computed, effect, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { Kosong, PageHeader } from '../../shared/ui';
import { KoreksiKasir } from './koreksi';
import { ShiftBar } from './shift-bar';
import { ResepKasir } from './resep-kasir';
import { KasirLab } from './kasir-lab';
import { HasilSplitBayar, SplitBayar } from '../../shared/split-bayar';
import { InvoiceBaris, InvoiceTagihan, InvoiceTagihanData, TambahanLokal, TarifNonMedis } from '../../shared/invoice-tagihan';

interface AntreanTagihan { konteks: 'RJ' | 'IGD' | 'RI'; refId: number; nomor: string; namaPasien: string; rm: string; unit: string; penjamin: string; waktu: string }

const LABEL_KONTEKS: Record<string, string> = { RJ: 'Rawat jalan', IGD: 'IGD', RI: 'Rawat inap' };

/**
 * Editor tagihan kasir bergaya dokumen invoice: dokumen "TAGIHAN PASIEN" (komponen yang sama dengan cetak A4) + panel kasir
 * (ganti obat rawat jalan, split payment, Simpan Draft, Selesaikan Pembayaran). Semua angka dihitung ulang server saat disimpan/dibayar.
 */
@Component({
  selector: 'app-form-invoice',
  imports: [InvoiceTagihan, ResepKasir, SplitBayar],
  styles: [`
    .bingkai { background: #e5e7eb; padding: 14px; border-radius: 10px; overflow-x: auto; }
    .bingkai app-invoice-tagihan { width: 210mm; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,.12); }
  `],
  template: `
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-3">{{ galat() }}</p> }
    @if (data(); as d) {
      <div class="bingkai">
        <app-invoice-tagihan [data]="d" [edit]="true" [nonaktif]="lihat() || proses()" [tambahan]="tambahan()" [tarif]="tarif()"
          (pindah)="pindah($event)" (gantiObat)="bukaGantiObat($event)" (tambahanBerubah)="tambahan.set($event); draftBerubah.set(true)" />
      </div>

      <!-- Panel kasir (tidak ikut tercetak): ganti obat, pembayaran, aksi -->
      @if (d.konteks === 'RJ') {
        <!-- Stok obat resep & substitusi obat setara (aturan substitusi yang sudah ada) -->
        <div class="mt-3"><app-resep-kasir [kunjunganId]="d.refId" [lihat]="lihat()" [fokusObatId]="obatDipilih()" (fokusDitangani)="obatDipilih.set(null)" (siap)="resepSiap.set($event); muat()" /></div>
      }
      @if (d.adaObatMenunggu) { <p class="alert alert-warning alert-soft text-sm mt-3">{{ d.catatan }} Pembayaran dibuka setelah obat diserahkan atau dibatalkan.</p> }
      @if (totalPasien() > 0) {
        <div class="mt-4">
          <p class="text-sm font-semibold mb-1">Pembayaran</p>
          <app-split-bayar [total]="totalPasien()" [nonaktif]="lihat() || proses()" (berubah)="split.set($event)" />
        </div>
      }
      <div class="flex flex-wrap items-end justify-between gap-4 mt-5 pt-4 border-t border-base-300">
        <div>
          <p class="text-sm text-base-content/70">Total bayar pasien</p>
          <p class="text-3xl font-extrabold text-primary tabular-nums">{{ rp(totalPasien()) }}</p>
          @if (draftBerubah()) { <p class="text-xs text-warning">Item non-medis belum disimpan.</p> }
        </div>
        <div class="flex flex-wrap gap-2">
          <button type="button" class="btn" [disabled]="lihat() || proses()" (click)="simpanDraft()">Simpan Draft</button>
          <button type="button" class="btn btn-primary" [disabled]="lihat() || proses() || !bolehBayar()" (click)="selesaikan()">Selesaikan Pembayaran</button>
        </div>
      </div>
    } @else if (!galat()) { <p class="text-sm text-base-content/60">Memuat tagihan…</p> }
  `,
})
export class FormInvoice {
  readonly konteks = input.required<'RJ' | 'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  private readonly router = inject(Router);
  private readonly auth = inject(Auth);
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Kasir'));
  protected readonly rp = rupiah;
  protected readonly data = signal<InvoiceTagihanData | null>(null);
  protected readonly tarif = signal<TarifNonMedis[]>([]);
  protected readonly tambahan = signal<TambahanLokal[]>([]);
  protected readonly draftBerubah = signal(false);
  protected readonly split = signal<HasilSplitBayar | null>(null);
  protected readonly resepSiap = signal(true);
  protected readonly obatDipilih = signal<number | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  constructor() {
    this.api.get<TarifNonMedis[]>('/tagihan/tarif-non-medis').then((t) => this.tarif.set(t)).catch(() => {});
    effect(() => { this.konteks(); this.refId(); this.data.set(null); this.resepSiap.set(true); this.muat(true); });
  }

  /** Muat invoice dari server. awal = juga isi ulang daftar item non-medis lokal dari draft tersimpan. */
  async muat(awal = false) {
    try {
      const d = await this.api.get<InvoiceTagihanData>(`/tagihan/${this.konteks()}/${this.refId()}`);
      this.data.set(d);
      this.galat.set('');
      if (awal || !this.draftBerubah()) {
        this.tambahan.set(d.grup.flatMap((g) => g.baris).filter((b) => b.nonMedis && b.kodeTarif)
          .map((b) => ({ kodeTarif: b.kodeTarif!, nama: b.nama, harga: b.harga, jumlah: b.qty })));
        this.draftBerubah.set(false);
      }
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Tagihan gagal dimuat.'); }
  }

  /** Total bayar pasien realtime (item non-medis lokal ikut); sama dengan ringkasan di dokumen. */
  protected readonly totalPasien = computed(() => {
    const d = this.data();
    if (!d) return 0;
    const tersimpan = d.grup.flatMap((g) => g.baris).filter((b) => b.nonMedis).reduce((a, b) => a + b.total, 0);
    return d.totalPasien - tersimpan + this.tambahan().reduce((a, t) => a + t.harga * t.jumlah, 0);
  });

  protected readonly bolehBayar = computed(() => {
    const d = this.data();
    return !!d && !d.lunas && !d.adaObatMenunggu && this.resepSiap() && (this.totalPasien() === 0 || !!this.split()?.valid);
  });

  /** Item tidak ditanggung penjamin → bayar pasien (atau sebaliknya). Alasan wajib, tercatat di audit log. */
  protected async pindah(e: { baris: InvoiceBaris; kePasien: boolean }) {
    const alasan = prompt(e.kePasien ? `Alasan ${e.baris.nama} dibayar pasien (tidak ditanggung penjamin):` : `Alasan ${e.baris.nama} dikembalikan ke penjamin:`);
    if (!alasan?.trim()) return;
    this.proses.set(true); this.galat.set('');
    try {
      await this.api.post(`/penjamin/tagihan/${this.konteks()}/${this.refId()}/${e.kePasien ? 'pribadi' : 'penjamin'}`, { kunci: e.baris.kunci, alasan });
      await this.muat();
      this.klinik.beriTahu(e.kePasien ? `${e.baris.nama} dipindah ke bayar pasien.` : `${e.baris.nama} dikembalikan ke penjamin.`);
    } catch (err) { this.galat.set(err instanceof ApiError ? err.message : 'Gagal memindah item.'); }
    finally { this.proses.set(false); }
  }

  /** Tombol pada baris obat invoice membuka substitusi obat setara di panel resep. */
  protected bukaGantiObat(baris: InvoiceBaris) {
    if (this.konteks() !== 'RJ') return;
    const id = Number(baris.kunci.replace('OBAT:', ''));
    if (Number.isInteger(id) && id > 0) this.obatDipilih.set(id);
  }

  private async simpanTambahan() {
    const d = await this.api.put<InvoiceTagihanData>(`/tagihan/${this.konteks()}/${this.refId()}/tambahan`,
      { items: this.tambahan().map((t) => ({ kodeTarif: t.kodeTarif, jumlah: t.jumlah })) });
    this.data.set(d);
    this.draftBerubah.set(false);
    return d;
  }

  protected async simpanDraft() {
    this.proses.set(true); this.galat.set('');
    try { await this.simpanTambahan(); this.klinik.beriTahu(`Draft tagihan ${this.data()?.noTagihan} disimpan.`); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Draft gagal disimpan.'); }
    finally { this.proses.set(false); }
  }

  /** Simpan item non-medis, lalu bayar lewat endpoint konteksnya (dihitung ulang server) → struk otomatis dengan QR penilaian. */
  protected async selesaikan() {
    const s = this.split();
    this.proses.set(true); this.galat.set('');
    try {
      const d = await this.simpanTambahan();
      if (Math.round(d.totalPasien) !== Math.round(this.totalPasien())) throw new ApiError('Total tagihan berubah setelah disimpan. Periksa lagi lalu bayar.', 409);
      const pembayaran = d.totalPasien > 0 && s ? s.baris : null;
      const metode = d.totalPasien > 0 ? 'Tunai' : d.penjamin.kategori;
      const url = d.konteks === 'RJ' ? `/pelayanan/${d.refId}/bayar` : d.konteks === 'IGD' ? `/igd/${d.refId}/bayar` : `/rawat-inap/${d.refId}/bayar`;
      await this.api.post(url, { metode, pembayaran });
      await this.klinik.muatKunjungan().catch(() => {});
      this.klinik.beriTahu(`Pembayaran ${d.noKunjungan} lunas.`);
      this.router.navigate(['/staff/cetak/struk-klinik', d.konteks, d.refId]);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Pembayaran gagal.'); await this.muat(); }
    finally { this.proses.set(false); }
  }
}

@Component({
  selector: 'app-kasir',
  imports: [PageHeader, Kosong, FormInvoice, KoreksiKasir, ShiftBar, KasirLab],
  template: `
    <app-page-header judul="Kasir" sub="Tagihan rawat jalan, IGD, dan rawat inap dalam bentuk invoice. Yang tampil di sini = yang dicetak." />
    <!-- Shift kasir: dipakai untuk semua pembayaran. -->
    <app-shift-bar />
    <!-- Lab rawat jalan pasien umum: bayar dulu sebelum diperiksa -->
    <app-kasir-lab />
    <div class="grid grid-cols-1 xl:grid-cols-[280px_minmax(0,1fr)] gap-4 items-start">
      <section class="bg-base-100 border border-base-300 rounded-box p-3">
        <h2 class="font-extrabold px-1 mb-2">Tagihan terbuka <span class="badge badge-sm">{{ antrean().length }}</span></h2>
        <ul class="menu w-full p-0 gap-1">
          @for (a of antrean(); track a.konteks + a.refId) {
            <li><button type="button" [class.menu-active]="kunci(a) === kunci(terpilih())" (click)="pilih.set(kunci(a))">
              <span class="flex flex-col items-start">
                <span><b>{{ a.nomor }}</b> {{ a.namaPasien }}</span>
                <span class="text-xs opacity-70">{{ labelKonteks[a.konteks] }} · {{ a.unit }} · {{ a.penjamin }}</span>
              </span>
            </button></li>
          } @empty { <li class="text-sm text-base-content/60 px-2 py-4">Tagihan muncul setelah dokter selesai memeriksa, IGD selesai, atau pasien rawat inap pulang.</li> }
        </ul>
      </section>
      <section class="bg-base-100 border border-base-300 rounded-box p-4 min-w-0">
        @if (terpilih(); as t) { <app-form-invoice [konteks]="t.konteks" [refId]="t.refId" /> } @else { <app-kosong judul="Tidak ada tagihan terbuka" /> }
      </section>
    </div>
    <app-koreksi-kasir />
  `,
})
export class Kasir {
  private readonly api = inject(Api);
  protected readonly labelKonteks = LABEL_KONTEKS;
  protected readonly antrean = signal<AntreanTagihan[]>([]);
  protected readonly pilih = signal<string | null>(null);
  protected readonly terpilih = computed(() => this.antrean().find((a) => this.kunci(a) === this.pilih()) ?? this.antrean()[0] ?? null);
  protected kunci(a: AntreanTagihan | null) { return a ? `${a.konteks}:${a.refId}` : ''; }

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 5000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try {
      const baru = await this.api.get<AntreanTagihan[]>('/tagihan/antrean');
      // Hindari menggambar ulang editor bila antrean tidak berubah.
      if (JSON.stringify(baru) !== JSON.stringify(this.antrean())) this.antrean.set(baru);
    } catch { /* biarkan */ }
  }
}
