import { Component, effect, inject, input, signal } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import QRCode from 'qrcode';
import { Api, ApiError } from '../../core/api';
import { Cetak } from '../../core/cetak';
import { rupiah } from '../../core/format';

interface BarisStruk { metode: string; label: string; nominal: number; diterima: number; kembalian: number; noReferensi: string | null }
interface StrukKlinik {
  namaFasilitas: string; alamatFasilitas: string | null; konteks: string; nomor: string; waktu: string | null; namaPasien: string; rm: string; layanan: string;
  penjamin: string; totalLayanan: number; ditanggungPenjamin: number; dibayarPasien: number; pembayaran: BarisStruk[]; kembalian: number; uangDiterima: number;
  kasir: string; urlPenilaian: string | null;
}

// Struk pembayaran klinik (rawat jalan, IGD, rawat inap) ukuran printer kasir: rincian per metode bayar (split payment) + kembalian,
// dan QR penilaian kepuasan pasien.
@Component({
  selector: 'app-cetak-struk-klinik',
  styles: [`
    :host { display: block; background: white; color: #000; min-height: 100vh; }
    .struk { width: var(--lebar, 72mm); margin: 0 auto; padding: 6mm 3mm; font-family: "Courier New", monospace; font-size: 10.5pt; line-height: 1.35; }
    .tengah { text-align: center; }
    .garis { border-top: 1px dashed #000; margin: 4pt 0; }
    .baris { display: flex; justify-content: space-between; gap: 6pt; }
    .qr { display: flex; justify-content: center; margin: 4pt 0; }
    .multi { white-space: pre-line; }
    @media print { .no-print { display: none !important; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak</button>
      @if (data()?.urlPenilaian) { <button type="button" class="btn btn-secondary btn-sm" (click)="isiDiTablet()">Penilaian di tablet ini</button> }
      @if (konteks() !== 'LAB') { <button type="button" class="btn btn-outline btn-sm" (click)="invoice()">Invoice A4</button> }
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Kembali</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as s) {
      <div class="struk" [style.--lebar]="cetakSvc.lebarIsi()">
        <div class="tengah"><b>{{ s.namaFasilitas }}</b>@if (s.alamatFasilitas) { <br>{{ s.alamatFasilitas }} }@if (cetakSvc.atur().kopStruk; as kop) { <br><span class="multi">{{ kop }}</span> }</div>
        <div class="garis"></div>
        <div>No: {{ s.nomor }}</div>
        @if (s.waktu) { <div>Tgl: {{ waktu(s.waktu) }}</div> }
        <div>Pasien: {{ s.namaPasien }} ({{ s.rm }})</div>
        <div>{{ s.layanan }}</div>
        <div>Kasir: {{ s.kasir }}</div>
        <div class="garis"></div>
        <div class="baris"><span>Total layanan</span><span>{{ rp(s.totalLayanan) }}</span></div>
        @if (s.ditanggungPenjamin > 0) { <div class="baris"><span>Ditanggung {{ s.penjamin }}</span><span>-{{ rp(s.ditanggungPenjamin) }}</span></div> }
        <div class="baris"><b>Dibayar pasien</b><b>{{ rp(s.dibayarPasien) }}</b></div>
        @if (s.pembayaran.length) {
          <div class="garis"></div>
          @for (b of s.pembayaran; track $index) {
            <div class="baris"><span>{{ b.label }}@if (b.noReferensi) { <br><small>Ref {{ b.noReferensi }}</small> }</span><span>{{ rp(b.metode === 'TUNAI' ? b.diterima : b.nominal) }}</span></div>
          }
          <div class="baris"><span>Kembalian</span><span>{{ rp(s.kembalian) }}</span></div>
        }
        @if (qr()) {
          <div class="garis"></div>
          <div class="tengah">Beri penilaian kunjungan Anda:</div>
          <div class="qr" [innerHTML]="qr()"></div>
        }
        <div class="garis"></div>
        <div class="tengah multi">{{ cetakSvc.atur().catatanKaki || 'Terima kasih, semoga lekas sembuh' }}</div>
      </div>
    }
  `,
})
export class CetakStrukKlinik {
  readonly konteks = input.required<string>();
  readonly refId = input.required<string>();
  private readonly api = inject(Api);
  private readonly sanitizer = inject(DomSanitizer);
  protected readonly cetakSvc = inject(Cetak);
  protected readonly rp = rupiah;
  protected readonly data = signal<StrukKlinik | null>(null);
  protected readonly qr = signal<SafeHtml | null>(null);
  protected readonly galat = signal('');
  private sudahCetak = false;

  constructor() {
    effect(() => {
      Promise.all([this.api.get<StrukKlinik>(`/pembayaran/struk/${this.konteks()}/${this.refId()}`), this.cetakSvc.muat()])
        .then(async ([d, atur]) => {
          // QR dibuat dulu supaya ikut tercetak di bagian bawah struk yang sama.
          // SVG dibuat sendiri oleh library dari teks tautan, jadi aman ditandai terpercaya.
          if (d.urlPenilaian) {
            try { this.qr.set(this.sanitizer.bypassSecurityTrustHtml(await QRCode.toString(d.urlPenilaian, { type: 'svg', margin: 0, width: 110, color: { dark: '#000000', light: '#ffffff' } }))); }
            catch { /* struk tetap dicetak tanpa QR */ }
          }
          this.data.set(d);
          // Cetak otomatis mengikuti pengaturan printer cabang (Pengaturan Cabang → Printer).
          if (atur.cetakOtomatis && !this.sudahCetak) { this.sudahCetak = true; setTimeout(() => this.cetak(), 300); }
        })
        .catch((e) => this.galat.set(
          // Status 200 tapi bukan JSON = server API belum memuat endpoint struk (web baru, API lama): perlu restart server.
          e instanceof ApiError && e.status === 200 ? 'Server klinik belum versi terbaru (endpoint struk belum ada). Tutup jendela server lalu jalankan ulang jalankan-erp.ps1.'
            : e instanceof ApiError ? e.message : 'Struk gagal dimuat.'));
    });
  }

  /** Tablet kasir: buka form penilaian di layar ini (tab yang sama). */
  protected isiDiTablet() {
    const u = new URL(this.data()!.urlPenilaian!);
    location.assign(`${u.pathname}?c=${u.searchParams.get('c') ?? ''}&k=tablet`);
  }

  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }); }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
  /** Invoice A4 (cetak / unduh PDF), tab yang sama. */
  protected invoice() { location.assign(`/staff/cetak/invoice/${this.konteks()}/${this.refId()}`); }
}
