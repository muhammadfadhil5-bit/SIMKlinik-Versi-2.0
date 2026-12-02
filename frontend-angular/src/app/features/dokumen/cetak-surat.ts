import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { tanggalPanjang } from '../../core/format';
import { Pasien, SuratDokter } from '../../core/model';
import { labelIcd } from '../../data/icd10';

interface DataSurat {
  pasien: Pasien; namaFasilitas: string; alamatFasilitas: string | null; tanggal: string; tiket: string; poli: string; dokter: string | null;
  penjamin: string; vital: Record<string, string> | null; soap: Record<string, string> | null; diagnosis: string | null;
  diagnosisTambahan?: string[]; resep: string[]; tindakan?: string[]; hasilLab: string[]; surat: SuratDokter | null;
}

const JUDUL: Record<string, string> = { sakit: 'SURAT KETERANGAN SAKIT', sehat: 'SURAT KETERANGAN SEHAT', rujukan: 'SURAT RUJUKAN' };
const KODE: Record<string, string> = { sakit: 'SKS', sehat: 'SKSH', rujukan: 'RUJ' };

// Surat dokter siap cetak (A4): surat sakit, surat keterangan sehat, dan surat rujukan keluar.
// Isian surat disimpan dokter di detail kunjungan (halaman pemeriksaan), jadi bisa dicetak ulang.
@Component({
  selector: 'app-cetak-surat',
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
      <div class="kertas">
        <div class="kop"><b>{{ d.namaFasilitas }}</b>@if (d.alamatFasilitas) { <br>{{ d.alamatFasilitas }} }</div>
        <h1>{{ judul() }}</h1>
        <div class="nomor">Nomor: {{ kode() }}/{{ d.tiket }}/{{ d.tanggal }}</div>

        @switch (jenis()) {
          @case ('sakit') {
            @if (d.surat?.sakit; as s) {
              <p>Yang bertanda tangan di bawah ini, dokter pada {{ d.namaFasilitas }}, menerangkan bahwa:</p>
              <ng-container *ngTemplateOutlet="identitas" />
              <p>berdasarkan hasil pemeriksaan pada tanggal {{ tgl(d.tanggal) }}, perlu beristirahat karena sakit selama
                <b>{{ s.hari }} ({{ terbilang(s.hari) }}) hari</b>, terhitung mulai tanggal {{ tgl(s.mulai) }} sampai dengan {{ tgl(akhir(s.mulai, s.hari)) }}.</p>
              @if (s.catatan) { <p>Catatan: {{ s.catatan }}</p> }
              <p>Demikian surat keterangan ini dibuat untuk dipergunakan sebagaimana mestinya.</p>
            } @else { <p>Data surat sakit belum diisi dokter.</p> }
          }
          @case ('sehat') {
            @if (d.surat?.sehat; as s) {
              <p>Yang bertanda tangan di bawah ini, dokter pada {{ d.namaFasilitas }}, menerangkan bahwa:</p>
              <ng-container *ngTemplateOutlet="identitas" />
              <p>telah diperiksa pada tanggal {{ tgl(d.tanggal) }} dengan hasil:</p>
              <table>
                <tr><td class="l">Tinggi / berat badan</td><td>: {{ v('tinggi') }} cm / {{ v('berat') }} kg</td></tr>
                <tr><td class="l">Tekanan darah</td><td>: {{ v('tensi') }} mmHg</td></tr>
                <tr><td class="l">Nadi / suhu</td><td>: {{ v('nadi') }} x/menit / {{ v('suhu') }} °C</td></tr>
              </table>
              <p>dan dinyatakan <b>{{ s.hasil === 'SEHAT' ? 'SEHAT' : 'TIDAK SEHAT' }}</b>, untuk keperluan {{ s.keperluan }}.</p>
              @if (s.catatan) { <p>Catatan: {{ s.catatan }}</p> }
              <p>Demikian surat keterangan ini dibuat untuk dipergunakan sebagaimana mestinya.</p>
            } @else { <p>Data surat sehat belum diisi dokter.</p> }
          }
          @case ('rujukan') {
            @if (d.surat?.rujukan; as r) {
              <p>Kepada Yth.<br>Dokter {{ r.spesialis || 'spesialis' }}<br>{{ r.tujuan }}<br>di tempat</p>
              <p>Dengan hormat, mohon pemeriksaan dan penanganan lebih lanjut untuk pasien:</p>
              <ng-container *ngTemplateOutlet="identitas" />
              <table>
                <tr><td class="l">Penjamin</td><td>: {{ d.penjamin }}@if (d.pasien.noBpjs) { (No. BPJS {{ d.pasien.noBpjs }}) }</td></tr>
                <tr><td class="l">Alergi</td><td>: {{ d.pasien.alergi || '-' }}</td></tr>
                <tr><td class="l">Anamnesis</td><td>: {{ d.soap?.['subjektif'] || '-' }}</td></tr>
                <tr><td class="l">Pemeriksaan</td><td>: {{ d.soap?.['objektif'] || '-' }}<br>Tensi {{ v('tensi') }}, nadi {{ v('nadi') }}, suhu {{ v('suhu') }} °C@if (d.vital?.['spo2']) {, SpO2 {{ d.vital!['spo2'] }} % }</td></tr>
                @if (d.hasilLab.length) { <tr><td class="l">Hasil penunjang</td><td>: {{ d.hasilLab.join('; ') }}</td></tr> }
                <tr><td class="l">Diagnosis</td><td>: {{ icd(d.diagnosis) }}@for (t of d.diagnosisTambahan ?? []; track t) {<br>&nbsp; {{ icd(t) }} }</td></tr>
                <tr><td class="l">Terapi yang diberikan</td><td>: {{ terapi(d) }}</td></tr>
                <tr><td class="l">Alasan dirujuk</td><td>: {{ r.alasan }}</td></tr>
                @if (r.kondisi) { <tr><td class="l">Kondisi saat dirujuk</td><td>: {{ r.kondisi }}</td></tr> }
              </table>
              <p>Atas perhatian dan kerja samanya, kami ucapkan terima kasih.</p>
            } @else { <p>Data rujukan belum diisi dokter.</p> }
          }
        }

        <ng-template #identitas>
          <table>
            <tr><td class="l">Nama</td><td>: <b>{{ d.pasien.nama }}</b></td></tr>
            <tr><td class="l">No. rekam medis</td><td>: {{ d.pasien.rm }}</td></tr>
            <tr><td class="l">Tanggal lahir / umur</td><td>: {{ tgl(d.pasien.tglLahir) }} / {{ umur(d.pasien.tglLahir) }} tahun</td></tr>
            @if (d.pasien.jenisKelamin) { <tr><td class="l">Jenis kelamin</td><td>: {{ d.pasien.jenisKelamin === 'L' ? 'Laki-laki' : 'Perempuan' }}</td></tr> }
            @if (d.pasien.alamat) { <tr><td class="l">Alamat</td><td>: {{ d.pasien.alamat }}</td></tr> }
          </table>
        </ng-template>

        <div class="ttd"><div>{{ tgl(d.tanggal) }}<br>Dokter pemeriksa,<br><br><br><br>( {{ d.dokter ?? '....................' }} )</div></div>
      </div>
    }
  `,
  imports: [NgTemplateOutlet],
})
export class CetakSurat {
  readonly id = input.required<string>();
  readonly jenis = input.required<string>();
  private readonly api = inject(Api);
  protected readonly data = signal<DataSurat | null>(null);
  protected readonly galat = signal('');
  protected readonly judul = computed(() => JUDUL[this.jenis()] ?? 'SURAT KETERANGAN');
  protected readonly kode = computed(() => KODE[this.jenis()] ?? 'SK');

  constructor() {
    effect(() => {
      this.api.get<DataSurat>(`/rekam-medis/resume/${this.id()}`)
        .then((d) => this.data.set(d))
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Data surat gagal dimuat.'));
    });
  }

  protected tgl(iso: string) { return tanggalPanjang(iso).replace(/^[A-Za-z]+, /, ''); }
  protected icd(kode: string | null | undefined) { return kode ? labelIcd(kode) : '-'; }
  protected v(kunci: string) { return this.data()?.vital?.[kunci] || '-'; }

  protected umur(lahir: string) {
    const l = new Date(`${lahir}T00:00:00`), t = new Date(`${this.data()!.tanggal}T00:00:00`);
    return t.getFullYear() - l.getFullYear() - (t < new Date(t.getFullYear(), l.getMonth(), l.getDate()) ? 1 : 0);
  }

  /** Tanggal terakhir istirahat: mulai + (hari - 1). */
  protected akhir(mulai: string, hari: number) {
    const d = new Date(`${mulai}T00:00:00`);
    d.setDate(d.getDate() + hari - 1);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  }

  protected terapi(d: DataSurat) {
    const isi = [...(d.tindakan ?? []), ...d.resep];
    return isi.length ? isi.join('; ') : '-';
  }

  /** Angka 1–30 dalam huruf, untuk lama istirahat di surat sakit. */
  protected terbilang(n: number): string {
    const satuan = ['', 'satu', 'dua', 'tiga', 'empat', 'lima', 'enam', 'tujuh', 'delapan', 'sembilan', 'sepuluh', 'sebelas'];
    if (n < 12) return satuan[n];
    if (n < 20) return `${satuan[n - 10]} belas`;
    return `${satuan[Math.floor(n / 10)]} puluh${n % 10 ? ' ' + satuan[n % 10] : ''}`;
  }

  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}

