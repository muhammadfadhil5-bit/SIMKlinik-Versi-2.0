import { Component, effect, inject, input, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { tanggalPanjang } from '../../core/format';
import { Rujukan } from '../../shared/rujukan';

interface DataCetak { rujukan: Rujukan; namaFasilitas: string; alamatFasilitas: string | null; teleponFasilitas: string | null }

// Surat rujukan keluar (A4), dari alur rujukan: dokter mengajukan → pendaftaran mengonfirmasi & memfinalkan → dicetak di pendaftaran.
// Server hanya memberi data cetak untuk rujukan berstatus Final / Dicetak.
@Component({
  selector: 'app-cetak-rujukan',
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
      @let r = d.rujukan;
      <div class="kertas">
        <div class="kop"><b>{{ d.namaFasilitas }}</b>@if (d.alamatFasilitas) { <br>{{ d.alamatFasilitas }} }@if (d.teleponFasilitas) { · Telp. {{ d.teleponFasilitas }} }</div>
        <h1>SURAT RUJUKAN</h1>
        <div class="nomor">Nomor: {{ r.nomor }}@if (r.noRujukanBpjs) { <br>No. rujukan BPJS: {{ r.noRujukanBpjs }} (simulasi) }</div>
        <p>Kepada Yth.<br>Dokter {{ r.poliTujuan || 'spesialis' }}<br>{{ r.faskesTujuan }}<br>di tempat</p>
        <p>Dengan hormat, mohon pemeriksaan dan penanganan lebih lanjut untuk pasien:</p>
        <table>
          <tr><td class="l">Nama</td><td>: <b>{{ r.namaPasien }}</b></td></tr>
          <tr><td class="l">No. rekam medis</td><td>: {{ r.rm }}</td></tr>
          @if (r.tanggalLahir) { <tr><td class="l">Tanggal lahir</td><td>: {{ tgl(r.tanggalLahir) }}</td></tr> }
          @if (r.jenisKelamin) { <tr><td class="l">Jenis kelamin</td><td>: {{ r.jenisKelamin === 'L' ? 'Laki-laki' : 'Perempuan' }}</td></tr> }
          @if (r.alamat) { <tr><td class="l">Alamat</td><td>: {{ r.alamat }}</td></tr> }
          <tr><td class="l">Penjamin</td><td>: {{ r.penjamin }}@if (r.noKartu) { (No. {{ r.noKartu }}) }</td></tr>
          <tr><td class="l">Diagnosis</td><td>: {{ r.diagnosis }}</td></tr>
          @if (r.ringkasanKlinis) { <tr><td class="l">Ringkasan klinis</td><td>: {{ r.ringkasanKlinis }}</td></tr> }
          <tr><td class="l">Terapi yang diberikan</td><td>: {{ r.terapiDiberikan || '-' }}</td></tr>
          <tr><td class="l">Alasan dirujuk</td><td>: {{ r.alasan }}</td></tr>
          @if (r.kondisi) { <tr><td class="l">Kondisi saat dirujuk</td><td>: {{ r.kondisi }}</td></tr> }
          @if (r.tanggalRencana) { <tr><td class="l">Tanggal rujukan</td><td>: {{ tgl(r.tanggalRencana) }}</td></tr> }
        </table>
        <p>Atas perhatian dan kerja samanya, kami ucapkan terima kasih.</p>
        <div class="ttd"><div>{{ tgl(r.tanggalKunjungan) }}<br>Dokter pemeriksa,<br><br><br><br>( {{ r.dokterNama }} )</div></div>
      </div>
    }
  `,
})
export class CetakRujukan {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  protected readonly data = signal<DataCetak | null>(null);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      this.api.get<DataCetak>(`/rujukan/${this.id()}/cetak`).then((d) => this.data.set(d))
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Data rujukan gagal dimuat.'));
    });
  }

  protected tgl(iso: string) { return tanggalPanjang(iso).replace(/^[A-Za-z]+, /, ''); }
  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
