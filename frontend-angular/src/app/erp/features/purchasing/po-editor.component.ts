import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { CloudStateService } from '../../core/services/cloud-state.service';
import { PoDokumenComponent } from './po-dokumen.component';
import { FormPo, ReferensiPo } from './po-dokumen';

/** PO yang dibuka kembali (berstatus Draft) untuk diedit. */
export interface PoDraftLama {
  poNumber: string; status: string; orderDate?: string; prId?: string | null; shippingMethod?: string | null; paymentTerms?: string | null;
  supplierId?: string; target: string; ppnPersen?: number; discountRp?: number; shippingCostRp?: number; createdByName?: string | null;
  lines?: { code: string; name: string; qty: number; priceRp: number }[];
}

const hariIni = () => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};

/**
 * Editor "Buat Purchase Order" bergaya dokumen: isian diedit langsung di dokumen A4 yang sama dengan hasil cetak.
 * Simpan Draft = status Draft; Ajukan Approval = Menunggu Approval Keuangan (alur lama). Total dihitung ulang server.
 */
@Component({
  selector: 'app-po-editor',
  imports: [PoDokumenComponent],
  styles: [`
    .bingkai { background: #e5e7eb; padding: 16px; border-radius: 10px; overflow-x: auto; }
    .bingkai app-po-dokumen { box-shadow: 0 2px 10px rgba(0,0,0,.12); width: 210mm; margin: 0 auto; }
    .aksi { display: flex; flex-wrap: wrap; gap: 8px; justify-content: flex-end; align-items: center; margin: 0 0 12px; }
    .galat { color: #b91c1c; font-weight: 600; margin-right: auto; }
  `],
  template: `
    <div class="panel inline-form-panel">
      <h2>{{ poLama() ? 'Edit Draft ' + poLama()!.poNumber : 'Buat Purchase Order' }} <span class="sp"></span>
        <small style="font-weight:400">Isi langsung di dokumen. Yang tampil di sini = yang dicetak.</small></h2>
      <div class="aksi">
        @if (galat()) { <span class="galat" role="alert">{{ galat() }}</span> }
        <button class="ib" type="button" [disabled]="proses()" (click)="batal.emit()">Batal</button>
        <button class="ib" type="button" [disabled]="proses() || !form()" (click)="simpan(false)">Simpan Draft</button>
        <button class="e-btn" type="button" [disabled]="proses() || !form()" (click)="simpan(true)">Ajukan Approval</button>
      </div>
      <div class="bingkai">
        @if (form() && ref()) { <app-po-dokumen [form]="form()" [ref]="ref()" (berubah)="galat.set('')" /> }
        @else { <p style="text-align:center;padding:24px">{{ galat() || 'Memuat…' }}</p> }
      </div>
    </div>
  `,
})
export class PoEditorComponent implements OnInit {
  /** Draft yang dibuka kembali; kosong = PO baru. */
  readonly poLama = input<PoDraftLama | null>(null);
  readonly tersimpan = output<{ poNumber: string; status: string }>();
  readonly batal = output<void>();

  private readonly http = inject(HttpClient);
  private readonly state = inject(CloudStateService);
  protected readonly ref = signal<ReferensiPo | null>(null);
  protected readonly form = signal<FormPo | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  async ngOnInit() {
    try {
      const ref = await firstValueFrom(this.http.get<ReferensiPo>(`${this.state.apiBase}/purchasing/po-referensi`));
      const p = this.poLama();
      const katalog = (code: string) => ref.katalog.find((k) => k.code === code);
      this.ref.set(ref);
      this.form.set({
        poNumber: p?.poNumber ?? null,
        status: p?.status ?? 'Draft',
        orderDate: p?.orderDate || hariIni(),
        prId: p?.prId || '',
        shippingMethod: p?.shippingMethod || '',
        paymentTerms: p?.paymentTerms || ref.suppliers.find((s) => s.id === p?.supplierId)?.syaratPembayaran || '',
        supplierId: p?.supplierId || '',
        target: p?.target || 'Gudang Pusat',
        ppnPersen: p?.ppnPersen ?? ref.ppnPersen,
        discountRp: p?.discountRp || 0,
        shippingCostRp: p?.shippingCostRp || 0,
        lines: p?.lines?.length
          ? p.lines.map((l) => ({ code: l.code, cari: `${l.code} — ${katalog(l.code)?.nama || l.name}`, qty: l.qty, priceRp: l.priceRp }))
          : [{ code: '', cari: '', qty: 1, priceRp: 0 }],
        createdByName: p?.createdByName || this.state.currentUser()?.name || null,
      });
    } catch (e: any) {
      this.galat.set(e?.error?.message || 'Data referensi PO gagal dimuat.');
    }
  }

  /** Validasi ringan di layar (server memvalidasi ulang semuanya dan menghitung ulang total). */
  private periksa(f: FormPo): string {
    if (!f.supplierId) return 'Pilih supplier / PBF.';
    if (!f.target) return 'Pilih tujuan pengiriman.';
    const isi = f.lines.filter((l) => l.code || l.cari.trim());
    if (!isi.length) return 'Isi minimal satu item.';
    const kode = new Set<string>();
    for (const [i, l] of isi.entries()) {
      if (!l.code) return `Baris ${i + 1}: pilih obat/alkes dari daftar master obat.`;
      if (kode.has(l.code)) return `Item ${l.code} dobel di PO ini.`;
      kode.add(l.code);
      if (!(Number(l.qty) > 0) || !Number.isInteger(Number(l.qty))) return `Baris ${i + 1}: jumlah harus bilangan bulat lebih dari 0.`;
      if (!(Number(l.priceRp) > 0)) return `Baris ${i + 1}: harga satuan harus lebih dari 0.`;
    }
    if (Number(f.ppnPersen) < 0 || Number(f.ppnPersen) > 100) return 'Tarif PPN harus 0 sampai 100 (%).';
    return '';
  }

  protected async simpan(ajukan: boolean) {
    const f = this.form();
    if (!f) return;
    const salah = this.periksa(f);
    if (salah) { this.galat.set(salah); return; }
    const body = {
      ajukan, supplierId: f.supplierId, target: f.target, orderDate: f.orderDate, prId: f.prId || null,
      shippingMethod: f.shippingMethod, paymentTerms: f.paymentTerms, ppnPersen: Number(f.ppnPersen),
      discountRp: Number(f.discountRp) || 0, shippingCostRp: Number(f.shippingCostRp) || 0,
      lines: f.lines.filter((l) => l.code).map((l) => ({ code: l.code, qty: Number(l.qty), priceRp: Number(l.priceRp) })),
    };
    this.proses.set(true);
    this.galat.set('');
    try {
      const url = `${this.state.apiBase}/purchasing/pos`;
      const po = await firstValueFrom(f.poNumber
        ? this.http.put<{ poNumber: string; status: string }>(`${url}/${encodeURIComponent(f.poNumber)}`, body)
        : this.http.post<{ poNumber: string; status: string }>(url, body));
      this.state.showToast(ajukan ? `${po.poNumber} diajukan, menunggu approval Keuangan` : `Draft ${po.poNumber} disimpan`);
      this.tersimpan.emit(po);
    } catch (e: any) {
      this.galat.set(e?.error?.message || 'PO gagal disimpan.');
    } finally {
      this.proses.set(false);
    }
  }
}
