import { Component, Input, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { CloudStateService } from '../../core/services/cloud-state.service';
import { IdrPipe } from '../../shared/pipes/idr.pipe';

interface FeeEntry {
  id: string; ref: string; outlet: string; period: string; performedAt: string | null; procedure: string; context: string; episode: string; rule: string | null;
  staffName: string; role: string; amountRp: number; status: string; cancelReason: string | null; payrollPeriod: string | null;
  nilaiDiSlip?: number; keterangan?: string;
}
interface PerStaff { staffName: string; role: string; outlet: string; count: number; totalRp: number; cancelledRp: number }
interface Rekap { period: string; totalRp: number; perStaff: PerStaff[]; entries: FeeEntry[] }
interface Payroll { id: string; period: string; staffName: string; outlet: string; baseSalary: number; medicalFee: number; allowance: number; taxPph21: number; netPay: number; status: string }
interface Slip { payroll: Payroll; jasaMedis: FeeEntry[]; diterbitkanPada: string }

const KONTEKS: Record<string, string | undefined> = { RJ: 'Rawat jalan', IGD: 'IGD', RI: 'Rawat inap' };

/**
 * Jasa medis tindakan dari cabang (sinkron) per periode + laporan payroll. Fee langsung masuk kolom jasa medis payroll periodenya.
 * Dipakai di HR (bisa menerbitkan slip gaji) dan Keuangan (laporan untuk pembayaran).
 */
@Component({
  selector: 'app-jasa-medis-rekap',
  standalone: true,
  imports: [CommonModule, FormsModule, IdrPipe],
  template: `
    <div class="panel">
      <h2>
        Jasa Medis Tindakan per Petugas
        <span class="sp"></span>
        <input type="month" [(ngModel)]="period" (change)="muat()" />
      </h2>
      @if (rekap) {
        <p class="hint">Periode {{ rekap.period }} · total jasa medis aktif <b>{{ rekap.totalRp | idr }}</b> · langsung masuk kolom Jasa Medis payroll (koreksi tindakan batal otomatis mengurangi).</p>
        <div class="tw">
          <table>
            <thead><tr><th>Petugas</th><th>Peran</th><th>Cabang</th><th class="num">Tindakan</th><th class="num">Jasa medis</th><th class="num">Dibatalkan</th><th></th></tr></thead>
            <tbody>
              @for (s of rekap.perStaff; track s.staffName + s.outlet) {
                <tr>
                  <td><b>{{ s.staffName }}</b></td><td>{{ s.role }}</td><td>{{ s.outlet }}</td><td class="num">{{ s.count }}</td>
                  <td class="num"><b>{{ s.totalRp | idr }}</b></td><td class="num">{{ s.cancelledRp ? (s.cancelledRp | idr) : '-' }}</td>
                  <td><button class="ib e-btn-sm" type="button" (click)="buka = buka === s.staffName + s.outlet ? '' : s.staffName + s.outlet">{{ buka === s.staffName + s.outlet ? 'Tutup' : 'Rincian' }}</button></td>
                </tr>
                @if (buka === s.staffName + s.outlet) {
                  @for (e of rincian(s); track e.id) {
                    <tr class="sub" [style.opacity]="e.status === 'Aktif' ? 1 : 0.55">
                      <td colspan="3">{{ e.performedAt }} · {{ konteks[e.context] ?? e.context }} {{ e.episode }} · {{ e.procedure }}@if (e.rule) { <small> ({{ e.rule }})</small> }</td>
                      <td class="num">{{ e.role }}</td>
                      <td class="num" [style.text-decoration]="e.status === 'Aktif' ? 'none' : 'line-through'">{{ e.amountRp | idr }}</td>
                      <td colspan="2">{{ e.status === 'Aktif' ? 'payroll ' + e.payrollPeriod : 'Batal: ' + (e.cancelReason || '-') }}</td>
                    </tr>
                  }
                }
              } @empty { <tr><td colspan="7">Belum ada jasa medis tindakan pada periode ini.</td></tr> }
            </tbody>
          </table>
        </div>
      }
    </div>

    @if (tampilPayroll) {
      <div class="panel">
        <h2>Laporan Payroll {{ period }}</h2>
        <div class="tw">
          <table>
            <thead><tr><th>Nama SDM</th><th>Outlet</th><th class="num">Gaji Pokok</th><th class="num">Jasa Medis</th><th class="num">Tunjangan</th><th class="num">PPh 21</th><th class="num">Take Home Pay</th><th>Status</th>@if (bolehSlip) { <th></th> }</tr></thead>
            <tbody>
              @for (p of payrollPeriode(); track p.id) {
                <tr>
                  <td><b>{{ p.staffName }}</b></td><td>{{ p.outlet }}</td><td class="num">{{ p.baseSalary | idr }}</td><td class="num">{{ p.medicalFee | idr }}</td>
                  <td class="num">{{ p.allowance | idr }}</td><td class="num">{{ p.taxPph21 | idr }}</td><td class="num"><b>{{ p.netPay | idr }}</b></td>
                  <td><span class="pill" [class.ok]="p.status.includes('Dibayar')" [class.warn]="!p.status.includes('Dibayar')">{{ p.status }}</span></td>
                  @if (bolehSlip) { <td><button class="ib e-btn-sm" type="button" (click)="terbitkanSlip(p)">Slip gaji</button></td> }
                </tr>
              } @empty { <tr><td colspan="9">Belum ada payroll periode ini.</td></tr> }
            </tbody>
            <tfoot><tr><td colspan="6"><b>Total take home pay</b></td><td class="num"><b>{{ totalThp() | idr }}</b></td><td colspan="2"></td></tr></tfoot>
          </table>
        </div>
      </div>
    }

    @if (slip) {
      <div class="panel slip-gaji">
        <h2>Slip Gaji · {{ slip.payroll.period }} <span class="sp"></span>
          <button class="ib e-btn-sm no-print" type="button" (click)="cetak()">Cetak</button>
          <button class="ib e-btn-sm no-print" type="button" (click)="slip = null">Tutup</button></h2>
        <p><b>{{ slip.payroll.staffName }}</b> · {{ slip.payroll.outlet }} · diterbitkan HR {{ slip.diterbitkanPada }}</p>
        <table>
          <tbody>
            <tr><td>Gaji pokok</td><td class="num">{{ slip.payroll.baseSalary | idr }}</td></tr>
            <tr><td>Jasa medis</td><td class="num">{{ slip.payroll.medicalFee | idr }}</td></tr>
            <tr><td>Tunjangan</td><td class="num">{{ slip.payroll.allowance | idr }}</td></tr>
            <tr><td>PPh 21</td><td class="num">−{{ slip.payroll.taxPph21 | idr }}</td></tr>
            <tr><td><b>Take home pay</b></td><td class="num"><b>{{ slip.payroll.netPay | idr }}</b></td></tr>
          </tbody>
        </table>
        @if (slip.jasaMedis.length) {
          <h3>Rincian jasa medis tindakan</h3>
          <table>
            <thead><tr><th>Waktu</th><th>Tindakan</th><th>Sebagai</th><th class="num">Nilai</th></tr></thead>
            <tbody>
              @for (e of slip.jasaMedis; track $index) {
                <tr><td>{{ e.performedAt }}</td><td>{{ e.procedure }} · {{ konteks[e.context] ?? e.context }} {{ e.episode }}@if (e.keterangan !== 'Jasa medis') { <small> · {{ e.keterangan }}</small> }</td>
                  <td>{{ e.role }}</td><td class="num">{{ e.nilaiDiSlip ?? 0 | idr }}</td></tr>
              }
            </tbody>
          </table>
          <p class="hint">Jasa medis tindakan di slip: {{ totalSlip() | idr }}. Selisih dengan kolom Jasa Medis (bila ada) berasal dari honor kunjungan/visite atau input manual HR.</p>
        }
      </div>
    }
  `,
  styles: [`.sub td { font-size: 12px; background: rgba(0,0,0,.02); } @media print { .no-print { display: none; } }`]
})
export class JasaMedisRekapComponent implements OnInit {
  /** Tampilkan laporan payroll periode yang sama (Keuangan & HR). */
  @Input() tampilPayroll = true;
  /** HR boleh menerbitkan slip gaji. */
  @Input() bolehSlip = false;
  private readonly http = inject(HttpClient);
  private readonly state = inject(CloudStateService);
  protected readonly konteks = KONTEKS;
  protected period = (() => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`; })();
  protected rekap: Rekap | null = null;
  protected payrolls: Payroll[] = [];
  protected slip: Slip | null = null;
  protected buka = '';

  ngOnInit(): void { this.muat(); }

  protected muat(): void {
    this.http.get<Rekap>(`${this.state.apiBase}/hr/jasa-medis?period=${this.period}`).subscribe({
      next: (r) => (this.rekap = r),
      error: (err) => this.state.showToast(err?.error?.message || 'Rekap jasa medis gagal dimuat')
    });
    if (this.tampilPayroll)
      this.http.get<{ payrolls: Payroll[] }>(`${this.state.apiBase}/hr/payroll`).subscribe({ next: (r) => (this.payrolls = r.payrolls || []) });
  }

  protected rincian(s: PerStaff): FeeEntry[] {
    return (this.rekap?.entries || []).filter((e) => e.staffName === s.staffName && e.outlet === s.outlet);
  }
  protected payrollPeriode(): Payroll[] { return this.payrolls.filter((p) => p.period === this.period); }
  protected totalThp(): number { return this.payrollPeriode().reduce((a, p) => a + Number(p.netPay || 0), 0); }
  protected totalSlip(): number { return (this.slip?.jasaMedis || []).reduce((a, e) => a + Number(e.nilaiDiSlip || 0), 0); }

  protected terbitkanSlip(p: Payroll): void {
    this.http.get<Slip>(`${this.state.apiBase}/hr/payroll/${p.id}/slip`).subscribe({
      next: (s) => (this.slip = s),
      error: (err) => this.state.showToast(err?.error?.message || 'Slip gagal dimuat')
    });
  }

  protected cetak(): void { window.print(); }
}
