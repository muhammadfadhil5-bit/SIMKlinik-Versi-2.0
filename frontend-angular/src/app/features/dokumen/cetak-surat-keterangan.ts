import { Component, effect, inject, input, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { tanggalPanjang } from '../../core/format';
import { SuratKeterangan } from '../../shared/surat-keterangan';

interface DataCetak {
  surat: SuratKeterangan; namaFasilitas: string; alamatFasilitas: string | null;
  vital: { tinggi: string | null; berat: string | null; tensi: string | null; nadi: string | null; suhu: string | null };
}

// Surat sakit / surat sehat (A4), dicetak di pendaftaran dari surat yang diajukan dokter.
@Component({
  selector: 'app-cetak-surat-keterangan',
  styles: [`
    :host { display: block; background: white; color: #111; min-height: 100vh; }
    .kertas { max-width: 190mm; margin: 0 auto; padding: 16mm 16mm; font-family: "Times New Roman", serif; font-size: 12pt; line-height: 1.55; }
    .kop { text-align: center; border-bottom: 3px double #111; padding-bottom: 6pt; margin-bottom: 14pt; }
    .kop b { font-size: 16pt; }
    h1 { font-size: 13pt; font-weight: bold; text-align: center; text-decoration: underline; margin: 0; }
    .nomor { text-align: center; margin-bottom: 14pt; }
    table { border-collapse: collapse; margin: 4pt 0 8pt 16pt; }
    td { padding: 1pt 4pt; vertical-align: top; }
    td.l { width: 150pt; }
    p { margin: 6pt 0; text-align: justify; }
    .ttd { margin-top: 30pt; display: flex; justify-content: flex-end; text-align: center; }
    @media print { .no-print { display: none !important; } .kertas { padding: 0; } @page { size: A4; margin: 18mm 16mm; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Kembali</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as d) {
      @let s = d.surat;
      <div class="kertas">
        <div class="kop"><b>{{ d.namaFasilitas }}</b>@if (d.alamatFasilitas) { <br>{{ d.alamatFasilitas }} }</div>
        <h1>{{ s.jenis === 'SAKIT' ? 'SURAT KETERANGAN SAKIT' : 'SURAT KETERANGAN SEHAT' }}</h1>
        <div class="nomor">Nomor: {{ s.nomor }}</div>
        <p>Yang bertanda tangan di bawah ini, dokter pada {{ d.namaFasilitas }}, menerangkan bahwa:</p>
        <table>
          <tr><td class="l">Nama</td><td>: <b>{{ s.namaPasien }}</b></td></tr>
          <tr><td class="l">No. rekam medis</td><td>: {{ s.rm }}</td></tr>
          @if (s.tanggalLahir) { <tr><td class="l">Tanggal lahir / umur</td><td>: {{ tgl(s.tanggalLahir) }} / {{ umur(s.tanggalLahir, s.tanggalKunjungan) }} tahun</td></tr> }
          @if (s.jenisKelamin) { <tr><td class="l">Jenis kelamin</td><td>: {{ s.jenisKelamin === 'L' ? 'Laki-laki' : 'Perempuan' }}</td></tr> }
          @if (s.alamat) { <tr><td class="l">Alamat</td><td>: {{ s.alamat }}</td></tr> }
        </table>
        @if (s.jenis === 'SAKIT') {
          <p>berdasarkan hasil pemeriksaan pada tanggal {{ tgl(s.tanggalKunjungan) }}, perlu beristirahat karena sakit selama
            <b>{{ s.lamaHari }} ({{ terbilang(s.lamaHari) }}) hari</b>, terhitung mulai tanggal {{ tgl(s.mulaiIstirahat!) }} sampai dengan {{ tgl(akhir(s.mulaiIstirahat!, s.lamaHari)) }}.</p>
        } @else {
          <p>telah diperiksa pada tanggal {{ tgl(s.tanggalKunjungan) }} dengan hasil:</p>
          <table>
            <tr><td class="l">Tinggi / berat badan</td><td>: {{ d.vital.tinggi || '-' }} cm / {{ d.vital.berat || '-' }} kg</td></tr>
            <tr><td class="l">Tekanan darah</td><td>: {{ d.vital.tensi || '-' }} mmHg</td></tr>
            <tr><td class="l">Nadi / suhu</td><td>: {{ d.vital.nadi || '-' }} x/menit / {{ d.vital.suhu || '-' }} °C</td></tr>
          </table>
          <p>dan dinyatakan <b>{{ s.hasil === 'SEHAT' ? 'SEHAT' : 'TIDAK SEHAT' }}</b>, untuk keperluan {{ s.keperluan }}.</p>
        }
        @if (s.catatan) { <p>Catatan: {{ s.catatan }}</p> }
        <p>Demikian surat keterangan ini dibuat untuk dipergunakan sebagaimana mestinya.</p>
        <div class="ttd"><div>{{ tgl(s.tanggalKunjungan) }}<br>Dokter pemeriksa,<br><br><br><br>( {{ s.dokterNama }} )</div></div>
      </div>
    }
  `,
})
export class CetakSuratKeterangan {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  protected readonly data = signal<DataCetak | null>(null);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      this.api.get<DataCetak>(`/surat-keterangan/${this.id()}/cetak`).then((d) => this.data.set(d))
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Data surat gagal dimuat.'));
    });
  }

  protected tgl(iso: string) { return tanggalPanjang(iso).replace(/^[A-Za-z]+, /, ''); }
  protected umur(lahir: string, pada: string) {
    const l = new Date(`${lahir}T00:00:00`), t = new Date(`${pada}T00:00:00`);
    return t.getFullYear() - l.getFullYear() - (t < new Date(t.getFullYear(), l.getMonth(), l.getDate()) ? 1 : 0);
  }
  protected akhir(mulai: string, hari: number) {
    const d = new Date(`${mulai}T00:00:00`);
    d.setDate(d.getDate() + hari - 1);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }
  protected terbilang(n: number): string {
    const satuan = ['', 'satu', 'dua', 'tiga', 'empat', 'lima', 'enam', 'tujuh', 'delapan', 'sembilan', 'sepuluh', 'sebelas'];
    if (n < 12) return satuan[n];
    if (n < 20) return `${satuan[n - 10]} belas`;
    return `${satuan[Math.floor(n / 10)]} puluh${n % 10 ? ' ' + satuan[n % 10] : ''}`;
  }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
