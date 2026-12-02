import { Component, effect, inject, input, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { Cetak } from '../../core/cetak';
import { rupiah } from '../../core/format';
import { Struk } from '../apotek-operasional/kasir-apotek';

// Struk penjualan apotek ukuran printer kasir (lebar ±58–80 mm). Tombol cetak memakai dialog print browser.
@Component({
  selector: 'app-cetak-struk',
  styles: [`
    :host { display: block; background: white; color: #000; min-height: 100vh; }
    .struk { width: var(--lebar, 72mm); margin: 0 auto; padding: 6mm 3mm; font-family: "Courier New", monospace; font-size: 10.5pt; line-height: 1.35; }
    .tengah { text-align: center; }
    .multi { white-space: pre-line; }
    .garis { border-top: 1px dashed #000; margin: 4pt 0; }
    .baris { display: flex; justify-content: space-between; gap: 6pt; }
    @media print { .no-print { display: none !important; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Tutup</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as s) {
      <div class="struk" [style.--lebar]="cetakSvc.lebarIsi()">
        <div class="tengah"><b>{{ s.namaApotek }}</b>@if (s.alamatApotek) { <br>{{ s.alamatApotek }} }@if (cetakSvc.atur().kopStruk; as kop) { <br><span class="multi">{{ kop }}</span> }</div>
        <div class="garis"></div>
        <div>No: {{ s.nomor }}</div>
        <div>Tgl: {{ waktu(s.waktu) }}</div>
        <div>Kasir: {{ s.kasir }}</div>
        @if (s.namaPembeli) { <div>Pembeli: {{ s.namaPembeli }}</div> }
        <div class="garis"></div>
        @for (i of s.item; track $index) {
          <div>{{ i.namaObat }}</div>
          <div class="baris"><span>{{ i.jumlah }} x {{ rp(i.harga) }}</span><span>{{ rp(i.subtotal) }}</span></div>
        }
        @for (rc of s.racikan ?? []; track $index) {
          <div>{{ rc.nama }}: {{ rc.jumlahBungkus }} {{ rc.bentuk.toLowerCase() }}@if (rc.aturanPakai) { · {{ rc.aturanPakai }} }</div>
          <div class="baris"><span>Jasa racik</span><span>{{ rp(rc.biayaRacik) }}</span></div>
        }
        <div class="garis"></div>
        @if (s.diskon > 0) {
          <div class="baris"><span>Subtotal</span><span>{{ rp(s.subtotal) }}</span></div>
          <div class="baris"><span>Promo {{ s.promo }}</span><span>-{{ rp(s.diskon) }}</span></div>
        }
        <div class="baris"><b>TOTAL</b><b>{{ rp(s.total) }}</b></div>
        @if (s.pembayaran?.length) {
          <!-- Split payment: rincian per metode bayar + kembalian (hanya dari tunai) -->
          @for (b of s.pembayaran; track $index) {
            <div class="baris"><span>{{ b.label }}@if (b.noReferensi) { <br><small>Ref {{ b.noReferensi }}</small> }</span><span>{{ rp(b.metode === 'TUNAI' ? b.diterima : b.nominal) }}</span></div>
          }
          <div class="baris"><span>Kembali</span><span>{{ rp(s.kembalian) }}</span></div>
        } @else {
          <div class="baris"><span>{{ s.metodeBayar }}</span><span>{{ rp(s.dibayar) }}</span></div>
          @if (s.metodeBayar === 'TUNAI') { <div class="baris"><span>Kembali</span><span>{{ rp(s.kembalian) }}</span></div> }
        }
        @if (s.noResep) {
          <div class="garis"></div>
          <div>Resep: {{ s.noResep }}</div><div>Dokter: {{ s.dokterPenulis }}</div><div>Pasien: {{ s.namaPasien }}</div>
        }
        <div class="garis"></div>
        <div class="tengah multi">{{ cetakSvc.atur().catatanKaki || KAKI_BAWAAN }}</div>
      </div>
    }
  `,
})
export class CetakStruk {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  protected readonly cetakSvc = inject(Cetak);
  protected readonly KAKI_BAWAAN = 'Terima kasih, semoga lekas sembuh.\nObat yang sudah dibeli tidak dapat ditukar.';
  protected readonly rp = rupiah;
  protected readonly data = signal<Struk | null>(null);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      Promise.all([this.api.get<Struk>(`/apotek/kasir/penjualan/${this.id()}`), this.cetakSvc.muat()])
        .then(([s, atur]) => {
          this.data.set(s);
          if (atur.cetakOtomatis) setTimeout(() => this.cetak(), 300);
        })
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Struk gagal dimuat.'));
    });
  }

  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' }); }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
