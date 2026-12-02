import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Download, LucideAngularModule } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { PageHeader } from '../../shared/ui';

interface Laporan {
  dari: string; sampai: string;
  ringkasan: { jumlahTransaksi: number; transaksiOnline: number; bruto: number; diskon: number; biayaRacik: number; penjualan: number; retur: number; netto: number };
  perHari: { tanggal: string; transaksi: number; penjualan: number; retur: number; netto: number }[];
  perObat: { obat: string; terjual: number; diretur: number; nilai: number }[];
  perMetode: { metode: string; transaksi: number; penjualan: number; retur: number; netto: number }[];
  shift: { id: number; userNama: string; dibukaPada: string; ditutupPada: string | null; modalAwal: number; totalTunai: number; totalQris: number; totalDebit: number;
    returTunai: number; kasSeharusnya: number; uangFisik: number | null; selisih: number; catatan: string | null; terbuka: boolean }[];
}
const tgl = (d: Date) => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);

// Laporan penjualan apotek per rentang tanggal: ringkasan, per hari, per obat, per metode bayar, shift kasir. Export Excel.
@Component({
  selector: 'app-laporan-apotek',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Laporan Apotek" sub="Penjualan kasir + pesanan online selesai, dikurangi retur, per rentang tanggal.">
      <button type="button" class="btn btn-sm btn-outline" [disabled]="!lap() || unduh()" (click)="excel()"><lucide-icon [img]="ikon.Download" class="size-4" /> Excel</button>
    </app-page-header>
    <div class="flex flex-wrap items-end gap-2 mb-4">
      <label class="block"><span class="text-xs font-semibold">Dari</span><input type="date" class="input input-sm" [(ngModel)]="dari" /></label>
      <label class="block"><span class="text-xs font-semibold">Sampai</span><input type="date" class="input input-sm" [(ngModel)]="sampai" /></label>
      <button type="button" class="btn btn-sm btn-primary" (click)="muat()">Tampilkan</button>
      @for (p of PRESET; track p.nama) { <button type="button" class="btn btn-sm btn-ghost" (click)="preset(p.hari)">{{ p.nama }}</button> }
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @if (lap(); as l) {
      <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4 mb-4">
        <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Netto</p><p class="text-2xl font-extrabold">{{ rp(l.ringkasan.netto) }}</p>
          <p class="text-xs text-base-content/60">penjualan {{ rp(l.ringkasan.penjualan) }} − retur {{ rp(l.ringkasan.retur) }}</p></section>
        <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Transaksi</p><p class="text-2xl font-extrabold">{{ l.ringkasan.jumlahTransaksi }}</p>
          <p class="text-xs text-base-content/60">+ {{ l.ringkasan.transaksiOnline }} pesanan online</p></section>
        <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Diskon promo</p><p class="text-2xl font-extrabold">{{ rp(l.ringkasan.diskon) }}</p></section>
        <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Jasa racik</p><p class="text-2xl font-extrabold">{{ rp(l.ringkasan.biayaRacik) }}</p></section>
      </div>
      <div class="grid gap-4 lg:grid-cols-2">
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <h2 class="font-extrabold px-4 pt-4">Per hari</h2>
          <table class="table table-sm"><thead><tr><th>Tanggal</th><th class="text-right">Trx</th><th class="text-right">Penjualan</th><th class="text-right">Retur</th><th class="text-right">Netto</th></tr></thead>
            <tbody>@for (h of l.perHari; track h.tanggal) { <tr><td>{{ h.tanggal }}</td><td class="text-right">{{ h.transaksi }}</td><td class="text-right tabular-nums">{{ rp(h.penjualan) }}</td><td class="text-right tabular-nums">{{ rp(h.retur) }}</td><td class="text-right tabular-nums font-semibold">{{ rp(h.netto) }}</td></tr> }</tbody></table>
        </section>
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <h2 class="font-extrabold px-4 pt-4">Per metode bayar</h2>
          <table class="table table-sm"><thead><tr><th>Metode</th><th class="text-right">Trx</th><th class="text-right">Penjualan</th><th class="text-right">Retur</th><th class="text-right">Netto</th></tr></thead>
            <tbody>@for (m of l.perMetode; track m.metode) { <tr><td>{{ m.metode }}</td><td class="text-right">{{ m.transaksi }}</td><td class="text-right tabular-nums">{{ rp(m.penjualan) }}</td><td class="text-right tabular-nums">{{ rp(m.retur) }}</td><td class="text-right tabular-nums font-semibold">{{ rp(m.netto) }}</td></tr> }
              @empty { <tr><td colspan="5" class="text-center text-base-content/60">-</td></tr> }</tbody></table>
        </section>
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <h2 class="font-extrabold px-4 pt-4">Per obat</h2>
          <table class="table table-sm"><thead><tr><th>Obat</th><th class="text-right">Terjual</th><th class="text-right">Diretur</th><th class="text-right">Nilai</th></tr></thead>
            <tbody>@for (o of l.perObat; track o.obat) { <tr><td>{{ o.obat }}</td><td class="text-right">{{ o.terjual }}</td><td class="text-right">{{ o.diretur || '' }}</td><td class="text-right tabular-nums">{{ rp(o.nilai) }}</td></tr> }
              @empty { <tr><td colspan="4" class="text-center text-base-content/60">-</td></tr> }</tbody></table>
        </section>
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <h2 class="font-extrabold px-4 pt-4">Shift kasir</h2>
          <table class="table table-sm"><thead><tr><th>Kasir</th><th>Dibuka</th><th class="text-right">Kas seharusnya</th><th class="text-right">Fisik</th><th class="text-right">Selisih</th></tr></thead>
            <tbody>@for (s of l.shift; track s.id) {
              <tr><td>{{ s.userNama }}</td><td class="text-xs">{{ jam(s.dibukaPada) }}@if (s.terbuka) { <span class="badge badge-xs badge-success">buka</span> }</td>
                <td class="text-right tabular-nums">{{ s.terbuka ? '-' : rp(s.kasSeharusnya) }}</td><td class="text-right tabular-nums">{{ s.uangFisik !== null ? rp(s.uangFisik) : '-' }}</td>
                <td class="text-right tabular-nums" [class.text-error]="s.selisih !== 0">{{ s.terbuka ? '-' : rp(s.selisih) }}@if (s.catatan) { <span class="block text-xs">{{ s.catatan }}</span> }</td></tr>
            } @empty { <tr><td colspan="5" class="text-center text-base-content/60">-</td></tr> }</tbody></table>
        </section>
      </div>
    }
  `,
})
export class LaporanApotek {
  private readonly api = inject(Api);
  protected readonly ikon = { Download };
  protected readonly rp = rupiah;
  protected readonly PRESET = [{ nama: 'Hari ini', hari: 0 }, { nama: '7 hari', hari: 6 }, { nama: '30 hari', hari: 29 }];
  protected readonly lap = signal<Laporan | null>(null);
  protected readonly galat = signal('');
  protected readonly unduh = signal(false);
  protected sampai = tgl(new Date());
  protected dari = tgl(new Date(Date.now() - 6 * 86400000));

  constructor() { this.muat(); }

  protected preset(hari: number) { this.sampai = tgl(new Date()); this.dari = tgl(new Date(Date.now() - hari * 86400000)); this.muat(); }

  protected async muat() {
    this.galat.set('');
    try { this.lap.set(await this.api.get<Laporan>(`/apotek/laporan/penjualan?dari=${this.dari}&sampai=${this.sampai}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Laporan gagal dimuat.'); }
  }

  protected async excel() {
    this.unduh.set(true);
    try {
      const isi = await this.api.blob(`/apotek/laporan/penjualan/excel?dari=${this.dari}&sampai=${this.sampai}`);
      const url = URL.createObjectURL(isi);
      const a = document.createElement('a');
      a.href = url;
      a.download = `penjualan-apotek_${this.dari}_${this.sampai}.xlsx`;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 2000);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Export gagal.'); }
    finally { this.unduh.set(false); }
  }

  protected jam(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
