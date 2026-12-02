import { Component, effect, inject, input, signal, viewChild } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { unduhPdfDariElemen } from '../../erp/features/purchasing/po-dokumen';
import { InvoiceTagihan, InvoiceTagihanData } from '../../shared/invoice-tagihan';

/**
 * Invoice tagihan pasien A4 (cetak / unduh PDF), memakai komponen dokumen yang SAMA dengan editor kasir.
 * Watermark "BELUM LUNAS" selama belum dibayar. Dibuka di tab yang sama.
 */
@Component({
  selector: 'app-cetak-invoice',
  imports: [InvoiceTagihan],
  styles: [`
    :host { display: block; background: #e5e7eb; min-height: 100vh; }
    .bungkus { padding: 16px 0; }
    .bungkus app-invoice-tagihan { width: 210mm; margin: 0 auto; box-shadow: 0 2px 10px rgba(0,0,0,.12); }
    @page { size: A4; margin: 0; }
    @media print { :host { background: #fff; } .no-print { display: none !important; } .bungkus { padding: 0; } .bungkus app-invoice-tagihan { box-shadow: none; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak</button>
      <button type="button" class="btn btn-outline btn-sm" (click)="unduh()" [disabled]="!data() || mengunduh()">{{ mengunduh() ? 'Membuat PDF…' : 'Unduh PDF' }}</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="kembali()">Kembali</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data()) { <div class="bungkus"><app-invoice-tagihan [data]="data()" /></div> }
  `,
})
export class CetakInvoice {
  readonly konteks = input.required<string>();
  readonly refId = input.required<string>();
  private readonly api = inject(Api);
  private readonly dok = viewChild(InvoiceTagihan);
  protected readonly data = signal<InvoiceTagihanData | null>(null);
  protected readonly galat = signal('');
  protected readonly mengunduh = signal(false);

  constructor() {
    effect(() => {
      this.api.get<InvoiceTagihanData>(`/tagihan/${this.konteks()}/${this.refId()}`)
        .then((d) => { this.data.set(d); document.title = `${d.noTagihan} · Invoice`; })
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Invoice gagal dimuat.'));
    });
  }

  protected cetak() { window.print(); }
  protected async unduh() {
    const d = this.data(), el = this.dok()?.elemen();
    if (!d || !el) return;
    this.mengunduh.set(true);
    try { await unduhPdfDariElemen(el, `${d.noTagihan.replace(/[^A-Za-z0-9._-]/g, '_')}${d.lunas ? '' : '-BELUM-LUNAS'}.pdf`); }
    catch { this.galat.set('PDF gagal dibuat.'); }
    finally { this.mengunduh.set(false); }
  }
  protected kembali() { history.back(); }
}
