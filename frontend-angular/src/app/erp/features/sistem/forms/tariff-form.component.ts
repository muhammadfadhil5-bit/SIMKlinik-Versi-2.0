import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

/** Isian form Master Tarif. Kategori Tindakan punya aturan jasa medis; kategori Kamar punya kelas kamar. */
export interface TariffFormModel {
  id?: string; code: string; name: string; category: string; basePriceRp: number; bpjsTariffRp: number; applicableTo: string; status?: string;
  roomClass?: string | null; icd9?: string | null; feeType?: '' | 'NOMINAL' | 'PERSEN'; feeValue?: number; feeDokter?: number; feePerawat?: number; contexts?: string[];
}

@Component({
  selector: 'app-tariff-form',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="panel inline-form-panel">
      <h2>{{ model.id ? 'Ubah Tarif ' + model.code : 'Tambah Tarif Layanan Baru' }} <span class="sp"></span><button class="ib e-btn-sm" type="button" (click)="cancelled.emit()">Tutup</button></h2>
      <div class="form">
        <label>Kode Layanan <input [(ngModel)]="model.code" [disabled]="!!model.id" placeholder="TND-EKG-01" /></label>
        <label>Nama Layanan <input [(ngModel)]="model.name" placeholder="Pemeriksaan EKG 12 Lead" /></label>
        <label>
          Kategori
          <select [(ngModel)]="model.category">
            <option value="Konsultasi">Konsultasi</option>
            <option value="Tindakan">Tindakan</option>
            <option value="Laboratorium">Laboratorium</option>
            <option value="Kamar">Kamar (per hari)</option>
            <option value="IGD">IGD (jasa pelayanan)</option>
            <option value="Visite">Visite dokter rawat inap</option>
            <option value="Racik">Racik (apotek)</option>
            <option value="Administrasi">Administrasi (non-medis, dipilih kasir)</option>
          </select>
        </label>
        <label>Tarif Umum (Rp) <input type="number" [(ngModel)]="model.basePriceRp" /></label>
        <label>Tarif BPJS (Rp) <input type="number" [(ngModel)]="model.bpjsTariffRp" /></label>
        <label>Berlaku di <input [(ngModel)]="model.applicableTo" placeholder="Semua Klinik / Klinik Utama" /></label>
        @if (model.id) {
          <label>Status <select [(ngModel)]="model.status"><option value="Aktif">Aktif</option><option value="Nonaktif">Nonaktif</option></select></label>
        }
        @if (model.category === 'Kamar') {
          <label>Kelas kamar <input [(ngModel)]="model.roomClass" placeholder="VIP / Kelas 1 / Kelas 2 / Kelas 3" /></label>
        }
        @if (model.category === 'Tindakan') {
          <label>Kode ICD-9-CM (opsional) <input [(ngModel)]="model.icd9" placeholder="93.57" /></label>
          <div class="konteks">
            Berlaku di
            @for (k of konteks; track k.id) {
              <label class="cek"><input type="checkbox" [checked]="(model.contexts ?? []).includes(k.id)" (change)="toggle(k.id)" /> {{ k.label }}</label>
            }
          </div>
          <label>
            Jasa medis
            <select [(ngModel)]="model.feeType">
              <option value="">Tanpa jasa medis</option>
              <option value="NOMINAL">Nominal (Rp per tindakan)</option>
              <option value="PERSEN">Persentase dari tarif</option>
            </select>
          </label>
          @if (model.feeType) {
            <label>{{ model.feeType === 'PERSEN' ? 'Persen dari tarif (%)' : 'Nominal per tindakan (Rp)' }} <input type="number" min="0" [(ngModel)]="model.feeValue" /></label>
            <label>Porsi Dokter (%) <input type="number" min="0" max="100" [(ngModel)]="model.feeDokter" /></label>
            <label>Porsi Perawat (%) <input type="number" min="0" max="100" [(ngModel)]="model.feePerawat" /></label>
          }
        }
      </div>
      @if (model.category === 'Tindakan' && model.feeType) {
        <p class="hint">Total jasa medis dibagi per porsi peran. Beberapa orang dalam satu peran membagi rata porsi peran itu; bila satu peran tidak ikut mengerjakan,
          porsinya dibagi ke peran yang hadir. Contoh: operasi Rp1.500.000 × 35% = Rp525.000 → dokter 70%, perawat 30%.</p>
      }
      <div class="inline-form-actions">
        <button class="ib" type="button" (click)="cancelled.emit()">Batal</button>
        <button class="e-btn" type="button" (click)="submitted.emit()">Simpan &amp; Sync Tarif</button>
      </div>
    </div>
  `,
  styles: [`.konteks { display: flex; flex-wrap: wrap; gap: 4px 14px; align-items: center; font-size: 13px; } .cek { display: inline-flex; gap: 4px; align-items: center; }`]
})
export class TariffFormComponent {
  /** Konteks layanan tindakan: halaman Pemeriksaan hanya menampilkan rawat jalan, rawat inap hanya rawat inap, dst. */
  protected readonly konteks = [{ id: 'RJ', label: 'Rawat jalan (poli)' }, { id: 'IGD', label: 'IGD' }, { id: 'RI', label: 'Rawat inap' }];
  protected toggle(k: string) {
    const c = new Set(this.model.contexts ?? []);
    if (c.has(k)) c.delete(k); else c.add(k);
    this.model.contexts = this.konteks.map((x) => x.id).filter((x) => c.has(x));
  }
  @Input({ required: true }) model!: TariffFormModel;
  @Output() submitted = new EventEmitter<void>();
  @Output() cancelled = new EventEmitter<void>();
}
