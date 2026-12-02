import { Component, inject, input, signal, effect } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { Consent } from '../../core/layanan';
import { Pasien } from '../../core/model';
import { ICD10 } from '../../data/klinik-data';

interface DataResume {
  pasien: Pasien; namaFasilitas: string; tanggal: string; tiket: string; poli: string; dokter: string | null; penjamin: string;
  vital: Record<string, string> | null; soap: Record<string, string> | null; diagnosis: string | null; resep: string[]; hasilLab: string[];
  resume: { ringkasan?: string; instruksi?: string; kontrol?: string } | null; consent: Consent[];
  diagnosisTambahan?: string[]; tindakan?: string[];
}

// Resume medis rawat jalan siap cetak (dibuka dari riwayat berobat). Tombol cetak memakai dialog print browser.
@Component({
  selector: 'app-cetak-resume',
  styles: [`
    :host { display: block; background: white; color: #111; min-height: 100vh; }
    .kertas { max-width: 190mm; margin: 0 auto; padding: 16mm 14mm; font-family: "Times New Roman", serif; font-size: 11.5pt; line-height: 1.45; }
    h1 { font-size: 16pt; font-weight: bold; text-align: center; margin: 0; }
    .kop { text-align: center; border-bottom: 2px solid #111; padding-bottom: 6pt; margin-bottom: 10pt; }
    table { width: 100%; border-collapse: collapse; margin: 4pt 0 8pt; }
    td { padding: 2pt 4pt; vertical-align: top; }
    td.l { width: 32%; color: #333; }
    h2 { font-size: 12pt; font-weight: bold; margin: 10pt 0 3pt; border-bottom: 1px solid #999; }
    .ttd { margin-top: 28pt; display: flex; justify-content: flex-end; text-align: center; }
    @media print { .no-print { display: none !important; } .kertas { padding: 0; } }
  `],
  template: `
    <div class="no-print flex gap-2 justify-center p-3 bg-base-200">
      <button type="button" class="btn btn-primary btn-sm" (click)="cetak()" [disabled]="!data()">Cetak</button>
      <button type="button" class="btn btn-ghost btn-sm" (click)="tutup()">Tutup</button>
    </div>
    @if (galat()) { <p class="text-center text-error p-6">{{ galat() }}</p> }
    @if (data(); as d) {
      <div class="kertas">
        <div class="kop"><h1>{{ d.namaFasilitas }}</h1><div>RESUME MEDIS RAWAT JALAN</div></div>
        <table>
          <tr><td class="l">Nama pasien</td><td>: {{ d.pasien.nama }}</td></tr>
          <tr><td class="l">No. rekam medis / NIK</td><td>: {{ d.pasien.rm }} / {{ d.pasien.nik }}</td></tr>
          <tr><td class="l">Tanggal lahir</td><td>: {{ d.pasien.tglLahir }}@if (d.pasien.jenisKelamin) { ({{ d.pasien.jenisKelamin === 'L' ? 'Laki-laki' : 'Perempuan' }}) }</td></tr>
          <tr><td class="l">Tanggal kunjungan</td><td>: {{ d.tanggal }} · {{ d.tiket }}</td></tr>
          <tr><td class="l">Poli / dokter</td><td>: {{ d.poli }} / {{ d.dokter ?? '-' }}</td></tr>
          <tr><td class="l">Penjamin</td><td>: {{ d.penjamin }}</td></tr>
          <tr><td class="l">Alergi</td><td>: {{ d.pasien.alergi || '-' }}</td></tr>
        </table>
        @if (d.vital) {
          <h2>Tanda vital</h2>
          <p>Tensi {{ d.vital['tensi'] || '-' }} · Nadi {{ d.vital['nadi'] || '-' }} · Suhu {{ d.vital['suhu'] || '-' }} °C · Berat {{ d.vital['berat'] || '-' }} kg@if (d.vital['tinggi']) { · Tinggi {{ d.vital['tinggi'] }} cm }@if (d.vital['imt']) { · IMT {{ d.vital['imt'] }} }@if (d.vital['napas']) { · Napas {{ d.vital['napas'] }} x/mnt }@if (d.vital['spo2']) { · SpO2 {{ d.vital['spo2'] }} % }@if (d.vital['nyeri']) { · Nyeri {{ d.vital['nyeri'] }}/10 }</p>
        }
        <h2>Anamnesis dan pemeriksaan</h2>
        <p><b>S:</b> {{ d.soap?.['subjektif'] || '-' }}</p>
        <p><b>O:</b> {{ d.soap?.['objektif'] || '-' }}</p>
        <p><b>A:</b> {{ d.soap?.['asesmen'] || '-' }}</p>
        <p><b>P:</b> {{ d.soap?.['rencana'] || '-' }}</p>
        <h2>Diagnosis</h2>
        <p>{{ namaDiagnosis(d.diagnosis) }}</p>
        @for (t of d.diagnosisTambahan ?? []; track t) { <p>{{ namaDiagnosis(t) }} (tambahan)</p> }
        @if (d.tindakan?.length) { <h2>Tindakan</h2> @for (t of d.tindakan; track t) { <p>{{ t }}</p> } }
        @if (d.hasilLab.length) { <h2>Hasil penunjang</h2> @for (l of d.hasilLab; track l) { <p>{{ l }}</p> } }
        <h2>Terapi</h2>
        @for (r of d.resep; track r) { <p>{{ r }}</p> } @empty { <p>-</p> }
        @if (d.resume) {
          @if (d.resume.ringkasan) { <h2>Ringkasan</h2><p>{{ d.resume.ringkasan }}</p> }
          @if (d.resume.instruksi) { <h2>Instruksi untuk pasien</h2><p>{{ d.resume.instruksi }}</p> }
          @if (d.resume.kontrol) { <h2>Kontrol</h2><p>{{ d.resume.kontrol }}</p> }
        }
        @if (d.consent.length) {
          <h2>Informed consent</h2>
          @for (c of d.consent; track c.id) { <p>{{ c.tindakan }}: <b>{{ c.keputusan }}</b> oleh {{ c.namaPenandatangan }} ({{ c.hubungan }})</p> }
        }
        <div class="ttd"><div>Dokter pemeriksa,<br><br><br><br>( {{ d.dokter ?? '....................' }} )</div></div>
      </div>
    }
  `,
})
export class CetakResume {
  readonly id = input.required<string>();
  private readonly api = inject(Api);
  protected readonly data = signal<DataResume | null>(null);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      const id = this.id();
      this.api.get<DataResume>(`/rekam-medis/resume/${id}`)
        .then((d) => this.data.set(d))
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Resume gagal dimuat.'));
    });
  }

  protected namaDiagnosis(kode: string | null) {
    if (!kode) return '-';
    const d = ICD10.find((x) => x.kode === kode);
    return d ? `${d.kode} · ${d.nama}` : kode;
  }

  protected cetak() { window.print(); }
  protected tutup() { history.back(); }
}
