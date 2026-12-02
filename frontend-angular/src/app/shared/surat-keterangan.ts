import { Component, DestroyRef, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api';
import { Klinik } from '../core/klinik';
import { BADGE_RUJUKAN, LABEL_RUJUKAN, RiwayatRujukan, RiwayatRujukanView, StatusRujukan } from './rujukan';

export interface SuratKeterangan {
  id: number; nomor: string; jenis: 'SAKIT' | 'SEHAT'; kunjunganId: number; nomorAntrean: string; poli: string; tanggalKunjungan: string; pasienId: number;
  namaPasien: string; rm: string; jenisKelamin: string | null; tanggalLahir: string | null; alamat: string | null; noHp: string | null; status: StatusRujukan;
  diagnosis: string | null; mulaiIstirahat: string | null; lamaHari: number; keperluan: string | null; hasil: 'SEHAT' | 'TIDAK_SEHAT' | null; catatan: string | null;
  dokterNama: string; diajukanPada: string; catatanKembali: string | null; dikembalikanOleh: string | null; dipanggilPada: string | null;
  dicetakOleh: string | null; dicetakPada: string | null; jumlahCetak: number; alasanBatal: string | null; riwayat: RiwayatRujukan[] | null;
}
export const JUDUL_SURAT = { SAKIT: 'Surat sakit', SEHAT: 'Surat sehat' } as const;
const jamTgl = (iso: string | null) => (iso ? new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) : '-');

/**
 * Surat sakit & sehat di Pendaftaran: dokter mengajukan dari Pemeriksaan → petugas memanggil pasien → cetak.
 * Isi surat hanya dibaca; bila salah, kembalikan ke dokter dengan catatan.
 */
