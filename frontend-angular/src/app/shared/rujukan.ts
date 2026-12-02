import { Component, DestroyRef, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, ApiError } from '../core/api';
import { Klinik } from '../core/klinik';

export interface RiwayatRujukan { waktu: string; olehNama: string; kolom: string; nilaiLama: string | null; nilaiBaru: string | null; alasan: string }
export interface Rujukan {
  id: number; nomor: string; kunjunganId: number; nomorAntrean: string; poli: string; tanggalKunjungan: string; pasienId: number; namaPasien: string;
  rm: string; jenisKelamin: string | null; tanggalLahir: string | null; alamat: string | null; noHp: string | null; status: StatusRujukan;
  diagnosis: string; alasan: string; ringkasanKlinis: string | null; terapiDiberikan: string | null; kondisi: string | null; dokterNama: string;
  faskesTujuan: string; poliTujuan: string | null; tanggalRencana: string | null; penjamin: string; noKartu: string | null; noRujukanBpjs: string | null;
  diajukanPada: string; catatanKembali: string | null; dikembalikanOleh: string | null; dikembalikanPada: string | null; dipanggilPada: string | null;
  dipanggilOleh: string | null; difinalkanOleh: string | null; difinalkanPada: string | null; dicetakOleh: string | null; dicetakPada: string | null;
  jumlahCetak: number; alasanBatal: string | null; riwayat: RiwayatRujukan[] | null;
}
export type StatusRujukan = 'DIAJUKAN' | 'DIKEMBALIKAN' | 'FINAL' | 'DICETAK' | 'DIBATALKAN';
export const LABEL_RUJUKAN: Record<StatusRujukan, string> = {
  DIAJUKAN: 'Diajukan dokter', DIKEMBALIKAN: 'Dikembalikan ke dokter', FINAL: 'Final', DICETAK: 'Dicetak', DIBATALKAN: 'Dibatalkan',
};
export const BADGE_RUJUKAN: Record<StatusRujukan, string> = {
  DIAJUKAN: 'badge-warning', DIKEMBALIKAN: 'badge-error', FINAL: 'badge-info', DICETAK: 'badge-success', DIBATALKAN: 'badge-ghost',
};
const jamTgl = (iso: string | null) => (iso ? new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) : '-');

/** Riwayat perubahan rujukan (audit log): siapa, kapan, nilai lama → baru. */
@Component({
  selector: 'app-riwayat-rujukan',
  template: `
    @if (riwayat().length) {
      <details class="mt-3 text-sm" [open]="buka()">
        <summary class="cursor-pointer font-semibold">Riwayat perubahan ({{ riwayat().length }})</summary>
        <ol class="mt-2 space-y-1">
          @for (a of riwayat(); track $index) {
            <li class="border-l-2 pl-2" [class.border-warning]="a.kolom !== 'Status'" [class.border-base-300]="a.kolom === 'Status'">
              <span class="text-xs text-base-content/60">{{ jam(a.waktu) }} · {{ a.olehNama }}</span><br />
              <b>{{ a.kolom }}</b>: @if (a.nilaiLama) { <span class="line-through text-base-content/60">{{ a.nilaiLama }}</span> → } {{ a.nilaiBaru ?? '(kosong)' }}
              @if (a.alasan && a.alasan !== '-') { <span class="text-base-content/70"> · {{ a.alasan }}</span> }
            </li>
          }
        </ol>
      </details>
    }
  `,
})
export class RiwayatRujukanView {
  readonly riwayat = input<RiwayatRujukan[]>([]);
  readonly buka = input(false);
  protected readonly jam = jamTgl;
}

/**
 * Rujukan dari Pemeriksaan (dokter): bagian medis + usulan tujuan, diajukan ke pendaftaran. Dokter melihat status, catatan bila
 * dikembalikan, dan semua perubahan yang dibuat pendaftaran. Setelah final, surat dicetak di pendaftaran.
 */
