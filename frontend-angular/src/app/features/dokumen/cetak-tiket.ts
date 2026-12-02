import { Component, effect, inject, input, signal } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import QRCode from 'qrcode';
import { Api, ApiError } from '../../core/api';
import { Cetak } from '../../core/cetak';
import { tanggalPanjang } from '../../core/format';
import { CABANG } from '../../data/cabang';

interface TiketCetak {
  tiket: string; kodeFasilitas: string; namaFasilitas: string; alamatFasilitas: string | null; tanggal: string; waktu: string;
  namaPasien: string; rm: string; poli: string; dokter: string | null; penjamin: string; didepan: number;
  kodeBooking: string | null; jamJanji: string | null; portalUrl: string | null;
}

// Tiket antrean untuk pasien, dicetak di loket pendaftaran (printer thermal 58–80 mm).
// Dialog cetak terbuka otomatis; kode QR membuka halaman cek antrean di portal pasien.
@Component({
  selector: 'app-cetak-tiket',
  styles: [`
    :host { display: block; background: white; color: #000; min-height: 100vh; }
    .tiket { width: var(--lebar, 72mm); margin: 0 auto; padding: 5mm 3mm; font-family: Arial, Helvetica, sans-serif; font-size: 10pt; line-height: 1.35; }
    .tengah { text-align: center; }
    .garis { border-top: 1px dashed #000; margin: 5pt 0; }
    .nomor { font-size: 40pt; font-weight: 800; letter-spacing: 1pt; line-height: 1.1; margin: 2pt 0; }
    .kecil { font-size: 8.5pt; }
    .multi { white-space: pre-line; }
    .baris { display: flex; justify-content: space-between; gap: 6pt; }
    .baris span:last-child { text-align: right; font-weight: 600; }
    .qr { width: 30mm; height: 30mm; margin: 3pt auto; }
    @media print { .no-print { display: none !important; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak ulang</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Kembali</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as t) {
      <div class="tiket" [style.--lebar]="cetakSvc.lebarIsi()">
        <div class="tengah"><b>{{ t.namaFasilitas }}</b>@if (t.alamatFasilitas) { <br><span class="kecil">{{ t.alamatFasilitas }}</span> }@if (cetakSvc.atur().kopStruk; as kop) { <br><span class="kecil multi">{{ kop }}</span> }</div>
        <div class="garis"></div>
        <div class="tengah">
          <div>NOMOR ANTREAN</div>
          <div class="nomor">{{ t.tiket }}</div>
          <div><b>{{ t.poli }}</b></div>
          @if (t.dokter) { <div class="kecil">{{ t.dokter }}</div> }
        </div>
        <div class="garis"></div>
        <div class="baris"><span>Pasien</span><span>{{ t.namaPasien }}</span></div>
        <div class="baris"><span>No. RM</span><span>{{ t.rm }}</span></div>
        <div class="baris"><span>Penjamin</span><span>{{ t.penjamin }}</span></div>
        <div class="baris"><span>Tanggal</span><span>{{ tanggal(t.tanggal) }}</span></div>
        <div class="baris"><span>Jam ambil</span><span>{{ jam(t.waktu) }}</span></div>
        @if (t.kodeBooking) { <div class="baris"><span>Booking online</span><span>{{ t.kodeBooking }}@if (t.jamJanji) { · {{ t.jamJanji }} }</span></div> }
        <div class="baris"><span>Di depan Anda</span><span>{{ t.didepan }} orang</span></div>
        <div class="garis"></div>
        @if (qr()) {
          <div class="qr" role="img" [attr.aria-label]="'Kode QR pantau antrean ' + t.tiket" [innerHTML]="qr()"></div>
          <div class="tengah kecil">Pindai untuk memantau antrean dari HP</div>
        }
        <div class="garis"></div>
        <div class="tengah kecil">Simpan tiket ini. Nomor dipanggil sesuai urutan.<br>Bila terlewat, lapor ke petugas pendaftaran.</div>
        @if (cetakSvc.atur().catatanKaki; as kaki) { <div class="tengah kecil multi">{{ kaki }}</div> }
      </div>
    }
  `,
})
export class CetakTiket {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  private readonly sanitizer = inject(DomSanitizer);
  protected readonly cetakSvc = inject(Cetak);
  protected readonly data = signal<TiketCetak | null>(null);
  protected readonly qr = signal<SafeHtml | null>(null);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      Promise.all([this.api.get<TiketCetak>(`/kunjungan/${this.id()}/tiket`), this.cetakSvc.muat()])
        .then(async ([t, atur]) => {
          this.data.set(t);
          await this.buatQr(t).catch(() => { /* tiket tetap bisa dicetak tanpa QR */ });
          // Tunggu tampilan selesai digambar, lalu buka dialog cetak (bila cetak otomatis aktif di pengaturan printer).
          if (atur.cetakOtomatis) setTimeout(() => this.cetak(), 300);
        })
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Tiket gagal dimuat.'));
    });
  }

  /** QR berisi tautan halaman cek antrean di portal pasien (bukan server lokal, yang tidak bisa diakses dari HP pasien). */
  private async buatQr(t: TiketCetak) {
    const cabang = CABANG.find((c) => c.kodeFasilitas === t.kodeFasilitas)?.kode ?? '';
    const asal = (t.portalUrl || location.origin).replace(/\/$/, '');
    const tautan = `${asal}/antrean?cabang=${cabang}&tiket=${encodeURIComponent(t.tiket)}&tanggal=${t.tanggal}`;
    // SVG dibuat sendiri oleh library dari teks tautan, jadi aman ditandai terpercaya.
    const svg = await QRCode.toString(tautan, { type: 'svg', margin: 0, width: 113, color: { dark: '#000000', light: '#ffffff' } });
    this.qr.set(this.sanitizer.bypassSecurityTrustHtml(svg));
  }

  protected tanggal(iso: string) { return tanggalPanjang(iso); }
  protected jam(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
