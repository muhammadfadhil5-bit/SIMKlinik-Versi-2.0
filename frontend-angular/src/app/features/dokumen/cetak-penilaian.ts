import { Component, effect, inject, input, signal } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { Router } from '@angular/router';
import QRCode from 'qrcode';
import { Api, ApiError } from '../../core/api';

interface Undangan { token: string; url: string; kedaluwarsaPada: string; sudahDiisi: boolean; layanan: string }

// Slip penilaian kepuasan (ukuran struk kasir): link + QR unik untuk kunjungan yang sudah dibayar. Bisa juga langsung diisi di tablet kasir.
@Component({
  selector: 'app-cetak-penilaian',
  styles: [`
    :host { display: block; background: white; color: #000; min-height: 100vh; }
    .struk { width: 72mm; margin: 0 auto; padding: 6mm 3mm; font-family: "Courier New", monospace; font-size: 10.5pt; line-height: 1.35; text-align: center; }
    .garis { border-top: 1px dashed #000; margin: 4pt 0; }
    .qr { display: flex; justify-content: center; margin: 6pt 0; }
    @media print { .no-print { display: none !important; } }
  `],
  template: `
    <div class="no-print flex flex-wrap gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data() || data()!.sudahDiisi">Cetak slip</button>
      <button type="button" class="btn btn-secondary btn-sm" (click)="isiDiTablet()" [disabled]="!data() || data()!.sudahDiisi">Isi di tablet ini</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Kembali</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as d) {
      @if (d.sudahDiisi) { <p class="no-print text-center text-success p-4">Pasien sudah mengisi penilaian untuk kunjungan ini. Terima kasih!</p> }
      <div class="struk">
        <b>Bagaimana kunjungan Anda?</b>
        <div>{{ d.layanan }}</div>
        <div class="garis"></div>
        <div>Pindai QR untuk memberi penilaian (1–5 bintang):</div>
        <div class="qr" [innerHTML]="qr()"></div>
        <div style="font-size: 8pt; word-break: break-all">{{ d.url }}</div>
        <div class="garis"></div>
        <div style="font-size: 9pt">Berlaku sampai {{ tgl(d.kedaluwarsaPada) }} · satu kali isi</div>
      </div>
    }
  `,
})
export class CetakPenilaian {
  readonly konteks = input.required<string>();
  readonly refId = input.required<string>();
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly sanitizer = inject(DomSanitizer);
  protected readonly data = signal<Undangan | null>(null);
  protected readonly qr = signal<SafeHtml>('');
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      this.api.get<Undangan>(`/penilaian/undangan?konteks=${this.konteks()}&refId=${this.refId()}`)
        .then(async (d) => {
          this.data.set(d);
          // SVG dibuat sendiri oleh library dari teks tautan, jadi aman ditandai terpercaya.
          this.qr.set(this.sanitizer.bypassSecurityTrustHtml(await QRCode.toString(d.url, { type: 'svg', margin: 0, width: 130, color: { dark: '#000000', light: '#ffffff' } })));
        })
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Undangan penilaian gagal dimuat.'));
    });
  }

  /** Tablet kasir: buka form penilaian di layar ini (tab yang sama). */
  protected isiDiTablet() {
    const d = this.data()!;
    const u = new URL(d.url);
    this.router.navigateByUrl(`/nilai/${d.token}?c=${u.searchParams.get('c') ?? ''}&k=tablet`);
  }

  protected tgl(iso: string) { return new Date(iso).toLocaleDateString('id-ID', { day: 'numeric', month: 'long', year: 'numeric' }); }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
