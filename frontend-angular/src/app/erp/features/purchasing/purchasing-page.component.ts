import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { CloudStateService } from '../../core/services/cloud-state.service';
import { SlideDrawerComponent } from '../../shared/components/slide-drawer.component';
import { IdrPipe } from '../../shared/pipes/idr.pipe';
import { ReturnFormComponent } from './forms/return-form.component';
import { SupplierFormComponent } from './forms/supplier-form.component';
import { PoDraftLama, PoEditorComponent } from './po-editor.component';

interface SupplierItem {
  id: string;
  name: string;
  npwp: string;
  pbfLicense: string;
  pic: string;
  phone: string;
  email: string;
  paymentTerms: string;
  status: string;
}

interface PrItem {
  id: string;
  date: string;
  requestedBy: string;
  itemCode: string;
  itemName: string;
  qty: number;
  reason: string;
  status: string;
}

interface PoItem {
  poNumber: string;
  orderDate?: string;
  supplierId?: string;
  supplier: string;
  items: string;
  totalRp: number;
  total: string;
  target: string;
  status: string;
  lines?: Array<{ code: string; name: string; qty: number; priceRp: number }>;
  prId?: string | null;
  shippingMethod?: string | null;
  paymentTerms?: string | null;
  ppnPersen?: number;
  discountRp?: number;
  shippingCostRp?: number;
  createdByName?: string | null;
}

interface GrnItem {
  grnNo: string;
  poNumber: string;
  supplier: string;
  invoiceNo: string;
  receivedDate: string;
  dueDate: string;
  totalRp: number;
  status: string;
}

interface ReturnItem {
  id: string;
  date: string;
  supplier: string;
  grnNo: string;
  itemName: string;
  batchNo: string;
  qty: number;
  reason: string;
  resolution: string;
  status: string;
}