@Component({
  selector: 'app-surat-pendaftaran',
  imports: [RiwayatRujukanView],
  template: `
    <section class="bg-base-100 border border-base-300 rounded-box mb-4">
      <button type="button" class="w-full flex items-center justify-between px-4 py-3 cursor-pointer" (click)="buka.set(!buka())">
        <span class="font-extrabold">Surat sakit & surat sehat
          @if (ringkas().baru) { <span class="badge badge-warning ml-2">{{ ringkas().baru }} baru dari dokter</span> }
          @if (ringkas().dikembalikan) { <span class="badge badge-ghost ml-1">{{ ringkas().dikembalikan }} di dokter</span> }
        </span>
        <span class="text-sm">{{ buka() ? '▲' : '▼' }}</span>
      </button>
      @if (buka()) {
        <div class="grid lg:grid-cols-[300px_minmax(0,1fr)] gap-4 border-t border-base-300 p-4">
          <ul class="space-y-1 max-h-96 overflow-y-auto">
            @for (s of daftar(); track s.id) {
              <li><button type="button" class="w-full text-left rounded border p-2 text-sm cursor-pointer" (click)="pilih(s.id)"
                [class]="terpilih()?.id === s.id ? 'border-primary bg-primary/10' : 'border-base-300 hover:bg-base-200'">
                <span class="badge badge-xs" [class]="badge[s.status]">{{ s.status === 'DIAJUKAN' ? 'Menunggu cetak' : label[s.status] }}</span>
                <b> {{ s.namaPasien }}</b><span class="block text-xs text-base-content/70">{{ judul[s.jenis] }} · {{ s.nomor }} · {{ jam(s.diajukanPada) }}</span></button></li>
            } @empty { <li class="text-sm text-base-content/60">Belum ada surat.</li> }
          </ul>
          @if (terpilih(); as s) {
            <div class="text-sm">
              <p class="text-lg font-extrabold">{{ judul[s.jenis] }} · {{ s.namaPasien }} <span class="badge" [class]="badge[s.status]">{{ label[s.status] }}</span></p>
              <p class="text-base-content/70">{{ s.nomor }} · {{ s.rm }} · {{ s.poli }} {{ s.nomorAntrean }} · {{ s.tanggalKunjungan }} · HP {{ s.noHp || '-' }}</p>
              <div class="rounded-box bg-base-200 p-3 mt-3">
                <p class="font-bold">Isi surat (dokter {{ s.dokterNama }}) <span class="font-normal text-xs text-base-content/60">· hanya dokter yang bisa mengubah</span></p>
                @if (s.jenis === 'SAKIT') { <p>Istirahat <b>{{ s.lamaHari }} hari</b> mulai {{ s.mulaiIstirahat }}</p> }
                @else { <p>Keperluan: {{ s.keperluan }} · Hasil: <b>{{ s.hasil === 'SEHAT' ? 'Sehat' : 'Tidak sehat' }}</b></p> }
                @if (s.catatan) { <p>Catatan: {{ s.catatan }}</p> }
              </div>
              @if (s.status === 'DIKEMBALIKAN') { <p class="text-error mt-2">Dikembalikan ke dokter: {{ s.catatanKembali }}</p> }
              @if (s.status === 'DIBATALKAN') { <p class="text-error mt-2">Dibatalkan: {{ s.alasanBatal }}</p> }
              <div class="flex flex-wrap gap-2 mt-3">
                @if (s.status === 'DIAJUKAN') {
                  <button type="button" class="btn btn-sm btn-secondary" [disabled]="proses()" (click)="aksi(s, 'panggil', 'Pasien dipanggil.')">{{ s.dipanggilPada ? 'Panggil lagi' : 'Panggil pasien' }}</button>
                  @if (s.dipanggilPada) { <span class="self-center text-xs text-base-content/70">Dipanggil {{ jam(s.dipanggilPada) }}</span> }
                  <span class="flex-1"></span>
                  <button type="button" class="btn btn-sm btn-ghost" [disabled]="proses()" (click)="kembalikan(s)">Kembalikan ke dokter</button>
                }
                @if (s.status === 'DIAJUKAN' || s.status === 'DICETAK') {
                  <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="cetak(s)">{{ s.status === 'DICETAK' ? 'Cetak ulang' : 'Cetak surat' }}</button>
                }
                @if (s.status === 'DIAJUKAN' || s.status === 'DIKEMBALIKAN') {
                  <button type="button" class="btn btn-sm btn-ghost text-error" [disabled]="proses()" (click)="batal(s)">Batalkan</button>
                }
              </div>
              @if (galat()) { <p role="alert" class="text-error font-semibold mt-2">{{ galat() }}</p> }
              <app-riwayat-rujukan [riwayat]="s.riwayat ?? []" />
            </div>
          } @else { <p class="text-sm text-base-content/60">Pilih surat di daftar.</p> }
        </div>
      }
    </section>
  `,
})
export class SuratPendaftaran {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly klinik = inject(Klinik);
  protected readonly label = LABEL_RUJUKAN;
  protected readonly badge = BADGE_RUJUKAN;
  protected readonly judul = JUDUL_SURAT;
  protected readonly jam = jamTgl;
  protected readonly ringkas = signal({ baru: 0, dikembalikan: 0 });
  protected readonly daftar = signal<SuratKeterangan[]>([]);
  protected readonly terpilih = signal<SuratKeterangan | null>(null);
  protected readonly buka = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try {
      const [r, d] = await Promise.all([this.api.get<{ baru: number; dikembalikan: number }>('/surat-keterangan/ringkas'), this.api.get<SuratKeterangan[]>('/surat-keterangan')]);
      if (r.baru > this.ringkas().baru) this.buka.set(true);   // surat baru dari dokter: langsung terlihat
      this.ringkas.set(r); this.daftar.set(d);
    } catch { /* biarkan */ }
  }

  protected async pilih(id: number) {
    this.galat.set('');
    try { this.terpilih.set(await this.api.get<SuratKeterangan>(`/surat-keterangan/${id}`)); } catch { /* biarkan */ }
  }

  protected aksi(s: SuratKeterangan, jalur: string, pesan: string) { return this.jalankan(() => this.api.post<SuratKeterangan>(`/surat-keterangan/${s.id}/${jalur}`, {}), pesan); }

  protected kembalikan(s: SuratKeterangan) {
    const catatan = prompt('Catatan untuk dokter (yang perlu diperbaiki):');
    if (!catatan?.trim()) return;
    return this.jalankan(() => this.api.post<SuratKeterangan>(`/surat-keterangan/${s.id}/kembalikan`, { catatan }), 'Surat dikembalikan ke dokter.');
  }

  protected batal(s: SuratKeterangan) {
    const catatan = prompt('Alasan membatalkan surat?');
    if (!catatan?.trim()) return;
    return this.jalankan(() => this.api.post<SuratKeterangan>(`/surat-keterangan/${s.id}/batal`, { catatan }), 'Surat dibatalkan.');
  }

  protected async cetak(s: SuratKeterangan) {
    if (await this.jalankan(() => this.api.post<SuratKeterangan>(`/surat-keterangan/${s.id}/cetak`, {}), 'Membuka surat...'))
      this.router.navigate(['/staff/cetak/surat-keterangan', s.id]);
  }

  private async jalankan(aksi: () => Promise<SuratKeterangan>, pesan: string): Promise<boolean> {
    this.proses.set(true); this.galat.set('');
    try { this.terpilih.set(await aksi()); this.klinik.beriTahu(pesan); await this.muat(); return true; }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); return false; }
    finally { this.proses.set(false); }
  }
}
