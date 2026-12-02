import { Component, effect, inject, input, signal, viewChild } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { CloudStateService } from '../../core/services/cloud-state.service';
import { DokumenPo, namaFilePo, unduhPdfDariElemen } from './po-dokumen';
import { PoDokumenComponent } from './po-dokumen.component';

/**
 * Halaman cetak Purchase Order (A4), memakai komponen dokumen yang SAMA dengan editor.
 * Cetak = dialog cetak browser; Unduh PDF = gambar dari dokumen yang tampil (?unduh=1 langsung mengunduh).
 * PO yang belum disetujui diberi watermark DRAFT. Dibuka di tab yang sama.
 */
@Component({
  selector: 'app-cetak-po',
  imports: [PoDokumenComponent],
  styles: [`
    :host { display: block; background: #e5e7eb; min-height: 100vh; font-family: "Segoe UI", Roboto, Arial, sans-serif; }
    .alat { display: flex; gap: 8px; justify-content: center; padding: 12px; background: #f3f4f6; border-bottom: 1px solid #d1d5db; }
    .alat button { border: 1px solid #00524f; background: #fff; color: #00524f; padding: 6px 14px; border-radius: 6px; font-weight: 600; cursor: pointer; }
    .alat button.utama { background: #00524f; color: #fff; }
    .alat button:disabled { opacity: .5; cursor: default; }
    .galat { text-align: center; color: #b91c1c; padding: 24px; }
    .bungkus { padding: 16px 0; }
    .bungkus app-po-dokumen { width: 210mm; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,.12); }
    @page { size: A4; margin: 0; }
    @media print {
      :host { background: #fff; }
      .alat { display: none !important; }
      .bungkus { padding: 0; }
      .bungkus app-po-dokumen { box-shadow: none; }
    }
  `],
  template: `
    <div class="alat">
      <button type="button" class="utama" (click)="cetak()" [disabled]="!data()">Cetak</button>
      <button type="button" (click)="unduhPdf()" [disabled]="!data() || mengunduh()">{{ mengunduh() ? 'Membuat PDF…' : 'Unduh PDF' }}</button>
      <button type="button" (click)="kembali()">Kembali</button>
    </div>
    @if (galat()) { <p class="galat">{{ galat() }}</p> }
    @if (data()) { <div class="bungkus"><app-po-dokumen [dokumen]="data()" /></div> }
  `,
})
export class CetakPoComponent {
  readonly poNumber = input.required<string>();
  /** ?unduh=1 → PDF langsung diunduh setelah dokumen tampil (tombol Unduh PDF di daftar PO). */
  readonly unduh = input<string | undefined>();
  private readonly http = inject(HttpClient);
  private readonly state = inject(CloudStateService);
  private readonly dok = viewChild(PoDokumenComponent);
  protected readonly data = signal<DokumenPo | null>(null);
  protected readonly galat = signal('');
  protected readonly mengunduh = signal(false);
  private sudahOtomatis = false;

  constructor() {
    effect(() => {
      const no = this.poNumber();
      firstValueFrom(this.http.get<DokumenPo>(`${this.state.apiBase}/purchasing/pos/${encodeURIComponent(no)}/dokumen`))
        .then((d) => { this.data.set(d); document.title = `${d.po.nomor}${d.draft ? ' (DRAFT)' : ''} · Purchase Order`; })
        .catch((e: HttpErrorResponse) => this.galat.set(e?.error?.message || (e?.status === 403 ? 'Anda tidak punya akses ke dokumen PO.' : 'Dokumen PO gagal dimuat.')));
    });
    // Unduh otomatis sekali setelah dokumen ter-render.
    effect(() => {
      if (this.unduh() === '1' && this.data() && this.dok() && !this.sudahOtomatis) {
        this.sudahOtomatis = true;
        setTimeout(() => this.unduhPdf(), 300);
      }
    });
  }

  protected cetak() { window.print(); }

  protected async unduhPdf() {
    const d = this.data(), el = this.dok()?.elemen();
    if (!d || !el) return;
    this.mengunduh.set(true);
    try { await unduhPdfDariElemen(el, namaFilePo(d)); }
    catch { this.galat.set('PDF gagal dibuat.'); }
    finally { this.mengunduh.set(false); }
  }

  protected kembali() { history.back(); }
}
