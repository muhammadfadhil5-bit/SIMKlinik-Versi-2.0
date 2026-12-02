import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

export interface PromoFormModel {
  code: string; name: string; description: string; type: string; appliesTo: 'Obat' | 'Layanan'; discountType: string; discountValue: number;
  finalPriceRp: number; minPurchaseRp: number; maxDiscountRp: number; itemCodes: string; categories: string; outlets: string[];
  startDate: string; validUntil: string; quotaMax: number; status: string;
}

// Promo dibuat tim marketing pusat. Cabang menarik otomatis (realtime) dan kasir menerapkannya selama periode berlaku;
// cabang tidak bisa membuat atau mengubah promo.
@Component({
  selector: 'app-promo-form',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="panel inline-form-panel">
      <h2>{{ editing ? 'Ubah Promo' : 'Buat Promo / Paket Layanan' }} <span class="sp"></span><button class="ib e-btn-sm" type="button" (click)="cancelled.emit()">Tutup</button></h2>
      <div class="form">
        <label>Kode Promo <input [(ngModel)]="model.code" placeholder="SEHAT20" maxlength="30" /></label>
        <label>Nama Promo / Paket <input [(ngModel)]="model.name" maxlength="150" /></label>
        <label>Berlaku untuk
          <select [(ngModel)]="model.appliesTo">
            <option value="Obat">Obat (diskon otomatis di kasir)</option>
            <option value="Layanan">Paket layanan (tampil di landing)</option>
          </select>
        </label>
        <label>Tipe Diskon <select [(ngModel)]="model.discountType"><option value="Persen">Persen (%)</option><option value="Nominal">Nominal (Rp, sekali per transaksi)</option></select></label>
        <label>Nilai Diskon <input type="number" min="0" [(ngModel)]="model.discountValue" /></label>
        @if (model.appliesTo === 'Layanan') { <label>Harga Paket (Rp) <input type="number" min="0" [(ngModel)]="model.finalPriceRp" /></label> }
        @if (model.appliesTo === 'Obat') {
          <label>Minimal Belanja (Rp) <input type="number" min="0" [(ngModel)]="model.minPurchaseRp" /></label>
          <label>Maks. Potongan (Rp, 0 = tanpa batas) <input type="number" min="0" [(ngModel)]="model.maxDiscountRp" /></label>
          <label>Kode obat KFA (pisah koma) <input [(ngModel)]="model.itemCodes" placeholder="KFA-93002, KFA-93003 (kosong = semua obat)" /></label>
          <label>Kategori obat (pisah koma) <input [(ngModel)]="model.categories" placeholder="Vitamin, Obat Bebas" /></label>
        }
        <label>Mulai <input type="date" [(ngModel)]="model.startDate" /></label>
        <label>Selesai <input type="date" [(ngModel)]="model.validUntil" /></label>
        <label>Status <select [(ngModel)]="model.status"><option value="Aktif">Aktif</option><option value="Nonaktif">Nonaktif</option></select></label>
        <label style="grid-column: 1 / -1">Deskripsi (tampil di landing) <input [(ngModel)]="model.description" maxlength="300" /></label>
      </div>
      <div style="padding: 0 18px 12px">
        <div class="hint-text" style="margin-bottom: 6px; font-weight: 600">Cabang yang berlaku (kosong = semua cabang)</div>
        <div class="chip-group">
          @for (o of outlets; track o.outletId) {
            <button class="chip" type="button" [class.on]="model.outlets.includes(o.name)" (click)="toggle(o.name)">{{ o.name }}</button>
          }
        </div>
      </div>
      <div class="inline-form-actions">
        <button class="ib" type="button" (click)="cancelled.emit()">Batal</button>
        <button class="e-btn" type="button" (click)="submitted.emit()">{{ editing ? 'Simpan & kirim ke cabang' : 'Publish Promo ke Cabang' }}</button>
      </div>
    </div>
  `
})
export class PromoFormComponent {
  @Input({ required: true }) model!: PromoFormModel;
  @Input() outlets: { outletId: string; name: string }[] = [];
  @Input() editing = false;
  @Output() submitted = new EventEmitter<void>();
  @Output() cancelled = new EventEmitter<void>();

  toggle(nama: string) {
    const i = this.model.outlets.indexOf(nama);
    if (i >= 0) this.model.outlets.splice(i, 1); else this.model.outlets.push(nama);
  }
}