@Component({
  selector: 'app-rujukan-dokter',
  imports: [FormsModule, RiwayatRujukanView],
  template: `
    @if (data(); as r) {
      <div class="flex flex-wrap items-center gap-2 mt-2 text-sm">
        <span class="badge" [class]="badge[r.status]">{{ label[r.status] }}</span><b>{{ r.nomor }}</b>
        <span class="text-base-content/70">→ {{ r.faskesTujuan }}@if (r.poliTujuan) { · {{ r.poliTujuan }} }</span>
      </div>
      @if (r.status === 'DIKEMBALIKAN') {
        <p role="alert" class="alert alert-error alert-soft text-sm mt-2 block"><b>Dikembalikan pendaftaran ({{ r.dikembalikanOleh }}):</b> {{ r.catatanKembali }}. Perbaiki lalu ajukan lagi.</p>
      }
      @if (r.status === 'FINAL' || r.status === 'DICETAK') {
        <p class="text-sm text-success mt-2">Sudah difinalkan pendaftaran ({{ r.difinalkanOleh }})@if (r.status === 'DICETAK') { dan dicetak }. Tujuan: {{ r.faskesTujuan }}, rencana {{ r.tanggalRencana }}.</p>
      }
    }
    @if (bolehUbah()) {
      <div class="rounded-box border border-base-300 p-3 mt-2 grid sm:grid-cols-2 gap-2 items-end">
        <p class="sm:col-span-2 text-xs text-base-content/70">Bagian medis hanya bisa diubah dokter. Pendaftaran memanggil pasien untuk konfirmasi tujuan, melengkapi data administratif, lalu mencetak surat.</p>
        <div class="sm:col-span-2 text-sm"><span class="block font-semibold mb-1">Diagnosis <span class="font-normal text-base-content/60">(otomatis dari diagnosis pemeriksaan)</span></span>
          @if (diagnosis()) { <p class="rounded bg-base-200 px-3 py-2">{{ diagnosis() }}</p> }
          @else { <p class="rounded bg-warning/15 text-warning-content px-3 py-2">Isi diagnosis utama di atas dulu.</p> }</div>
        <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Alasan dirujuk<span class="text-error"> *</span></span><textarea class="textarea w-full" rows="2" name="rjAlasan" maxlength="500" [(ngModel)]="isi.alasan"></textarea></label>
        <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Ringkasan klinis</span><textarea class="textarea w-full" rows="2" name="rjRingkas" maxlength="1000" placeholder="Anamnesis, pemeriksaan fisik, hasil penunjang" [(ngModel)]="isi.ringkasanKlinis"></textarea></label>
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Terapi yang sudah diberikan</span><input class="input w-full" name="rjTerapi" maxlength="500" [(ngModel)]="isi.terapiDiberikan" /></label>
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Kondisi saat dirujuk</span><input class="input w-full" name="rjKondisi" maxlength="200" placeholder="Mis. sadar, stabil" [(ngModel)]="isi.kondisi" /></label>
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Rumah sakit / faskes tujuan<span class="text-error"> *</span></span>
          <input class="input w-full" name="rjTujuan" maxlength="150" list="saran-faskes" placeholder="Mis. RSUD Pasar Rebo" [(ngModel)]="isi.faskesTujuan" /></label>
        <label class="block"><span class="block text-sm font-semibold mb-1.5">Poli / spesialis tujuan</span>
          <input class="input w-full" name="rjPoli" maxlength="100" list="saran-poli" placeholder="Mis. Penyakit Dalam" [(ngModel)]="isi.poliTujuan" /></label>
        <datalist id="saran-faskes">@for (f of saran().faskes; track f) { <option [value]="f"></option> }</datalist>
        <datalist id="saran-poli">@for (f of saran().poli; track f) { <option [value]="f"></option> }</datalist>
        <div class="sm:col-span-2 flex gap-2">
          <button type="button" class="btn btn-primary flex-1" [disabled]="proses()" (click)="ajukan()">{{ data() ? 'Simpan & ajukan ke pendaftaran' : 'Ajukan rujukan ke pendaftaran' }}</button>
          @if (data()) { <button type="button" class="btn btn-ghost text-error" [disabled]="proses()" (click)="batal()">Batalkan rujukan</button> }
        </div>
      </div>
    }
    @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
    @if (data(); as r) { <app-riwayat-rujukan [riwayat]="r.riwayat ?? []" [buka]="r.status === 'DIKEMBALIKAN'" /> }
  `,
})
export class RujukanDokter {
  readonly kunjunganId = input.required<number>();
  /** Diagnosis utama dari Pemeriksaan (label ICD-10), diisikan saat membuat rujukan baru. */
  readonly diagnosis = input('');
  readonly aktif = input(true);
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly label = LABEL_RUJUKAN;
  protected readonly badge = BADGE_RUJUKAN;
  protected readonly data = signal<Rujukan | null>(null);
  protected readonly saran = signal<{ faskes: string[]; poli: string[] }>({ faskes: [], poli: [] });
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isi = { diagnosis: '', alasan: '', ringkasanKlinis: '', terapiDiberikan: '', kondisi: '', faskesTujuan: '', poliTujuan: '' };
  protected readonly bolehUbah = computed(() => this.aktif() && (!this.data() || this.data()!.status === 'DIAJUKAN' || this.data()!.status === 'DIKEMBALIKAN'));