@Component({
  selector: 'app-purchasing-page',
  standalone: true,
  imports: [CommonModule, FormsModule, SlideDrawerComponent, IdrPipe, PoEditorComponent, ReturnFormComponent, SupplierFormComponent],
  template: `
    @if (sub === 'permintaan-pembelian') {
      @if (prProses; as pp) {
        <!-- Purchasing memproses PR dari Gudang: pilih supplier & harga → PO menunggu approval Keuangan -->
        <div class="panel inline-form-panel">
          <h2>Proses {{ pp.pr.id }} menjadi PO · {{ pp.pr.itemName }} <span class="sp"></span><button class="ib e-btn-sm" type="button" (click)="prProses = null">Tutup</button></h2>
          <div class="form">
            <label>Supplier
              <select [(ngModel)]="pp.supplierId">
                @for (s of suppliers; track s.id) { <option [value]="s.id">{{ s.name }}</option> }
              </select>
            </label>
            <label>Jumlah <input type="number" min="1" [(ngModel)]="pp.qty" /></label>
            <label>Harga satuan (Rp, sebelum PPN) <input type="number" min="1" [(ngModel)]="pp.priceRp" /></label>
            <label>Total + PPN {{ ppnPersen }}% <input [value]="(pp.qty * pp.priceRp * (1 + ppnPersen / 100)) | idr" disabled /></label>
          </div>
          <div class="inline-form-actions">
            <button class="ib" type="button" (click)="prProses = null">Batal</button>
            <button class="e-btn" type="button" (click)="simpanProsesPr()">Buat PO (menunggu approval Keuangan)</button>
          </div>
        </div>
      }
      <div class="panel">
        <h2>
          PR dari Gudang (Purchase Requisition)
          <span class="sp"></span>
          <small style="font-weight: 400">PR dibuat Gudang (Inventory). Purchasing memilih supplier & harga lalu membuat PO.</small>
        </h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. PR</th><th>Tanggal</th><th>Pemohon</th><th>Kode KFA</th><th>Nama Item</th><th class="num">Qty</th><th>Alasan</th><th>Status</th><th>Aksi</th></tr></thead>
            <tbody>
              @for (pr of prs; track pr.id) {
                <tr>
                  <td><code>{{ pr.id }}</code></td>
                  <td>{{ pr.date }}</td>
                  <td>{{ pr.requestedBy }}</td>
                  <td><code>{{ pr.itemCode }}</code></td>
                  <td><b>{{ pr.itemName }}</b></td>
                  <td class="num">{{ pr.qty }}</td>
                  <td class="wrap-cell">{{ pr.reason }}</td>
                  <td><span class="pill" [ngClass]="pr.status === 'Sudah Jadi PO' ? 'ok' : pr.status.startsWith('Ditolak') ? 'bad' : 'warn'">{{ pr.status }}</span>
                    @if ($any(pr).poNumber) { <br><small>{{ $any(pr).poNumber }} · {{ $any(pr).poStatus }}</small> }</td>
                  <td>
                    @if (pr.status === 'Menunggu Proses Purchasing') {
                      <button class="e-btn e-btn-sm" type="button" (click)="prosesPr(pr)">Proses jadi PO</button>
                      <button class="ib e-btn-sm danger" type="button" (click)="tolakPr(pr)">Tolak</button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'purchase-order') {
      @if (editorPo) {
        <!-- Editor bergaya dokumen: komponen yang sama dengan hasil cetak/PDF -->
        <app-po-editor [poLama]="editorPo === 'baru' ? null : editorPo" (tersimpan)="poTersimpan()" (batal)="editorPo = null" />
      }
      <div class="panel">
        <h2>
          Daftar Purchase Order (PO) ke PBF & Supplier
          <span class="sp"></span>
          <button class="e-btn e-btn-sm" type="button" (click)="editorPo = 'baru'">+ Buat PO Baru</button>
        </h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. PO</th><th>Tanggal</th><th>Supplier</th><th>Item</th><th>Tujuan</th><th class="num">Total (Inc. PPN)</th><th>Status</th><th>Aksi</th></tr></thead>
            <tbody>
              @for (po of pos; track po.poNumber) {
                <tr>
                  <td><b>{{ po.poNumber }}</b></td>
                  <td>{{ po.orderDate || '-' }}</td>
                  <td>{{ po.supplier }}</td>
                  <td class="wrap-cell">{{ po.items }}</td>
                  <td>{{ po.target }}</td>
                  <td class="num"><b>{{ po.totalRp | idr }}</b></td>
                  <td><span class="pill" [ngClass]="po.status.includes('Diterima') ? 'ok' : po.status.startsWith('Menunggu') ? 'warn' : po.status === 'Ditolak' ? 'bad' : 'info'">{{ po.status }}</span></td>
                  <td>
                    <!-- Approval PO dilakukan Keuangan (dan Owner di atas batas), bukan Purchasing. -->
                    @if (po.status === 'Disetujui') {
                      <button class="e-btn e-btn-sm" type="button" (click)="kirimPo(po)">Kirim ke supplier</button>
                    }
                    @if (po.status === 'Draft') { <button class="e-btn e-btn-sm" type="button" (click)="editorPo = $any(po); detailPo = null">Edit draft</button> }
                    <button class="ib e-btn-sm" type="button" (click)="detailPo = po">Detail</button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'penerimaan-barang') {
      <p class="hint-text" style="margin: 0 0 10px">Barang diterima oleh <b>Gudang</b> (menu Inventory → Penerimaan Barang). Purchasing hanya melihat riwayatnya.</p>
      <div class="panel">
        <h2>Riwayat Goods Receipt Note (GRN)</h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. GRN</th><th>No. PO</th><th>Supplier</th><th>No. Faktur</th><th>Tgl Terima</th><th>Jatuh Tempo</th><th class="num">Total Faktur</th><th>Status</th></tr></thead>
            <tbody>
              @for (g of grns; track g.grnNo) {
                <tr>
                  <td><code>{{ g.grnNo }}</code></td>
                  <td><code>{{ g.poNumber }}</code></td>
                  <td><b>{{ g.supplier }}</b></td>
                  <td>{{ g.invoiceNo }}</td>
                  <td>{{ g.receivedDate }}</td>
                  <td>{{ g.dueDate }}</td>
                  <td class="num"><b>{{ g.totalRp | idr }}</b></td>
                  <td><span class="pill ok">{{ g.status }}</span></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'retur-pembelian') {
      @if (showReturnDrawer) {
        <app-return-form [model]="retForm" (submitted)="createReturn()" (cancelled)="showReturnDrawer = false" />
      }
      <div class="panel">
        <h2>
          Retur Pembelian ke Supplier
          <span class="sp"></span>
          <button class="e-btn e-btn-sm" type="button" (click)="showReturnDrawer = true">+ Buat Retur</button>
        </h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. Retur</th><th>Tanggal</th><th>Supplier</th><th>Barang</th><th>Batch</th><th class="num">Qty</th><th>Alasan</th><th>Penyelesaian</th><th>Status</th></tr></thead>
            <tbody>
              @for (r of returns; track r.id) {
                <tr>
                  <td><code>{{ r.id }}</code></td>
                  <td>{{ r.date }}</td>
                  <td>{{ r.supplier }}</td>
                  <td><b>{{ r.itemName }}</b></td>
                  <td><code>{{ r.batchNo }}</code></td>
                  <td class="num">{{ r.qty }}</td>
                  <td class="wrap-cell">{{ r.reason }}</td>
                  <td>{{ r.resolution }}</td>
                  <td><span class="pill info">{{ r.status }}</span></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'master-supplier') {
      @if (showSupplierDrawer) {
        <app-supplier-form [model]="supForm" (submitted)="createSupplier()" (cancelled)="showSupplierDrawer = false" />
      }
      <div class="panel">
        <h2>
          Direktori Master Supplier & PBF Farmasi
          <span class="sp"></span>
          <button class="e-btn e-btn-sm" type="button" (click)="showSupplierDrawer = true">+ Tambah Supplier</button>
        </h2>
        <div class="tw">
          <table>
            <thead><tr><th>ID</th><th>Nama PT / Supplier</th><th>No. Izin PBF</th><th>NPWP</th><th>PIC & Kontak</th><th>Termin</th><th>Status</th></tr></thead>
            <tbody>
              @for (s of suppliers; track s.id) {
                <tr>
                  <td><code>{{ s.id }}</code></td>
                  <td><b>{{ s.name }}</b></td>
                  <td><code>{{ s.pbfLicense }}</code></td>
                  <td>{{ s.npwp }}</td>
                  <td>{{ s.pic }} · {{ s.phone }}</td>
                  <td><span class="pill info">{{ s.paymentTerms }}</span></td>
                  <td><span class="pill ok">{{ s.status }}</span></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>
    }

    <app-slide-drawer [open]="!!detailPo" [title]="'Detail ' + (detailPo?.poNumber || '')" [subtitle]="detailPo?.supplier || ''" (closed)="detailPo = null">
      @if (detailPo; as po) {
        <div class="row"><span>Tujuan</span><b>{{ po.target }}</b></div>
        <div class="row"><span>Status</span><span class="pill info">{{ po.status }}</span></div>
        <div class="row"><span>Total (+PPN)</span><b>{{ po.totalRp | idr }}</b></div>
        <!-- Dokumen PO A4: PO yang belum disetujui tercetak dengan watermark DRAFT -->
        <div class="row" style="gap:8px; justify-content:flex-start">
          <button class="e-btn e-btn-sm" type="button" (click)="cetakPo(po)">Cetak</button>
          <button class="ib e-btn-sm" type="button" (click)="unduhPdf(po)">Unduh PDF</button>
          @if (po.status === 'Draft') { <button class="ib e-btn-sm" type="button" (click)="editorPo = $any(po); detailPo = null">Edit draft</button> }
          @if (!['Disetujui', 'Dikirim ke Supplier', 'Diterima Sebagian', 'Diterima Lengkap'].includes(po.status)) { <small class="hint-text">Belum disetujui: dokumen bertanda DRAFT.</small> }
        </div>
        <div class="tw" style="margin-top:12px">
          <table>
            <thead><tr><th>Kode</th><th>Item</th><th class="num">Qty</th><th class="num">Harga</th></tr></thead>
            <tbody>
              @for (l of po.lines || []; track l.code) {
                <tr><td><code>{{ l.code }}</code></td><td>{{ l.name }}</td><td class="num">{{ l.qty }}</td><td class="num">{{ l.priceRp | idr }}</td></tr>
              }
            </tbody>
          </table>
        </div>
      }
    </app-slide-drawer>
  `
})
export class PurchasingPageComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  readonly state = inject(CloudStateService);
  /** Editor dokumen PO: 'baru' atau draft yang dibuka kembali. */
  editorPo: 'baru' | PoDraftLama | null = null;
  private subRoute?: Subscription;

  sub = 'permintaan-pembelian';
  prs: PrItem[] = [];
  pos: PoItem[] = [];
  grns: GrnItem[] = [];
  returns: ReturnItem[] = [];
  suppliers: SupplierItem[] = [];

  showPrDrawer = false;
  prForm = { itemCode: 'KFA-93005', qty: 500, reason: 'Penambahan buffer stok Gudang Pusat' };

  detailPo: PoItem | null = null;

  grnForm = { poNumber: '', invoiceNo: '', dueDate: '2026-12-27' };

  showReturnDrawer = false;
  retForm = { supplier: 'PT Kimia Farma Trading', itemCode: 'KFA-93001', itemName: 'Amoxicillin 500mg Kaplet', batchNo: 'AMX-2601A', qty: 20, reason: 'Kemasan rusak' };

  showSupplierDrawer = false;
  supForm = { name: '', pbfLicense: '', npwp: '', pic: '', phone: '', email: '', address: '', paymentTerms: 'TOP 30' };
  /** Tarif PPN (%) dari Pengaturan Sistem, untuk perkiraan total di form PO. */
  ppnPersen = 0;

  get receivablePos(): PoItem[] {
    return this.pos.filter((p) => p.status === 'Disetujui' || p.status === 'Dikirim');
  }

  ngOnInit(): void {
    this.subRoute = this.route.paramMap.subscribe((p) => {
      this.sub = p.get('sub') || 'permintaan-pembelian';
      this.loadAll();
    });
  }

  ngOnDestroy(): void {
    this.subRoute?.unsubscribe();
  }

  private loadAll(): void {
    this.http.get<{ ppnPersen: number }>(`${this.state.apiBase}/purchasing/ppn`).subscribe({ next: (r) => (this.ppnPersen = Number(r?.ppnPersen) || 0) });
    this.http.get<SupplierItem[]>(`${this.state.apiBase}/purchasing/suppliers`).subscribe({ next: (l) => (this.suppliers = l || []) });
    this.http.get<PrItem[]>(`${this.state.apiBase}/purchasing/prs`).subscribe({ next: (l) => (this.prs = l || []) });
    this.http.get<PoItem[]>(`${this.state.apiBase}/purchasing/pos`).subscribe({
      next: (l) => {
        this.pos = l || [];
        if (this.receivablePos.length > 0 && !this.grnForm.poNumber) {
          this.grnForm.poNumber = this.receivablePos[0].poNumber;
        }
      }
    });
    this.http.get<GrnItem[]>(`${this.state.apiBase}/purchasing/receipts`).subscribe({ next: (l) => (this.grns = l || []) });
    this.http.get<ReturnItem[]>(`${this.state.apiBase}/purchasing/returns`).subscribe({ next: (l) => (this.returns = l || []) });
    // Harga beli acuan (HNA) dari master obat, untuk usulan harga saat memproses PR.
    this.http.get<any[]>(`${this.state.apiBase}/inventory`).subscribe({ next: (l) => ((this as any).kfa = l || []) });
  }

  createPr(): void {
    this.http.post<PrItem>(`${this.state.apiBase}/purchasing/prs`, this.prForm).subscribe({
      next: (created) => {
        this.prs = [created, ...this.prs];
        this.showPrDrawer = false;
        this.state.showToast(`PR ${created.id} dibuat`);
      }
    });
  }

  convertPrToPo(pr: PrItem): void {
    this.http.post<PoItem>(`${this.state.apiBase}/purchasing/prs/${pr.id}/convert-po`, {}).subscribe({
      next: (po) => {
        pr.status = 'Sudah Jadi PO';
        this.pos = [po, ...this.pos];
        this.state.showToast(`PR ${pr.id} dikonversi menjadi ${po.poNumber}`);
      }
    });
  }

  prProses: { pr: PrItem; supplierId: string; qty: number; priceRp: number } | null = null;

  prosesPr(pr: PrItem): void {
    const kfa = (this as any).kfa?.find((k: any) => k.code === pr.itemCode);
    this.prProses = { pr, supplierId: this.suppliers[0]?.id || '', qty: pr.qty, priceRp: Number(kfa?.hnaPrice || kfa?.price || 0) || 1000 };
  }

  simpanProsesPr(): void {
    const pp = this.prProses;
    if (!pp) return;
    this.http.post<PoItem>(`${this.state.apiBase}/purchasing/prs/${pp.pr.id}/convert-po`, { supplierId: pp.supplierId, qty: pp.qty, priceRp: pp.priceRp }).subscribe({
      next: (po) => {
        pp.pr.status = 'Sudah Jadi PO';
        this.pos = [po, ...this.pos];
        this.prProses = null;
        this.state.showToast(`${po.poNumber} dibuat, menunggu approval Keuangan`);
      },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal membuat PO')
    });
  }

  tolakPr(pr: PrItem): void {
    const alasan = prompt(`Alasan menolak ${pr.id}?`);
    if (!alasan) return;
    this.http.post<PrItem>(`${this.state.apiBase}/purchasing/prs/${pr.id}/reject`, { reason: alasan }).subscribe({
      next: (u) => { pr.status = u.status; this.state.showToast(`${pr.id} ditolak`); },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal menolak PR')
    });
  }

  /** Halaman cetak A4 PO (tab yang sama). */
  cetakPo(po: PoItem): void {
    this.router.navigate(['/cetak/purchase-order', po.poNumber]);
  }

  /** Unduh PDF: halaman cetak (komponen dokumen yang sama) langsung membuat PDF-nya. */
  unduhPdf(po: PoItem): void {
    this.router.navigate(['/cetak/purchase-order', po.poNumber], { queryParams: { unduh: 1 } });
  }

  /** Draft disimpan / PO diajukan dari editor: tutup editor dan muat ulang daftar. */
  poTersimpan(): void {
    this.editorPo = null;
    this.loadAll();
  }

  kirimPo(po: PoItem): void {
    this.http.post<PoItem>(`${this.state.apiBase}/purchasing/pos/${po.poNumber}/send`, {}).subscribe({
      next: (u) => { po.status = u.status; this.state.showToast(`${po.poNumber} dikirim ke ${po.supplier}`); },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal mengirim PO')
    });
  }

  approvePo(po: PoItem, status: string): void {
    this.http.post<PoItem>(`${this.state.apiBase}/purchasing/pos/${po.poNumber}/approve`, { status }).subscribe({
      next: (updated) => {
        po.status = updated.status;
        this.state.showToast(`PO ${po.poNumber} disetujui & dikirim ke supplier`);
      }
    });
  }

  submitGrn(): void {
    this.http.post<GrnItem>(`${this.state.apiBase}/purchasing/receipts`, this.grnForm).subscribe({
      next: (grn) => {
        this.grns = [grn, ...this.grns];
        this.state.showToast(`GRN ${grn.grnNo} berhasil! Stok batch & Hutang Supplier otomatis tercatat.`);
        this.loadAll();
      }
    });
  }

  createReturn(): void {
    this.http.post<ReturnItem>(`${this.state.apiBase}/purchasing/returns`, this.retForm).subscribe({
      next: (created) => {
        this.returns = [created, ...this.returns];
        this.showReturnDrawer = false;
        this.state.showToast(`Retur ${created.id} dibuat & stok batch dikurangi`);
      }
    });
  }

  createSupplier(): void {
    this.http.post<SupplierItem>(`${this.state.apiBase}/purchasing/suppliers`, this.supForm).subscribe({
      next: (created) => {
        this.suppliers = [created, ...this.suppliers];
        this.showSupplierDrawer = false;
        this.state.showToast(`Supplier ${created.name} ditambahkan`);
      }
    });
  }
}
