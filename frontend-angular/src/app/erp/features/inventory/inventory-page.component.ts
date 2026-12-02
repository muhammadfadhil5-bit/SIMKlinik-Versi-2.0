import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { CloudStateService } from '../../core/services/cloud-state.service';
import { TablePagerComponent } from '../../shared/components/table-pager.component';
import { filterRows, paginateRows } from '../../shared/utils/table-filter';
import { IdrPipe } from '../../shared/pipes/idr.pipe';
import { KfaFormComponent } from './forms/kfa-form.component';
import { MutationFormComponent } from './forms/mutation-form.component';
import { OpnameFormComponent } from './forms/opname-form.component';

interface InventoryKfaItem {
  code: string;
  name: string;
  category: string;
  dosageForm?: string;
  centralStock: number;
  minStock?: number;
  unit: string;
  price: string;
  hnaPrice?: number;
  hetPrice?: number;
  expiredDate: string;
  isNarcotic?: boolean;
  status?: string;
}

interface ConsolidatedItem extends InventoryKfaItem {
  byLocation: Record<string, number>;
  totalStock: number;
  valuationRp: number;
  isLowStock: boolean;
}

interface BatchItem {
  id: string;
  code: string;
  name: string;
  location: string;
  batchNo: string;
  expiredDate: string;
  qty: number;
  rack: string;
  status: string;
}

interface StockRequestItem {
  reqId: string;
  date: string;
  outletId: string;
  outletName: string;
  itemCode: string;
  itemName: string;
  qty: number;
  status: string;
}

interface MutationItem {
  id: string;
  date: string;
  fromLocation: string;
  toLocation: string;
  itemCode: string;
  itemName: string;
  batchNo: string;
  qty: number;
  status: string;
}

interface OpnameItem {
  id: string;
  date: string;
  location: string;
  code: string;
  name: string;
  systemQty: number;
  physicalQty: number;
  difference: number;
  reason: string;
  status: string;
}