  constructor() {
    effect(() => { const id = this.kunjunganId(); this.muat(id); });
    this.api.get<{ faskes: string[]; poli: string[] }>('/rujukan/saran').then((s) => this.saran.set(s)).catch(() => {});
    // Status berubah saat pendaftaran memproses (dikembalikan / final).
    const t = setInterval(() => this.muat(this.kunjunganId(), true), 15000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat(id: number, diam = false) {
    try {
      const r = await this.api.get<Rujukan | null>(`/rujukan/kunjungan/${id}`);
      const berubah = r?.status !== this.data()?.status || r?.id !== this.data()?.id;
      this.data.set(r);
      if (!diam || berubah) this.isiForm(r);
    } catch { /* biarkan */ }
  }

  private isiForm(r: Rujukan | null) {
    this.isi = r
      ? { diagnosis: r.diagnosis, alasan: r.alasan, ringkasanKlinis: r.ringkasanKlinis ?? '', terapiDiberikan: r.terapiDiberikan ?? '', kondisi: r.kondisi ?? '',
          faskesTujuan: r.faskesTujuan, poliTujuan: r.poliTujuan ?? '' }
      : { diagnosis: this.diagnosis(), alasan: '', ringkasanKlinis: '', terapiDiberikan: '', kondisi: '', faskesTujuan: '', poliTujuan: '' };
  }

  protected async ajukan() {
    // Diagnosis selalu mengikuti diagnosis pemeriksaan (utama + tambahan), dokter tidak perlu menulis ulang.
    this.isi.diagnosis = this.diagnosis() || this.data()?.diagnosis || '';
    if (!this.isi.diagnosis.trim()) return this.galat.set('Isi diagnosis utama pemeriksaan dulu.');
    if (!this.isi.alasan.trim() || !this.isi.faskesTujuan.trim()) return this.galat.set('Isi alasan rujukan dan faskes tujuan.');
    const body = { kunjunganId: this.kunjunganId(), ...this.isi };
    await this.jalankan(() => this.data() ? this.api.put<Rujukan>(`/rujukan/${this.data()!.id}/medis`, body) : this.api.post<Rujukan>('/rujukan', body),
      'Rujukan diajukan ke pendaftaran.');
  }

  protected batal() {
    const alasan = prompt('Alasan membatalkan rujukan?');
    if (!alasan?.trim()) return;
    return this.jalankan(() => this.api.post<Rujukan>(`/rujukan/${this.data()!.id}/batal`, { catatan: alasan }), 'Rujukan dibatalkan.').then(() => this.muat(this.kunjunganId()));
  }

  private async jalankan(aksi: () => Promise<Rujukan>, pesan: string) {
    this.proses.set(true); this.galat.set('');
    try { const r = await aksi(); this.data.set(r.status === 'DIBATALKAN' ? null : r); this.isiForm(this.data()); this.klinik.beriTahu(pesan); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }
}

/**
 * Antrean rujukan di Pendaftaran: panggil pasien → konfirmasi & ubah bagian administratif (faskes/poli tujuan, tanggal rencana, penjamin)
 * → final → cetak. Bagian medis hanya dibaca; bila salah, kembalikan ke dokter dengan catatan.
 */
@Component({
  selector: 'app-rujukan-pendaftaran',
  imports: [FormsModule, RiwayatRujukanView],
  template: `
    <section class="bg-base-100 border border-base-300 rounded-box mb-4">
      <button type="button" class="w-full flex items-center justify-between px-4 py-3 cursor-pointer" (click)="buka.set(!buka())">
        <span class="font-extrabold">Rujukan keluar
          @if (ringkas().baru) { <span class="badge badge-warning ml-2">{{ ringkas().baru }} baru dari dokter</span> }
          @if (ringkas().final) { <span class="badge badge-info ml-1">{{ ringkas().final }} siap cetak</span> }
          @if (ringkas().dikembalikan) { <span class="badge badge-ghost ml-1">{{ ringkas().dikembalikan }} di dokter</span> }
        </span>
        <span class="text-sm">{{ buka() ? '▲' : '▼' }}</span>
      </button>
      @if (buka()) {
        <div class="grid lg:grid-cols-[300px_minmax(0,1fr)] gap-4 border-t border-base-300 p-4">
          <ul class="space-y-1 max-h-96 overflow-y-auto">
            @for (r of daftar(); track r.id) {
              <li><button type="button" class="w-full text-left rounded border p-2 text-sm cursor-pointer" (click)="pilih(r.id)"
                [class]="terpilih()?.id === r.id ? 'border-primary bg-primary/10' : 'border-base-300 hover:bg-base-200'">
                <span class="badge badge-xs" [class]="badge[r.status]">{{ label[r.status] }}</span> <b>{{ r.namaPasien }}</b>
                <span class="block text-xs text-base-content/70">{{ r.nomor }} · {{ r.faskesTujuan }} · {{ jam(r.diajukanPada) }}</span></button></li>
            } @empty { <li class="text-sm text-base-content/60">Belum ada rujukan.</li> }
          </ul>
          @if (terpilih(); as r) {
            <div class="text-sm">
              <div class="flex flex-wrap justify-between gap-2">
                <div><p class="text-lg font-extrabold">{{ r.namaPasien }} <span class="badge" [class]="badge[r.status]">{{ label[r.status] }}</span></p>
                  <p class="text-base-content/70">{{ r.rm }} · {{ r.poli }} {{ r.nomorAntrean }} · {{ r.tanggalKunjungan }} · HP {{ r.noHp || '-' }}</p></div>
                <p class="font-bold">{{ r.nomor }}</p>
              </div>
              <div class="rounded-box bg-base-200 p-3 mt-3">
                <p class="font-bold">Bagian medis (dokter {{ r.dokterNama }}) <span class="font-normal text-xs text-base-content/60">· hanya dokter yang bisa mengubah</span></p>
                <p><b>Diagnosis:</b> {{ r.diagnosis }}</p><p><b>Alasan:</b> {{ r.alasan }}</p>
                @if (r.ringkasanKlinis) { <p><b>Ringkasan klinis:</b> {{ r.ringkasanKlinis }}</p> }
                @if (r.terapiDiberikan) { <p><b>Terapi diberikan:</b> {{ r.terapiDiberikan }}</p> }
                @if (r.kondisi) { <p><b>Kondisi:</b> {{ r.kondisi }}</p> }
              </div>
              @if (r.status === 'DIAJUKAN') {
                <div class="grid sm:grid-cols-2 gap-2 mt-3 items-end">
                  <label class="block"><span class="block font-semibold mb-1">Rumah sakit / faskes tujuan</span><input class="input input-sm w-full" name="adTujuan" maxlength="150" list="saran-faskes-p" [(ngModel)]="adm.faskesTujuan" /></label>
                  <label class="block"><span class="block font-semibold mb-1">Poli / spesialis tujuan</span><input class="input input-sm w-full" name="adPoli" maxlength="100" list="saran-poli-p" [(ngModel)]="adm.poliTujuan" /></label>
                  <label class="block"><span class="block font-semibold mb-1">Tanggal rencana rujukan</span><input type="date" class="input input-sm w-full" name="adTgl" [(ngModel)]="adm.tanggalRencana" /></label>
                  <label class="block"><span class="block font-semibold mb-1">Penjamin</span>
                    <select class="select select-sm w-full" name="adPenjamin" [(ngModel)]="adm.penjamin">@for (p of penjamin; track p) { <option [value]="p">{{ p }}</option> }</select></label>
                  <label class="block"><span class="block font-semibold mb-1">No. kartu BPJS / polis</span><input class="input input-sm w-full" name="adKartu" maxlength="30" [(ngModel)]="adm.noKartu" /></label>
                  <datalist id="saran-faskes-p">@for (f of saran().faskes; track f) { <option [value]="f"></option> }</datalist>
                  <datalist id="saran-poli-p">@for (f of saran().poli; track f) { <option [value]="f"></option> }</datalist>
                  <button type="button" class="btn btn-sm" [disabled]="proses()" (click)="simpan(r)">Simpan perubahan</button>
                </div>
                <div class="flex flex-wrap gap-2 mt-3">
                  <button type="button" class="btn btn-sm btn-secondary" [disabled]="proses()" (click)="aksi(r, 'panggil', 'Pasien dipanggil untuk konfirmasi.')">
                    {{ r.dipanggilPada ? 'Panggil lagi' : 'Panggil pasien' }}</button>
                  @if (r.dipanggilPada) { <span class="self-center text-xs text-base-content/70">Dipanggil {{ jam(r.dipanggilPada) }} oleh {{ r.dipanggilOleh }}</span> }
                  <span class="flex-1"></span>
                  <button type="button" class="btn btn-sm btn-ghost" [disabled]="proses()" (click)="kembalikan(r)">Kembalikan ke dokter</button>
                  <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || !r.dipanggilPada" [title]="r.dipanggilPada ? '' : 'Panggil pasien dulu'" (click)="final(r)">Finalkan</button>
                </div>
              } @else {
                <div class="grid sm:grid-cols-2 gap-1 mt-3">
                  <p><b>Tujuan:</b> {{ r.faskesTujuan }}@if (r.poliTujuan) { · {{ r.poliTujuan }} }</p><p><b>Rencana:</b> {{ r.tanggalRencana ?? '-' }}</p>
                  <p><b>Penjamin:</b> {{ r.penjamin }}@if (r.noKartu) { · {{ r.noKartu }} }</p>
                  @if (r.noRujukanBpjs) { <p><b>No. rujukan BPJS:</b> {{ r.noRujukanBpjs }} <span class="badge badge-xs">simulasi</span></p> }
                </div>
                @if (r.status === 'DIKEMBALIKAN') { <p class="text-error mt-2">Dikembalikan ke dokter: {{ r.catatanKembali }}</p> }
                @if (r.status === 'DIBATALKAN') { <p class="text-error mt-2">Dibatalkan: {{ r.alasanBatal }}</p> }
              }
              <div class="flex flex-wrap gap-2 mt-3">
                @if (r.status === 'FINAL' || r.status === 'DICETAK') {
                  <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="cetak(r)">{{ r.status === 'DICETAK' ? 'Cetak ulang' : 'Cetak surat rujukan' }}</button>
                }
                @if (r.status !== 'DICETAK' && r.status !== 'DIBATALKAN') {
                  <button type="button" class="btn btn-sm btn-ghost text-error" [disabled]="proses()" (click)="batal(r)">Batalkan</button>
                }
              </div>
              @if (galat()) { <p role="alert" class="text-error font-semibold mt-2">{{ galat() }}</p> }
              <app-riwayat-rujukan [riwayat]="r.riwayat ?? []" />
            </div>
          } @else { <p class="text-sm text-base-content/60">Pilih rujukan di daftar.</p> }
        </div>
      }
    </section>
  `,
})
export class RujukanPendaftaran {
  readonly berubah = output<number>();
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly klinik = inject(Klinik);
  protected readonly label = LABEL_RUJUKAN;
  protected readonly badge = BADGE_RUJUKAN;
  protected readonly penjamin = ['Umum', 'BPJS Kesehatan', 'Asuransi'];
  protected readonly ringkas = signal({ baru: 0, dikembalikan: 0, final: 0 });
  protected readonly daftar = signal<Rujukan[]>([]);
  protected readonly terpilih = signal<Rujukan | null>(null);
  protected readonly saran = signal<{ faskes: string[]; poli: string[] }>({ faskes: [], poli: [] });
  protected readonly buka = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected adm = { faskesTujuan: '', poliTujuan: '', tanggalRencana: '', penjamin: 'Umum', noKartu: '' };
  protected readonly jam = jamTgl;

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try {
      const [r, d] = await Promise.all([this.api.get<{ baru: number; dikembalikan: number; final: number }>('/rujukan/ringkas'), this.api.get<Rujukan[]>('/rujukan')]);
      // Rujukan baru dari dokter: bagian ini terbuka otomatis supaya terlihat.
      if (r.baru > this.ringkas().baru) this.buka.set(true);
      this.ringkas.set(r); this.daftar.set(d); this.berubah.emit(r.baru);
      if (this.buka() && !this.saran().faskes.length) this.api.get<{ faskes: string[]; poli: string[] }>('/rujukan/saran').then((s) => this.saran.set(s)).catch(() => {});
    } catch { /* biarkan */ }
  }

  protected async pilih(id: number) {
    this.galat.set('');
    try { this.setTerpilih(await this.api.get<Rujukan>(`/rujukan/${id}`)); } catch { /* biarkan */ }
  }

  private setTerpilih(r: Rujukan) {
    this.terpilih.set(r);
    this.adm = { faskesTujuan: r.faskesTujuan, poliTujuan: r.poliTujuan ?? '', tanggalRencana: r.tanggalRencana ?? '', penjamin: r.penjamin || 'Umum', noKartu: r.noKartu ?? '' };
  }

  protected simpan(r: Rujukan) {
    return this.jalankan(() => this.api.put<Rujukan>(`/rujukan/${r.id}/administrasi`, {
      faskesTujuan: this.adm.faskesTujuan, poliTujuan: this.adm.poliTujuan || null, tanggalRencana: this.adm.tanggalRencana || null,
      penjamin: this.adm.penjamin, noKartu: this.adm.noKartu || null,
    }), 'Perubahan rujukan tersimpan (tercatat di riwayat).');
  }

  protected aksi(r: Rujukan, jalur: string, pesan: string) { return this.jalankan(() => this.api.post<Rujukan>(`/rujukan/${r.id}/${jalur}`, {}), pesan); }

  protected async final(r: Rujukan) {
    // Simpan isian administratif dulu (bila diubah), baru finalkan.
    if (!await this.simpan(r)) return;
    if (!confirm(`Finalkan rujukan ${r.namaPasien} ke ${this.adm.faskesTujuan}? Setelah final, surat bisa dicetak dan tidak bisa diubah.`)) return;
    await this.aksi(r, 'final', 'Rujukan final, siap dicetak.');
  }

  protected kembalikan(r: Rujukan) {
    const catatan = prompt('Catatan untuk dokter (bagian yang perlu diperbaiki):');
    if (!catatan?.trim()) return;
    return this.jalankan(() => this.api.post<Rujukan>(`/rujukan/${r.id}/kembalikan`, { catatan }), 'Rujukan dikembalikan ke dokter.');
  }

  protected batal(r: Rujukan) {
    const catatan = prompt('Alasan membatalkan rujukan?');
    if (!catatan?.trim()) return;
    return this.jalankan(() => this.api.post<Rujukan>(`/rujukan/${r.id}/batal`, { catatan }), 'Rujukan dibatalkan.');
  }

  protected async cetak(r: Rujukan) {
    if (await this.jalankan(() => this.api.post<Rujukan>(`/rujukan/${r.id}/cetak`, {}), 'Membuka surat rujukan...'))
      this.router.navigate(['/staff/cetak/rujukan', r.id]);
  }

  private async jalankan(aksi: () => Promise<Rujukan>, pesan: string): Promise<boolean> {
    this.proses.set(true); this.galat.set('');
    try { this.setTerpilih(await aksi()); this.klinik.beriTahu(pesan); await this.muat(); return true; }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); return false; }
    finally { this.proses.set(false); }
  }
}
