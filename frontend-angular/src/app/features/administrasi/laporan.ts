import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { isoLokal, rupiah } from '../../core/format';
import { labelIcd } from '../../data/icd10';
import { PageHeader } from '../../shared/ui';

interface Laporan {
  dari: string; sampai: string;
  ringkasan: { kunjunganRawatJalan: number; selesai: number; batal: number; tidakDatang: number; online: number; loket: number; pasienBaru: number; igd: number; rawatInapMasuk: number };
  pendapatan: { konsultasi: number; tindakan: number; lab: number; obat: number; rawatJalan: number; igd: number; rawatInap: number; totalLayanan: number; uangDiterima: number; ditanggungBpjs: number };
  harian: { tanggal: string; kunjungan: number; igd: number; uangDiterima: number }[];
  perPenjamin: { label: string; jumlah: number }[];
  diagnosis: { kode: string; jumlah: number }[];
  perDokter: { dokter: string; poli: string; pasien: number; selesai: number; nilaiLayanan: number; rataMenitTunggu: number | null; rataMenitPeriksa: number | null }[];
  perPoli: { poli: string; kunjungan: number; selesai: number; nilaiLayanan: number }[];
  bpjs: { kunjunganRawatJalan: number; igd: number; rawatInap: number; nilaiLayanan: number; rujukanKeluar: number };
  kelompokUmur: string[];
  penyakit: { kode: string; laki: Record<string, number>; perempuan: Record<string, number>; total: number }[];
}
type Tab = 'ringkasan' | 'penyakit' | 'kinerja' | 'bpjs';