@Component({
  selector: 'app-inventory-page',
  standalone: true,
  imports: [CommonModule, FormsModule, TablePagerComponent, IdrPipe, KfaFormComponent, MutationFormComponent, OpnameFormComponent],
  template: `
    @if (sub === 'master-barang-kfa') {
      @if (showKfaDrawer) {
        <app-kfa-form [model]="kfaForm" [editing]="!!editingKfaCode" (submitted)="saveKfa()" (cancelled)="showKfaDrawer = false" />
      }
      <div class="panel">
        <h2>
          Master Barang Standar KFA Kemenkes (Auto-Sync ke Cabang)
          <span class="sp"></span>
          <input class="e-input" [(ngModel)]="kfaSearch" placeholder="Cari kode KFA / nama obat..." />
          <button class="e-btn" type="button" (click)="openKfaDrawer()">+ Tambah Barang KFA</button>
        </h2>
        <div class="tw">
          <table>
            <thead>
              <tr>
                <th>Kode KFA</th>
                <th>Nama Obat / Alkes</th>
                <th>Kategori & Sediaan</th>
                <th class="num">Stok Pusat</th>
                <th class="num">Min. Stok</th>
                <th class="num">HNA</th>
                <th class="num">HET</th>
                <th>Narkotika</th>
                <th>Aksi</th>
              </tr>
            </thead>
            <tbody>
              @for (item of pagedKfa; track item.code) {
                <tr>
                  <td><code>{{ item.code }}</code></td>
                  <td><b>{{ item.name }}</b></td>
                  <td>{{ item.category }} · {{ item.dosageForm || item.unit }}</td>
                  <td class="num"><b>{{ item.centralStock }}</b> {{ item.unit }}</td>
                  <td class="num">{{ item.minStock || 200 }}</td>
                  <td class="num">{{ (item.hnaPrice || 0) | idr }}</td>
                  <td class="num">{{ (item.hetPrice || 0) | idr }}</td>
                  <td><span class="pill" [ngClass]="item.isNarcotic ? 'bad' : 'info'">{{ item.isNarcotic ? 'Narkotika' : 'Reguler' }}</span></td>
                  <td><button class="ib e-btn-sm" type="button" (click)="openKfaDrawer(item)">Edit</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <app-table-pager [total]="filteredKfa.length" [(page)]="kfaPage" [(pageSize)]="pageSize" />
      </div>

    } @else if (sub === 'stok-konsolidasi') {
      <div class="e-stats">
        <div class="e-stat"><span>Total SKU KFA</span><b>{{ consolidatedItems.length }}</b></div>
        <div class="e-stat"><span>Total Valuasi Stok Grup</span><b>{{ totalStockValuation | idr }}</b></div>
        <div class="e-stat"><span>SKU Di Bawah Minimum</span><b>{{ lowStockCount }}</b></div>
      </div>

      <div class="panel">
        <h2>Matriks Stok Konsolidasi Real-Time (Pusat + Semua Cabang)</h2>
        <div class="tw">
          <table>
            <thead>
              <tr>
                <th>Kode KFA</th>
                <th>Nama Barang</th>
                @for (loc of consolidatedLocations; track loc) {
                  <th class="num">{{ loc }}</th>
                }
                <th class="num">Total Grup</th>
                <th class="num">Valuasi</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @for (c of consolidatedItems; track c.code) {
                <tr>
                  <td><code>{{ c.code }}</code></td>
                  <td><b>{{ c.name }}</b></td>
                  @for (loc of consolidatedLocations; track loc) {
                    <td class="num">{{ c.byLocation[loc] || 0 }}</td>
                  }
                  <td class="num"><b>{{ c.totalStock }}</b></td>
                  <td class="num">{{ c.valuationRp | idr }}</td>
                  <td>
                    @if (c.isLowStock) {
                      <span class="pill bad">Stok Kritis</span>
                    } @else {
                      <span class="pill ok">Aman</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'mutasi-antar-outlet') {
      @if (showMutationDrawer) {
        <app-mutation-form [model]="mutForm" [outlets]="state.outlets()" [kfaItems]="kfaItems" (submitted)="createMutation()" (cancelled)="showMutationDrawer = false" />
      }
      <div class="e-tabs">
        <button class="e-tab" type="button" [class.on]="mutTab === 'requests'" (click)="mutTab = 'requests'">Permintaan Stok Cabang ({{ stockRequests.length }})</button>
        <button class="e-tab" type="button" [class.on]="mutTab === 'mutations'" (click)="mutTab = 'mutations'">Riwayat Mutasi Antar Outlet</button>
        <button class="e-tab" type="button" [class.on]="mutTab === 'transfers'" (click)="mutTab = 'transfers'; muatTransfer()">Dokumen Transfer ke Cabang ({{ menungguKonfirmasi }} menunggu)</button>
      </div>

      @if (mutTab === 'transfers') {
        @if (trfForm) {
          <!-- Dokumen transfer: obat + batch + kedaluwarsa + jumlah. Cabang menerima notifikasi realtime lalu mengonfirmasi jumlah diterima. -->
          <div class="panel inline-form-panel">
            <h2>Dokumen Transfer Stok ke Cabang <span class="sp"></span><button class="ib e-btn-sm" type="button" (click)="trfForm = null">Tutup</button></h2>
            <div class="form">
              <label>Cabang tujuan
                <select [(ngModel)]="trfForm.outletId">
                  @for (o of state.outlets(); track o.outletId) { <option [value]="o.outletId">{{ o.name }}</option> }
                </select>
              </label>
              <label style="grid-column: span 2">Catatan <input [(ngModel)]="trfForm.note" maxlength="300" /></label>
            </div>
            <div class="tw" style="padding: 0 18px">
              <table>
                <thead><tr><th>Obat (KFA)</th><th>No. Batch</th><th>Kedaluwarsa</th><th class="num">Jumlah</th><th></th></tr></thead>
                <tbody>
                  @for (it of trfForm.items; track $index) {
                    <tr>
                      <td><select [(ngModel)]="it.itemCode" (ngModelChange)="isiBatch(it)">
                        @for (k of kfaItems; track k.code) { <option [value]="k.code">{{ k.code }} · {{ k.name }}</option> }
                      </select></td>
                      <td><input [(ngModel)]="it.batchNo" maxlength="50" /></td>
                      <td><input type="date" [(ngModel)]="it.expiredDate" /></td>
                      <td class="num"><input type="number" min="1" [(ngModel)]="it.qty" style="width: 90px" /></td>
                      <td><button class="ib e-btn-sm danger" type="button" (click)="trfForm.items.splice($index, 1)">Hapus</button></td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <div class="inline-form-actions">
              <button class="ib" type="button" (click)="tambahBarisTransfer()">+ Tambah obat</button>
              <button class="e-btn" type="button" (click)="kirimTransfer()">Kirim ke cabang</button>
            </div>
          </div>
        }
        <div class="panel">
          <h2>
            Dokumen Transfer Pusat → Cabang
            <span class="sp"></span>
            <button class="e-btn e-btn-sm" type="button" (click)="bukaTransfer()">+ Buat Dokumen Transfer</button>
          </h2>
          <div class="tw">
            <table>
              <thead><tr><th>No.</th><th>Dikirim</th><th>Cabang</th><th>Obat · batch · kirim → diterima</th><th>Status</th><th>Konfirmasi cabang</th><th>Aksi</th></tr></thead>
              <tbody>
                @for (t of transfers; track t.id) {
                  <tr>
                    <td><code>{{ t.number }}</code></td>
                    <td>{{ t.createdAt }}<br><small>{{ t.createdBy }}</small></td>
                    <td><b>{{ t.outletName }}</b></td>
                    <td class="wrap-cell">
                      @for (it of t.items; track $index) {
                        <div>{{ it.itemName }} · <code>{{ it.batchNo }}</code> (exp {{ it.expiredDate }}) · {{ it.qty }}@if (diterima(t, it); as r) { → <b [style.color]="r.qtyReceived !== it.qty ? '#b3261e' : ''">{{ r.qtyReceived }}</b>@if (r.note) { <small>({{ r.note }})</small> } }</div>
                      }
                    </td>
                    <td><span class="pill" [ngClass]="t.status === 'Diterima' ? 'ok' : t.status === 'Dikirim' ? 'warn' : 'bad'">{{ t.status }}</span></td>
                    <td>@if (t.receivedAt) { {{ t.receivedAt }}<br><small>{{ t.receivedBy }}@if (t.receiveNote) { · {{ t.receiveNote }} }</small> } @else { - }</td>
                    <td>@if (t.status === 'Dikirim') { <button class="ib e-btn-sm danger" type="button" (click)="batalTransfer(t)">Batalkan</button> }</td>
                  </tr>
                } @empty { <tr><td colspan="7">Belum ada dokumen transfer.</td></tr> }
              </tbody>
            </table>
          </div>
        </div>
      } @else if (mutTab === 'requests') {
        <div class="panel">
          <h2>Permintaan Distribusi Cabang → Gudang Pusat (Auto-FEFO)</h2>
          <div class="tw">
            <table>
              <thead><tr><th>No. Request</th><th>Tanggal</th><th>Cabang Pemohon</th><th>Kode KFA</th><th>Nama Barang</th><th class="num">Qty</th><th class="num">Stok Gudang</th><th>Status</th><th>Aksi Pusat</th></tr></thead>
              <tbody>
                @for (req of stockRequests; track req.reqId) {
                  <tr>
                    <td><code>{{ req.reqId }}</code></td>
                    <td>{{ req.date }}</td>
                    <td><b>{{ req.outletName }}</b></td>
                    <td><code>{{ req.itemCode }}</code></td>
                    <td>{{ req.itemName }}</td>
                    <td class="num"><b>{{ req.qty }}</b>@if ($any(req).note) { <br><small>{{ $any(req).note }}</small> }</td>
                    <td class="num" [style.color]="($any(req).stokGudang ?? 0) < req.qty ? '#b3261e' : ''">{{ $any(req).stokGudang ?? '-' }}</td>
                    <td><span class="pill" [ngClass]="req.status === 'Dikirim ke Cabang' || req.status.startsWith('Diterima') ? 'ok' : req.status === 'Ditolak' ? 'bad' : 'warn'">{{ req.status }}</span>
                      @if ($any(req).prId) { <br><small>{{ $any(req).prId }}</small> }</td>
                    <td>
                      @if (req.status === 'Menunggu Approval Pusat' || req.status === 'Menunggu Pembelian') {
                        @if (($any(req).stokGudang ?? 0) >= req.qty) {
                          <button class="e-btn e-btn-sm" type="button" (click)="approveRequest(req)">Setujui & Kirim FEFO</button>
                        } @else if (req.status === 'Menunggu Approval Pusat') {
                          <button class="e-btn e-btn-sm" type="button" title="Stok gudang tidak cukup: masuk alur pembelian" (click)="buatPrDariPermintaan(req)">Buat PR</button>
                        }
                        <button class="ib e-btn-sm danger" type="button" (click)="tolakPermintaan(req)">Tolak</button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      } @else {
        <div class="panel">
          <h2>
            Mutasi Stok Antar Lokasi (Pusat ↔ Cabang)
            <span class="sp"></span>
            <button class="e-btn e-btn-sm" type="button" (click)="showMutationDrawer = true">+ Buat Mutasi Stok</button>
          </h2>
          <div class="tw">
            <table>
              <thead><tr><th>No. Mutasi</th><th>Tanggal</th><th>Dari</th><th>Ke</th><th>Barang</th><th>Batch FEFO</th><th class="num">Qty</th><th>Status</th></tr></thead>
              <tbody>
                @for (m of mutations; track m.id) {
                  <tr>
                    <td><code>{{ m.id }}</code></td>
                    <td>{{ m.date }}</td>
                    <td>{{ m.fromLocation }}</td>
                    <td><b>{{ m.toLocation }}</b></td>
                    <td>{{ m.itemName }}</td>
                    <td><code>{{ m.batchNo }}</code></td>
                    <td class="num"><b>{{ m.qty }}</b></td>
                    <td><span class="pill ok">{{ m.status }}</span></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }

    } @else if (sub === 'purchase-request') {
      <!-- Gudang membuat PR (barang apa, berapa, alasan). Supplier & harga dipilih Purchasing. -->
      <div class="panel inline-form-panel">
        <h2>Buat Permintaan Pembelian (PR)</h2>
        <div class="form">
          <label>Barang
            <select [(ngModel)]="prBaru.itemCode">
              @for (k of kfaItems; track k.code) { <option [value]="k.code">{{ k.code }} · {{ k.name }}</option> }
            </select>
          </label>
          <label>Jumlah <input type="number" min="1" [(ngModel)]="prBaru.qty" /></label>
          <label style="grid-column: span 2">Alasan <input [(ngModel)]="prBaru.reason" maxlength="300" placeholder="mis. stok gudang di bawah minimum" /></label>
        </div>
        <div class="inline-form-actions"><button class="e-btn" type="button" (click)="kirimPr()">Kirim PR ke Purchasing</button></div>
      </div>
      <div class="panel">
        <h2>Daftar PR</h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. PR</th><th>Tanggal</th><th>Pemohon</th><th>Barang</th><th class="num">Qty</th><th>Alasan</th><th>Status</th></tr></thead>
            <tbody>
              @for (pr of prList; track pr.id) {
                <tr>
                  <td><code>{{ pr.id }}</code>@if (pr.reqId) { <br><small>untuk {{ pr.reqId }}</small> }</td>
                  <td>{{ pr.date }}</td><td>{{ pr.requestedBy }}</td><td><b>{{ pr.itemName }}</b></td><td class="num">{{ pr.qty }}</td>
                  <td class="wrap-cell">{{ pr.reason }}</td>
                  <td><span class="pill" [ngClass]="pr.status === 'Sudah Jadi PO' ? 'ok' : pr.status.startsWith('Ditolak') ? 'bad' : 'warn'">{{ pr.status }}</span>
                    @if (pr.poNumber) { <br><small>{{ pr.poNumber }} · {{ pr.poStatus }}</small> }</td>
                </tr>
              } @empty { <tr><td colspan="7">Belum ada PR.</td></tr> }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'penerimaan-barang') {
      <!-- Gudang menerima barang dari PO yang SUDAH disetujui: jumlah per baris (boleh bertahap), batch, kedaluwarsa, no. faktur. -->
      <div class="panel inline-form-panel">
        <h2>Terima Barang dari Supplier (GRN)</h2>
        <div class="form">
          <label>PO siap diterima
            <select [ngModel]="grnPo?.poNumber" (ngModelChange)="pilihPoTerima($event)">
              <option [ngValue]="undefined">— pilih PO —</option>
              @for (po of poSiapTerima; track po.poNumber) { <option [value]="po.poNumber">{{ po.poNumber }} · {{ po.supplier }} · {{ po.status }}</option> }
            </select>
          </label>
          <label>No. faktur / surat jalan <input [(ngModel)]="grnIsi.invoiceNo" maxlength="50" /></label>
          <label>Jatuh tempo faktur <input type="date" [(ngModel)]="grnIsi.dueDate" /></label>
        </div>
        @if (grnPo) {
          <div class="tw" style="padding: 0 18px">
            <table>
              <thead><tr><th>Barang</th><th class="num">Dipesan</th><th class="num">Sudah diterima</th><th class="num">Diterima sekarang</th><th>No. batch</th><th>Kedaluwarsa</th></tr></thead>
              <tbody>
                @for (b of grnIsi.items; track b.code) {
                  <tr>
                    <td><b>{{ b.name }}</b></td><td class="num">{{ b.dipesan }}</td><td class="num">{{ b.sudah }}</td>
                    <td class="num"><input type="number" min="0" [max]="b.dipesan - b.sudah" [(ngModel)]="b.qty" style="width: 90px" /></td>
                    <td><input [(ngModel)]="b.batchNo" maxlength="50" /></td>
                    <td><input type="date" [(ngModel)]="b.expiredDate" /></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
        <div class="inline-form-actions"><button class="e-btn" type="button" [disabled]="!grnPo" (click)="simpanGrn()">Simpan penerimaan</button></div>
      </div>
      <div class="panel">
        <h2>Riwayat Penerimaan (GRN)</h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. GRN</th><th>No. PO</th><th>Supplier</th><th>Faktur</th><th>Tanggal</th><th>Diterima oleh</th><th class="num">Nilai</th></tr></thead>
            <tbody>
              @for (g of grnList; track g.grnNo) {
                <tr><td><code>{{ g.grnNo }}</code></td><td>{{ g.poNumber }}</td><td>{{ g.supplier }}</td><td>{{ g.invoiceNo }}</td><td>{{ g.receivedDate }}</td><td>{{ g.receivedBy || '-' }}</td><td class="num">{{ g.totalRp | idr }}</td></tr>
              } @empty { <tr><td colspan="7">Belum ada penerimaan.</td></tr> }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'stok-opname') {
      @if (showOpnameDrawer) {
        <app-opname-form [model]="opnForm" [outlets]="state.outlets()" [kfaItems]="kfaItems" (submitted)="createOpname()" (cancelled)="showOpnameDrawer = false" />
      }
      <div class="panel">
        <h2>
          Stok Opname & Penyesuaian Fisik
          <span class="sp"></span>
          <button class="e-btn e-btn-sm" type="button" (click)="showOpnameDrawer = true">+ Input Opname</button>
        </h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. Opname</th><th>Tanggal</th><th>Lokasi</th><th>Barang</th><th class="num">Sistem</th><th class="num">Fisik</th><th class="num">Selisih</th><th>Alasan</th><th>Status</th><th>Aksi</th></tr></thead>
            <tbody>
              @for (o of opnames; track o.id) {
                <tr>
                  <td><code>{{ o.id }}</code></td>
                  <td>{{ o.date }}</td>
                  <td>{{ o.location }}</td>
                  <td><b>{{ o.name }}</b></td>
                  <td class="num">{{ o.systemQty }}</td>
                  <td class="num">{{ o.physicalQty }}</td>
                  <td class="num"><span class="pill" [ngClass]="o.difference === 0 ? 'ok' : 'warn'">{{ o.difference }}</span></td>
                  <td class="wrap-cell">{{ o.reason }}</td>
                  <td><span class="pill" [ngClass]="o.status === 'Disetujui' ? 'ok' : 'warn'">{{ o.status }}</span></td>
                  <td>
                    @if (o.status !== 'Disetujui') {
                      <button class="e-btn e-btn-sm" type="button" (click)="approveOpname(o)">Approve</button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'batch-expired') {
      <div class="e-stats">
        <div class="e-stat" style="cursor:pointer" (click)="expFilter = 'all'"><span>Semua Batch Aktif</span><b>{{ batches.length }}</b></div>
        <div class="e-stat" style="cursor:pointer" (click)="expFilter = 'soon'"><span>Akan Expired (&lt; 90 Hari)</span><b>{{ countNearExpiry() }}</b></div>
        <div class="e-stat" style="cursor:pointer" (click)="expFilter = 'quarantine'"><span>Karantina / Musnah</span><b>{{ countQuarantine() }}</b></div>
      </div>

      <div class="panel">
        <h2>Tracking Batch & Tanggal Kadaluarsa (FEFO)</h2>
        <div class="tw">
          <table>
            <thead><tr><th>No. Batch</th><th>Kode KFA</th><th>Nama Barang</th><th>Lokasi</th><th>Rak</th><th>Expired Date</th><th class="num">Qty</th><th>Status</th><th>Aksi</th></tr></thead>
            <tbody>
              @for (b of filteredBatches; track b.id) {
                <tr>
                  <td><code>{{ b.batchNo }}</code></td>
                  <td><code>{{ b.code }}</code></td>
                  <td><b>{{ b.name }}</b></td>
                  <td>{{ b.location }}</td>
                  <td>{{ b.rack }}</td>
                  <td><span class="pill" [ngClass]="isNearExpiry(b.expiredDate) ? 'bad' : 'ok'">{{ b.expiredDate }}</span></td>
                  <td class="num"><b>{{ b.qty }}</b></td>
                  <td><span class="pill" [ngClass]="b.status === 'Tersedia' ? 'ok' : 'bad'">{{ b.status }}</span></td>
                  <td>
                    @if (b.status !== 'Dimusnahkan') {
                      <button class="ib e-btn-sm danger" type="button" (click)="quarantineBatch(b)">
                        {{ b.status === 'Tersedia' ? 'Karantina' : 'Musnahkan' }}
                      </button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>

    } @else if (sub === 'gudang-pusat') {
      <div class="two">
        @for (s of coldChainSensors; track s.unit) {
          <div class="panel">
            <h2>Sensor Suhu & Kelembapan: {{ s.unit }}</h2>
            <div class="row"><span>Suhu Terukur</span><b style="font-size:18px">{{ s.tempC }}°C</b></div>
            <div class="row"><span>Rentang Standar</span><span>{{ s.targetRange }} · RH {{ s.humidity }}</span></div>
            <div class="row"><span>Status</span><span class="pill ok">{{ s.status }}</span></div>
          </div>
        }
      </div>

      <div class="panel">
        <h2>Kartu Stok & Pergerakan Gudang Pusat</h2>
        <div class="tw">
          <table>
            <thead><tr><th>Waktu</th><th>Ref</th><th>Kode</th><th>Nama Barang</th><th>Batch</th><th class="num">Masuk</th><th class="num">Keluar</th><th class="num">Saldo Batch</th></tr></thead>
            <tbody>
              @for (m of movements; track m.id) {
                <tr>
                  <td>{{ m.date }}</td>
                  <td>{{ m.refType }} · <code>{{ m.refNo }}</code></td>
                  <td><code>{{ m.code }}</code></td>
                  <td><b>{{ m.name }}</b></td>
                  <td><code>{{ m.batchNo }}</code></td>
                  <td class="num">{{ m.qtyIn }}</td>
                  <td class="num">{{ m.qtyOut }}</td>
                  <td class="num"><b>{{ m.balanceAfter }}</b></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </div>
    }
  `
})
export class InventoryPageComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);
  readonly router = inject(Router);
  readonly state = inject(CloudStateService);
  private subRoute?: Subscription;

  sub = 'master-barang-kfa';
  kfaItems: InventoryKfaItem[] = [];
  kfaSearch = '';
  showKfaDrawer = false;
  editingKfaCode: string | null = null;
  kfaForm = { code: '', name: '', category: 'Antibiotik', unit: 'Tablet', centralStock: 1000, minStock: 300, hnaPrice: 1500, hetPrice: 2000, isNarcotic: false };

  consolidatedLocations: string[] = [];
  consolidatedItems: ConsolidatedItem[] = [];

  mutTab: 'requests' | 'mutations' | 'transfers' = 'requests';
  transfers: any[] = [];
  menungguKonfirmasi = 0;
  trfForm: { outletId: string; note: string; items: { itemCode: string; batchNo: string; expiredDate: string; qty: number }[] } | null = null;
  stockRequests: StockRequestItem[] = [];
  mutations: MutationItem[] = [];
  showMutationDrawer = false;
  mutForm = { fromLocation: 'Gudang Pusat', toLocation: 'Klinik Utama', itemCode: 'KFA-93001', qty: 100 };

  opnames: OpnameItem[] = [];
  showOpnameDrawer = false;
  opnForm = { location: 'Gudang Pusat', code: 'KFA-93001', physicalQty: 4500, reason: 'Stok opname bulanan' };

  batches: BatchItem[] = [];
  expFilter: 'all' | 'soon' | 'quarantine' = 'all';

  coldChainSensors: Array<{ unit: string; tempC: number; targetRange: string; humidity: string; status: string }> = [];
  movements: Array<{ id: string; date: string; code: string; name: string; batchNo: string; refType: string; refNo: string; qtyIn: number; qtyOut: number; balanceAfter: number }> = [];

  kfaPage = 1;
  pageSize = 10;

  get filteredKfa(): InventoryKfaItem[] {
    return filterRows(this.kfaItems, this.kfaSearch);
  }

  get pagedKfa(): InventoryKfaItem[] {
    return paginateRows(this.filteredKfa, this.kfaPage, this.pageSize);
  }

  get totalStockValuation(): number {
    return this.consolidatedItems.reduce((s, c) => s + Number(c.valuationRp || 0), 0);
  }

  get lowStockCount(): number {
    return this.consolidatedItems.filter((c) => c.isLowStock).length;
  }

  get filteredBatches(): BatchItem[] {
    return this.batches.filter((b) => {
      if (this.expFilter === 'soon') return this.isNearExpiry(b.expiredDate);
      if (this.expFilter === 'quarantine') return b.status !== 'Tersedia';
      return true;
    });
  }

  ngOnInit(): void {
    this.subRoute = this.route.paramMap.subscribe((p) => {
      this.sub = p.get('sub') || 'master-barang-kfa';
      this.loadAll();
    });
  }

  ngOnDestroy(): void {
    this.subRoute?.unsubscribe();
  }

  private loadAll(): void {
    this.http.get<InventoryKfaItem[]>(`${this.state.apiBase}/inventory`).subscribe({ next: (l) => (this.kfaItems = l || []) });
    if (this.sub === 'stok-konsolidasi') {
      this.http.get<{ locations: string[]; items: ConsolidatedItem[] }>(`${this.state.apiBase}/inventory/consolidated`).subscribe({
        next: (res) => {
          this.consolidatedLocations = res.locations || [];
          this.consolidatedItems = res.items || [];
        }
      });
    } else if (this.sub === 'mutasi-antar-outlet') {
      this.http.get<{ requests: StockRequestItem[]; mutations: MutationItem[] }>(`${this.state.apiBase}/inventory/mutations`).subscribe({
        next: (res) => {
          this.stockRequests = res.requests || [];
          this.mutations = res.mutations || [];
        }
      });
      this.muatTransfer();
      this.muatPermintaan();
      // Batch Gudang Pusat untuk usulan FEFO di form transfer.
      this.http.get<BatchItem[]>(`${this.state.apiBase}/inventory/batches`).subscribe({ next: (l) => (this.batches = l || []) });
    } else if (this.sub === 'purchase-request') {
      this.http.get<any[]>(`${this.state.apiBase}/inventory/prs`).subscribe({ next: (l) => (this.prList = l || []) });
    } else if (this.sub === 'penerimaan-barang') {
      this.http.get<any[]>(`${this.state.apiBase}/inventory/po-siap-terima`).subscribe({ next: (l) => (this.poSiapTerima = l || []) });
      this.http.get<any[]>(`${this.state.apiBase}/inventory/receipts`).subscribe({ next: (l) => (this.grnList = l || []) });
    } else if (this.sub === 'stok-opname') {
      this.http.get<OpnameItem[]>(`${this.state.apiBase}/inventory/opnames`).subscribe({ next: (l) => (this.opnames = l || []) });
    } else if (this.sub === 'batch-expired') {
      this.http.get<BatchItem[]>(`${this.state.apiBase}/inventory/batches`).subscribe({ next: (l) => (this.batches = l || []) });
    } else if (this.sub === 'gudang-pusat') {
      this.http
        .get<{
          coldChainSensors: Array<{ unit: string; tempC: number; targetRange: string; humidity: string; status: string }>;
          movements: Array<{ id: string; date: string; code: string; name: string; batchNo: string; refType: string; refNo: string; qtyIn: number; qtyOut: number; balanceAfter: number }>;
        }>(`${this.state.apiBase}/inventory/warehouse`)
        .subscribe({
          next: (res) => {
            this.coldChainSensors = res.coldChainSensors || [];
            this.movements = res.movements || [];
          }
        });
    }
  }

  openKfaDrawer(item?: InventoryKfaItem): void {
    this.editingKfaCode = item?.code || null;
    this.kfaForm = item
      ? {
          code: item.code,
          name: item.name,
          category: item.category,
          unit: item.unit,
          centralStock: item.centralStock,
          minStock: item.minStock || 200,
          hnaPrice: item.hnaPrice || 1500,
          hetPrice: item.hetPrice || 2000,
          isNarcotic: Boolean(item.isNarcotic)
        }
      : { code: '', name: '', category: 'Antibiotik', unit: 'Tablet', centralStock: 1000, minStock: 300, hnaPrice: 1500, hetPrice: 2000, isNarcotic: false };
    this.showKfaDrawer = true;
  }

  saveKfa(): void {
    if (this.editingKfaCode) {
      this.http.put<InventoryKfaItem>(`${this.state.apiBase}/inventory/${this.editingKfaCode}`, this.kfaForm).subscribe({
        next: (updated) => {
          this.kfaItems = this.kfaItems.map((x) => (x.code === updated.code ? updated : x));
          this.showKfaDrawer = false;
          this.state.showToast(`Master KFA ${updated.name} diperbarui`);
        }
      });
      return;
    }
    this.http.post<InventoryKfaItem>(`${this.state.apiBase}/inventory`, this.kfaForm).subscribe({
      next: (created) => {
        this.kfaItems = [created, ...this.kfaItems];
        this.showKfaDrawer = false;
        this.state.showToast(`Master KFA ${created.name} ditambahkan & disinkronkan`);
      }
    });
  }

  approveRequest(req: StockRequestItem): void {
    this.http.post(`${this.state.apiBase}/stock-requests/approve`, { reqId: req.reqId }).subscribe({
      next: () => {
        req.status = 'Dikirim ke Cabang';
        this.state.showToast(`Stok ${req.itemName} (${req.qty} unit) dikirim dengan batch FEFO ke ${req.outletName}`);
        this.loadAll();
      },
      error: (e) => this.state.showToast(e?.error?.message || 'Permintaan tidak bisa disetujui')
    });
  }

  // ---- Permintaan stok cabang: setujui / tolak / buat PR ----
  tolakPermintaan(req: StockRequestItem): void {
    const alasan = prompt(`Alasan menolak permintaan ${req.reqId} dari ${req.outletName}?`);
    if (!alasan) return;
    this.http.post(`${this.state.apiBase}/stock-requests/${req.reqId}/reject`, { reason: alasan }).subscribe({
      next: () => { this.state.showToast(`Permintaan ${req.reqId} ditolak; cabang diberi tahu`); this.muatPermintaan(); },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal menolak')
    });
  }

  buatPrDariPermintaan(req: StockRequestItem): void {
    this.http.post<any>(`${this.state.apiBase}/stock-requests/${req.reqId}/buat-pr`, {}).subscribe({
      next: (r) => { this.state.showToast(`${r.pr.id} dibuat untuk ${req.reqId}; diteruskan ke Purchasing`); this.muatPermintaan(); },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal membuat PR')
    });
  }

  private muatPermintaan(): void {
    this.http.get<StockRequestItem[]>(`${this.state.apiBase}/stock-requests/detail`).subscribe({ next: (l) => (this.stockRequests = l || []) });
  }

  // ---- PR oleh gudang ----
  prList: any[] = [];
  prBaru = { itemCode: '', qty: 100, reason: '' };
  kirimPr(): void {
    this.http.post<any>(`${this.state.apiBase}/purchasing/prs`, { ...this.prBaru, itemCode: this.prBaru.itemCode || this.kfaItems[0]?.code }).subscribe({
      next: (pr) => { this.prList = [pr, ...this.prList]; this.prBaru = { itemCode: '', qty: 100, reason: '' }; this.state.showToast(`${pr.id} dikirim ke Purchasing`); },
      error: (e) => this.state.showToast(e?.error?.message || 'Gagal membuat PR')
    });
  }

  // ---- Penerimaan barang (GRN) oleh gudang ----
  poSiapTerima: any[] = [];
  grnList: any[] = [];
  grnPo: any = null;
  grnIsi: { invoiceNo: string; dueDate: string; items: { code: string; name: string; dipesan: number; sudah: number; qty: number; batchNo: string; expiredDate: string }[] } =
    { invoiceNo: '', dueDate: '', items: [] };
  pilihPoTerima(poNumber: string): void {
    this.grnPo = this.poSiapTerima.find((p) => p.poNumber === poNumber) || null;
    this.grnIsi = {
      invoiceNo: '', dueDate: '',
      items: (this.grnPo?.lines || []).map((l: any) => ({ code: l.code, name: l.name, dipesan: l.qty, sudah: l.receivedQty || 0, qty: l.qty - (l.receivedQty || 0), batchNo: '', expiredDate: '' }))
    };
  }
  simpanGrn(): void {
    if (!this.grnPo) return;
    this.http.post<any>(`${this.state.apiBase}/purchasing/receipts`, {
      poNumber: this.grnPo.poNumber, invoiceNo: this.grnIsi.invoiceNo, dueDate: this.grnIsi.dueDate,
      items: this.grnIsi.items.filter((i) => i.qty > 0).map((i) => ({ code: i.code, qty: i.qty, batchNo: i.batchNo, expiredDate: i.expiredDate }))
    }).subscribe({
      next: (g) => { this.state.showToast(`${g.grnNo} tersimpan; hutang ${g.totalRp.toLocaleString('id-ID')} dicatat untuk Keuangan`); this.grnPo = null; this.loadAll(); },
      error: (e) => this.state.showToast(e?.error?.message || 'Penerimaan ditolak')
    });
  }

  muatTransfer(): void {
    this.http.get<any[]>(`${this.state.apiBase}/inventory/transfers`).subscribe({
      next: (l) => { this.transfers = l || []; this.menungguKonfirmasi = this.transfers.filter((t) => t.status === 'Dikirim').length; }
    });
  }

  diterima(t: any, it: any): { qtyReceived: number; note: string } | null {
    return (t.receivedItems || []).find((r: any) => r.itemCode === it.itemCode && r.batchNo === it.batchNo) || null;
  }

  bukaTransfer(): void {
    const tujuan = this.state.outlets().find((o) => o.status !== 'Arsip');
    this.trfForm = { outletId: tujuan?.outletId || 'klinikutama', note: '', items: [] };
    this.tambahBarisTransfer();
  }

  tambahBarisTransfer(): void {
    if (!this.trfForm) return;
    const it = { itemCode: this.kfaItems[0]?.code || '', batchNo: '', expiredDate: '', qty: 10 };
    this.isiBatch(it);
    this.trfForm.items.push(it);
  }

  /** Usulkan batch FEFO di Gudang Pusat (kedaluwarsa paling dekat) untuk obat yang dipilih. */
  isiBatch(it: { itemCode: string; batchNo: string; expiredDate: string }): void {
    const b = (this.batches || []).filter((x: any) => x.code === it.itemCode && x.location === 'Gudang Pusat' && x.qty > 0)
      .sort((a: any, c: any) => String(a.expiredDate).localeCompare(String(c.expiredDate)))[0] as any;
    if (b) { it.batchNo = b.batchNo; it.expiredDate = b.expiredDate; }
  }

  kirimTransfer(): void {
    if (!this.trfForm) return;
    this.http.post<any>(`${this.state.apiBase}/inventory/transfers`, this.trfForm).subscribe({
      next: (doc) => {
        this.trfForm = null;
        this.state.showToast(`Transfer ${doc.number} dikirim; cabang mendapat notifikasi dalam hitungan detik`);
        this.muatTransfer();
      },
      error: (e) => this.state.showToast(e?.error?.message || 'Transfer gagal dibuat')
    });
  }

  batalTransfer(t: any): void {
    this.state.askConfirm({
      title: 'Batalkan Transfer', message: `Batalkan ${t.number}? Stok dikembalikan ke Gudang Pusat.`, confirmLabel: 'Batalkan', danger: true,
      onConfirm: () => this.http.post(`${this.state.apiBase}/inventory/transfers/${t.id}/cancel`, { reason: 'Dibatalkan pusat' }).subscribe({
        next: () => { this.state.showToast(`${t.number} dibatalkan`); this.muatTransfer(); },
        error: (e) => this.state.showToast(e?.error?.message || 'Gagal membatalkan')
      })
    });
  }

  createMutation(): void {
    this.http.post<MutationItem>(`${this.state.apiBase}/inventory/mutations`, this.mutForm).subscribe({
      next: (mut) => {
        this.mutations = [mut, ...this.mutations];
        this.showMutationDrawer = false;
        this.state.showToast(`Mutasi ${mut.itemName} ke ${mut.toLocation} dikirim`);
      },
      error: (err) => this.state.showToast(err?.error?.message || 'Gagal membuat mutasi')
    });
  }

  createOpname(): void {
    this.http.post<OpnameItem>(`${this.state.apiBase}/inventory/opnames`, this.opnForm).subscribe({
      next: (opn) => {
        this.opnames = [opn, ...this.opnames];
        this.showOpnameDrawer = false;
        this.state.showToast(`Stok opname ${opn.id} disimpan`);
      }
    });
  }

  approveOpname(o: OpnameItem): void {
    this.http.post<OpnameItem>(`${this.state.apiBase}/inventory/opnames/${o.id}/approve`, {}).subscribe({
      next: (updated) => {
        o.status = updated.status;
        this.state.showToast(`Stok opname ${o.id} disetujui & saldo disesuaikan`);
      }
    });
  }

  isNearExpiry(dateStr: string): boolean {
    const exp = new Date(dateStr).getTime();
    const diffDays = (exp - Date.now()) / (1000 * 60 * 60 * 24);
    return diffDays <= 90;
  }

  countNearExpiry(): number {
    return this.batches.filter((b) => this.isNearExpiry(b.expiredDate)).length;
  }

  countQuarantine(): number {
    return this.batches.filter((b) => b.status !== 'Tersedia').length;
  }

  quarantineBatch(b: BatchItem): void {
    this.http.post<BatchItem>(`${this.state.apiBase}/inventory/batches/${b.id}/quarantine`, {}).subscribe({
      next: (updated) => {
        b.status = updated.status;
        this.state.showToast(`Batch ${b.batchNo} diubah statusnya menjadi ${updated.status}`);
      }
    });
  }
}