// Laporan kepala klinik per periode (data server lokal klinik ini). Bisa dicetak lewat tombol Cetak.
@Component({
  selector: 'app-laporan',
  imports: [FormsModule, PageHeader],
  styles: [`@media print { .no-print { display: none !important; } }`],
  template: `
    <app-page-header judul="Laporan Klinik" sub="Kunjungan, pendapatan, diagnosis, kinerja dokter dan poli, BPJS, dan laporan penyakit per periode." />

    <section class="no-print bg-base-100 border border-base-300 rounded-box p-4 flex flex-wrap items-end gap-2 mb-4">
      <label class="block"><span class="block text-xs font-semibold mb-1">Dari</span><input type="date" class="input input-sm" name="dari" [(ngModel)]="dari" /></label>
      <label class="block"><span class="block text-xs font-semibold mb-1">Sampai</span><input type="date" class="input input-sm" name="sampai" [(ngModel)]="sampai" /></label>
      <button type="button" class="btn btn-sm btn-primary" [disabled]="memuat()" (click)="muat()">{{ memuat() ? 'Memuat...' : 'Tampilkan' }}</button>
      <div class="join ml-auto">
        <button type="button" class="btn btn-sm join-item" (click)="cepat(0)">Hari ini</button>
        <button type="button" class="btn btn-sm join-item" (click)="cepat(6)">7 hari</button>
        <button type="button" class="btn btn-sm join-item" (click)="bulanIni()">Bulan ini</button>
      </div>
      <button type="button" class="btn btn-sm btn-ghost" [disabled]="!data()" (click)="cetak()">Cetak</button>
    </section>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @if (data(); as d) {
      <p class="text-sm text-base-content/70 mb-3">Periode {{ tgl(d.dari) }} sampai {{ tgl(d.sampai) }}</p>
      <div role="tablist" class="tabs tabs-box tabs-sm mb-4 no-print w-fit">
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'ringkasan'" (click)="tab.set('ringkasan')">Ringkasan</button>
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'penyakit'" (click)="tab.set('penyakit')">Diagnosis & penyakit</button>
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'kinerja'" (click)="tab.set('kinerja')">Dokter & poli</button>
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === 'bpjs'" (click)="tab.set('bpjs')">BPJS</button>
      </div>

      @switch (tab()) {
        @case ('ringkasan') {
          <div class="grid gap-3 grid-cols-2 lg:grid-cols-4">
            @for (s of kartu(); track s.label) {
              <section class="bg-base-100 border border-base-300 rounded-box p-4">
                <p class="text-sm text-base-content/70">{{ s.label }}</p>
                <p class="text-2xl font-extrabold tabular-nums mt-1">{{ s.nilai }}</p>
                @if (s.ket) { <p class="text-xs text-base-content/60 mt-1">{{ s.ket }}</p> }
              </section>
            }
          </div>
          <div class="grid gap-4 lg:grid-cols-2 mt-4">
            <section class="bg-base-100 border border-base-300 rounded-box p-4">
              <h2 class="font-extrabold mb-2">Pendapatan</h2>
              <table class="table table-sm">
                <tbody>
                  <tr><td>Konsultasi</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.konsultasi) }}</td></tr>
                  <tr><td>Tindakan</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.tindakan) }}</td></tr>
                  <tr><td>Laboratorium</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.lab) }}</td></tr>
                  <tr><td>Obat rawat jalan</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.obat) }}</td></tr>
                  <tr class="font-semibold"><td>Rawat jalan</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.rawatJalan) }}</td></tr>
                  <tr><td>IGD (jasa + obat)</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.igd) }}</td></tr>
                  <tr><td>Rawat inap (pulang di periode ini)</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.rawatInap) }}</td></tr>
                  <tr class="font-extrabold"><td>Total nilai layanan</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.totalLayanan) }}</td></tr>
                  <tr><td>Ditanggung BPJS</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.ditanggungBpjs) }}</td></tr>
                  <tr class="font-extrabold text-primary"><td>Uang diterima kasir</td><td class="text-right tabular-nums">{{ rp(d.pendapatan.uangDiterima) }}</td></tr>
                </tbody>
              </table>
            </section>
            <section class="bg-base-100 border border-base-300 rounded-box p-4">
              <h2 class="font-extrabold mb-2">Kunjungan per hari</h2>
              <ul class="space-y-1 text-xs max-h-80 overflow-y-auto">
                @for (h of d.harian; track h.tanggal) {
                  <li class="grid grid-cols-[70px_1fr_40px] items-center gap-2">
                    <span class="tabular-nums">{{ tglPendek(h.tanggal) }}</span>
                    <span class="h-3 rounded bg-primary/70" [style.width.%]="persen(h.kunjungan + h.igd)" [attr.aria-label]="(h.kunjungan + h.igd) + ' kunjungan'"></span>
                    <span class="tabular-nums text-right">{{ h.kunjungan + h.igd }}</span>
                  </li>
                }
              </ul>
              <h3 class="font-bold mt-4 mb-1 text-sm">Per penjamin (rawat jalan)</h3>
              @for (p of d.perPenjamin; track p.label) { <p class="text-sm flex justify-between"><span>{{ p.label }}</span><b class="tabular-nums">{{ p.jumlah }}</b></p> }
            </section>
          </div>
        }
        @case ('penyakit') {
          <section class="bg-base-100 border border-base-300 rounded-box p-4">
            <h2 class="font-extrabold mb-2">10 diagnosis terbanyak</h2>
            <ol class="text-sm space-y-1 list-decimal ml-5">
              @for (x of d.diagnosis; track x.kode) { <li class="flex justify-between gap-3"><span>{{ label(x.kode) }}</span><b class="tabular-nums">{{ x.jumlah }}</b></li> }
              @empty { <li class="list-none -ml-5 text-base-content/60">Belum ada diagnosis di periode ini.</li> }
            </ol>
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box mt-4 overflow-hidden">
            <h2 class="font-extrabold px-4 pt-4">Laporan penyakit (format LB1 sederhana)</h2>
            <p class="text-xs text-base-content/60 px-4 pb-2">Jumlah kasus rawat jalan dan IGD per kode ICD-10, jenis kelamin, dan kelompok umur. Sesuaikan dengan format dinas kesehatan setempat.</p>
            <div class="overflow-x-auto">
              <table class="table table-xs">
                <thead>
                  <tr><th rowspan="2">Diagnosis</th><th [attr.colspan]="d.kelompokUmur.length" class="text-center">Laki-laki</th><th [attr.colspan]="d.kelompokUmur.length" class="text-center">Perempuan</th><th rowspan="2" class="text-right">Total</th></tr>
                  <tr>@for (u of d.kelompokUmur; track u) { <th class="text-right">{{ u }}</th> }@for (u of d.kelompokUmur; track u) { <th class="text-right">{{ u }}</th> }</tr>
                </thead>
                <tbody>
                  @for (p of d.penyakit; track p.kode) {
                    <tr>
                      <td class="whitespace-nowrap">{{ label(p.kode) }}</td>
                      @for (u of d.kelompokUmur; track u) { <td class="text-right tabular-nums">{{ p.laki[u] || '' }}</td> }
                      @for (u of d.kelompokUmur; track u) { <td class="text-right tabular-nums">{{ p.perempuan[u] || '' }}</td> }
                      <td class="text-right tabular-nums font-bold">{{ p.total }}</td>
                    </tr>
                  } @empty { <tr><td [attr.colspan]="2 + d.kelompokUmur.length * 2" class="text-center text-base-content/60 py-4">Belum ada kasus.</td></tr> }
                </tbody>
              </table>
            </div>
            <p class="text-xs text-base-content/60 p-4">Kasus tanpa jenis kelamin tercatat hanya masuk ke kolom total.</p>
          </section>
        }
        @case ('kinerja') {
          <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
            <h2 class="font-extrabold px-4 pt-4 pb-2">Per dokter (rawat jalan)</h2>
            <div class="overflow-x-auto">
              <table class="table table-sm">
                <thead><tr><th>Dokter</th><th>Poli</th><th class="text-right">Pasien</th><th class="text-right">Selesai</th><th class="text-right">Nilai layanan</th><th class="text-right">Rata-rata tunggu</th><th class="text-right">Rata-rata periksa</th></tr></thead>
                <tbody>
                  @for (x of d.perDokter; track x.dokter + x.poli) {
                    <tr><td class="font-semibold">{{ x.dokter }}</td><td>{{ x.poli }}</td><td class="text-right tabular-nums">{{ x.pasien }}</td><td class="text-right tabular-nums">{{ x.selesai }}</td>
                      <td class="text-right tabular-nums">{{ rp(x.nilaiLayanan) }}</td><td class="text-right tabular-nums">{{ menit(x.rataMenitTunggu) }}</td><td class="text-right tabular-nums">{{ menit(x.rataMenitPeriksa) }}</td></tr>
                  } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-4">Belum ada kunjungan.</td></tr> }
                </tbody>
              </table>
            </div>
            <p class="text-xs text-base-content/60 px-4 pb-3">Tunggu: dari pasien hadir sampai mulai diperiksa (termasuk triage). Periksa: dari mulai diperiksa sampai diteruskan ke kasir (termasuk menunggu hasil lab).</p>
          </section>
          <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden mt-4">
            <h2 class="font-extrabold px-4 pt-4 pb-2">Per poli</h2>
            <table class="table table-sm">
              <thead><tr><th>Poli</th><th class="text-right">Kunjungan</th><th class="text-right">Selesai</th><th class="text-right">Nilai layanan</th></tr></thead>
              <tbody>
                @for (x of d.perPoli; track x.poli) {
                  <tr><td class="font-semibold">{{ x.poli }}</td><td class="text-right tabular-nums">{{ x.kunjungan }}</td><td class="text-right tabular-nums">{{ x.selesai }}</td><td class="text-right tabular-nums">{{ rp(x.nilaiLayanan) }}</td></tr>
                }
              </tbody>
            </table>
          </section>
        }
        @case ('bpjs') {
          <div class="grid gap-3 grid-cols-2 lg:grid-cols-5">
            <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Kunjungan rawat jalan</p><p class="text-2xl font-extrabold tabular-nums">{{ d.bpjs.kunjunganRawatJalan }}</p></section>
            <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Kunjungan IGD</p><p class="text-2xl font-extrabold tabular-nums">{{ d.bpjs.igd }}</p></section>
            <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Masuk rawat inap</p><p class="text-2xl font-extrabold tabular-nums">{{ d.bpjs.rawatInap }}</p></section>
            <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Rujukan keluar</p><p class="text-2xl font-extrabold tabular-nums">{{ d.bpjs.rujukanKeluar }}</p></section>
            <section class="bg-base-100 border border-base-300 rounded-box p-4"><p class="text-sm text-base-content/70">Nilai layanan BPJS</p><p class="text-xl font-extrabold tabular-nums">{{ rp(d.bpjs.nilaiLayanan) }}</p></section>
          </div>
          <p class="text-xs text-base-content/60 mt-3">Rekap internal klinik. Klaim resmi ke BPJS tetap melalui aplikasi BPJS (belum terhubung; bridging masih simulasi).
            Rasio rujukan: {{ d.bpjs.kunjunganRawatJalan ? (d.bpjs.rujukanKeluar / d.bpjs.kunjunganRawatJalan * 100).toFixed(1) : '0' }}% dari kunjungan rawat jalan BPJS.</p>
        }
      }
    } @else if (memuat()) {
      <span class="loading loading-spinner text-primary"></span>
    }
  `,
})
export class LaporanKlinik {
  private readonly api = inject(Api);
  protected readonly rp = rupiah;
  protected readonly data = signal<Laporan | null>(null);
  protected readonly memuat = signal(false);
  protected readonly galat = signal('');
  protected readonly tab = signal<Tab>('ringkasan');
  protected dari = '';
  protected sampai = '';

  protected readonly kartu = computed(() => {
    const d = this.data();
    if (!d) return [];
    const r = d.ringkasan;
    return [
      { label: 'Kunjungan rawat jalan', nilai: r.kunjunganRawatJalan, ket: `${r.online} booking online · ${r.loket} loket` },
      { label: 'Selesai dilayani', nilai: r.selesai, ket: `${r.batal} batal · ${r.tidakDatang} tidak datang` },
      { label: 'Pasien baru', nilai: r.pasienBaru, ket: '' },
      { label: 'IGD / masuk rawat inap', nilai: `${r.igd} / ${r.rawatInapMasuk}`, ket: '' },
    ];
  });
  private readonly puncak = computed(() => Math.max(1, ...(this.data()?.harian ?? []).map((h) => h.kunjungan + h.igd)));

  constructor() { this.bulanIni(); }

  protected cepat(mundurHari: number) {
    const akhir = new Date();
    const awal = new Date();
    awal.setDate(akhir.getDate() - mundurHari);
    this.dari = isoLokal(awal);
    this.sampai = isoLokal(akhir);
    this.muat();
  }

  protected bulanIni() {
    const kini = new Date();
    this.dari = isoLokal(new Date(kini.getFullYear(), kini.getMonth(), 1));
    this.sampai = isoLokal(kini);
    this.muat();
  }

  protected async muat() {
    this.memuat.set(true);
    this.galat.set('');
    try { this.data.set(await this.api.get<Laporan>(`/laporan/klinik?dari=${this.dari}&sampai=${this.sampai}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Laporan gagal dimuat.'); }
    finally { this.memuat.set(false); }
  }

  protected persen(n: number) { return Math.round((n / this.puncak()) * 100); }
  protected label(kode: string) { return labelIcd(kode); }
  protected menit(m: number | null) { return m === null ? '-' : `${m} mnt`; }
  protected tgl(iso: string) { return new Date(`${iso}T00:00:00`).toLocaleDateString('id-ID', { day: 'numeric', month: 'long', year: 'numeric' }); }
  protected tglPendek(iso: string) { return new Date(`${iso}T00:00:00`).toLocaleDateString('id-ID', { day: '2-digit', month: 'short' }); }
  protected cetak() { window.print(); }
}
