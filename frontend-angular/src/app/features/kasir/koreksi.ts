import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { METODE_BAYAR, PENJAMIN_LAYANAN } from '../../core/layanan';
import { PageHeader } from '../../shared/ui';

// Koreksi transaksi kasir yang sudah tersimpan (spesifikasi final pembimbing):
// kasir TIDAK bisa mengedit, hanya bisa meminta koreksi; kepala klinik bisa mengedit langsung (edit = approval)
// atau menyetujui permintaan kasir. Setiap edit tercatat di audit log (kolom, nilai lama → baru, alasan).

export interface TransaksiKasir {
  konteks: 'RJ' | 'IGD' | 'RI'; refId: number; nomor: string; namaPasien: string; penjamin: string; metode: string;
  dibayar: number; dibayarPada: string; adaPengajuan: boolean;
}
export interface Koreksi {
  id: number; konteks: 'RJ' | 'IGD' | 'RI'; refId: number; jenis: 'METODE' | 'BATAL'; metodeBaru: string | null; penjaminBaru: string | null;
  alasan: string; nomor: string; namaPasien: string; penjamin: string; metodeSebelum: string; nilaiDibayar: number;
  status: 'MENUNGGU' | 'DISETUJUI' | 'DITOLAK'; diajukanOleh: string; diajukanPada: string; diputuskanOleh: string | null;
  diputuskanPada: string | null; catatanKeputusan: string | null;
  perubahan: { kolom: string; nilaiLama: string | null; nilaiBaru: string | null }[];
}
export interface AuditLog { id: number; waktu: string; olehNama: string; modul: string; objek: string; kolom: string; nilaiLama: string | null; nilaiBaru: string | null; alasan: string }

const LABEL_KONTEKS = { RJ: 'Rawat jalan', IGD: 'IGD', RI: 'Rawat inap' };
const LABEL_STATUS = { MENUNGGU: 'Menunggu kepala klinik', DISETUJUI: 'Sudah dikoreksi', DITOLAK: 'Ditolak' };
const BADGE_STATUS = { MENUNGGU: 'badge-warning', DISETUJUI: 'badge-success', DITOLAK: 'badge-error' };
// Metode yang dipakai kasir rawat jalan dan kasir IGD / rawat inap.
const SEMUA_METODE = [...new Set(['Tunai', 'Transfer', 'QRIS (simulasi)', ...METODE_BAYAR])];

/** Ringkasan isi pengajuan untuk ditampilkan. */
export function isiKoreksi(k: Koreksi) {
  if (k.jenis === 'METODE') return `Ganti metode: ${k.metodeSebelum} → ${k.metodeBaru}`;
  return `Batalkan pembayaran ${rupiah(k.nilaiDibayar)} (uang dikembalikan)${k.penjaminBaru ? `, penjamin diganti ${k.penjamin} → ${k.penjaminBaru}` : ''}`;
}
const jam = (iso: string) => new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' });
const hariIni = () => { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`; };

/** Bagian di halaman Kasir: transaksi hari ini, ajukan koreksi, dan status pengajuan. */
@Component({
  selector: 'app-koreksi-kasir',
  imports: [FormsModule],
  template: `
    <section class="bg-base-100 border border-base-300 rounded-box mt-4 overflow-hidden">
      <div class="px-5 pt-5 pb-2 flex flex-wrap items-end justify-between gap-2">
        <div>
          <h2 class="font-extrabold">Transaksi tersimpan dan koreksi</h2>
          @if (kepala()) {
            <p class="text-sm text-base-content/70">Sebagai kepala klinik Anda bisa mengoreksi transaksi tersimpan. Setiap koreksi wajib beralasan dan tercatat di audit log.</p>
          } @else {
            <p class="text-sm text-base-content/70">Transaksi tersimpan tidak bisa diubah kasir. Bila ada kesalahan, minta koreksi ke kepala klinik.</p>
          }
        </div>
        <label class="block"><span class="block text-xs font-semibold mb-1">Tanggal</span>
          <input type="date" class="input input-sm" name="tanggalTransaksi" [ngModel]="tanggal()" (ngModelChange)="gantiTanggal($event)" /></label>
      </div>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Jam</th><th>Layanan</th><th>Pasien</th><th>Penjamin</th><th>Metode</th><th class="text-right">Dibayar</th><th></th></tr></thead>
          <tbody>
            @for (t of transaksi(); track t.konteks + t.refId) {
              <tr>
                <td class="tabular-nums">{{ jam(t.dibayarPada) }}</td>
                <td class="whitespace-nowrap">{{ labelKonteks[t.konteks] }} {{ t.nomor }}</td>
                <td>{{ t.namaPasien }}</td>
                <td>{{ t.penjamin }}</td>
                <td>{{ t.metode }}</td>
                <td class="text-right tabular-nums">{{ rp(t.dibayar) }}</td>
                <td class="text-right whitespace-nowrap">
                  <!-- Cetak ulang struk (rincian split payment + QR penilaian) -->
                  <button type="button" class="btn btn-xs btn-ghost mr-1" (click)="cetakUlang(t)">Cetak ulang</button>
                  @if (t.adaPengajuan && !kepala()) { <span class="badge badge-sm badge-warning">Menunggu kepala klinik</span> }
                  @else {
                    @if (t.adaPengajuan) { <span class="badge badge-sm badge-warning mr-1">Diminta kasir</span> }
                    <button type="button" class="btn btn-xs btn-outline" (click)="buka(t)">{{ kepala() ? 'Koreksi' : 'Minta koreksi' }}</button>
                  }
                </td>
              </tr>
              @if (dipilih() === t) {
                <tr><td colspan="7" class="bg-base-200">
                  <div class="grid sm:grid-cols-[180px_1fr] gap-2 items-end p-1">
                    <label class="block"><span class="block text-xs font-semibold mb-1">Jenis koreksi</span>
                      <select class="select select-sm w-full" name="jenisKoreksi" [(ngModel)]="isi.jenis">
                        @if (t.penjamin !== 'BPJS Kesehatan') { <option value="METODE">Ganti metode bayar</option> }
                        <option value="BATAL">Batalkan pembayaran</option>
                      </select></label>
                    @if (isi.jenis === 'METODE') {
                      <label class="block"><span class="block text-xs font-semibold mb-1">Metode yang benar</span>
                        <select class="select select-sm w-full" name="metodeBaru" [(ngModel)]="isi.metodeBaru">
                          @for (m of metode; track m) { @if (m !== t.metode) { <option [value]="m">{{ m }}</option> } }
                        </select></label>
                    } @else {
                      <label class="block"><span class="block text-xs font-semibold mb-1">Penjamin yang benar (bila salah penjamin)</span>
                        <select class="select select-sm w-full" name="penjaminBaru" [(ngModel)]="isi.penjaminBaru">
                          <option value="">Tetap {{ t.penjamin }}</option>
                          @for (p of penjamin; track p) { @if (p !== t.penjamin) { <option [value]="p">{{ p }}</option> } }
                        </select></label>
                    }
                    <label class="block sm:col-span-2"><span class="block text-xs font-semibold mb-1">Alasan <span class="text-error">*</span></span>
                      <input class="input input-sm w-full" name="alasanKoreksi" maxlength="300" placeholder="Mis. pasien bayar pakai QRIS, tercatat tunai" [(ngModel)]="isi.alasan" /></label>
                    @if (isi.jenis === 'BATAL') {
                      <p class="text-xs text-base-content/70 sm:col-span-2">{{ kepala() ? 'Setelah disimpan' : 'Setelah disetujui' }}: uang {{ rp(t.dibayar) }} dikembalikan ke pasien, tagihan kembali ke kasir untuk dibayar ulang dengan benar. Obat yang sudah diserahkan tidak dikembalikan ke stok.</p>
                    }
                    <div class="flex gap-2 sm:col-span-2">
                      <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="ajukan(t)">{{ kepala() ? 'Simpan koreksi' : 'Kirim ke kepala klinik' }}</button>
                      <button type="button" class="btn btn-sm btn-ghost" (click)="dipilih.set(null)">Batal</button>
                    </div>
                  </div>
                </td></tr>
              }
            } @empty {
              <tr><td colspan="7" class="text-center text-base-content/60 py-5">Belum ada pembayaran pada tanggal ini.</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (galat()) { <p role="alert" class="text-error text-sm font-semibold px-5 pb-3">{{ galat() }}</p> }
      @if (pengajuan().length) {
        <h3 class="font-bold text-sm px-5 pt-3">Koreksi terakhir</h3>
        <ul class="divide-y divide-base-300 text-sm">
          @for (k of pengajuan(); track k.id) {
            <li class="px-5 py-2 flex flex-wrap items-center gap-2 justify-between">
              <span class="min-w-0">{{ labelKonteks[k.konteks] }} {{ k.nomor }} · {{ k.namaPasien }} · {{ isiKoreksi(k) }}
                @for (u of k.perubahan; track $index) { <span class="block text-xs">{{ u.kolom }}: {{ u.nilaiLama ?? '-' }} → {{ u.nilaiBaru ?? '-' }}</span> }
                @if (k.catatanKeputusan) { <span class="block text-xs text-base-content/70">Catatan kepala klinik: {{ k.catatanKeputusan }}</span> }</span>
              <span class="badge badge-sm" [class]="badgeStatus[k.status]">{{ labelStatus[k.status] }}</span>
            </li>
          }
        </ul>
      }
    </section>
  `,
})
export class KoreksiKasir {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected cetakUlang(t: TransaksiKasir) { this.router.navigate(['/staff/cetak/struk-klinik', t.konteks, t.refId]); }
  private readonly klinik = inject(Klinik);
  private readonly auth = inject(Auth);
  /** Kepala klinik mengedit langsung (edit = approval); kasir hanya bisa meminta koreksi. */
  protected readonly kepala = computed(() => (this.auth.user()?.roles ?? []).includes('KepalaKlinik'));
  protected readonly tanggal = signal(hariIni());
  protected readonly rp = rupiah;
  protected readonly jam = jam;
  protected readonly isiKoreksi = isiKoreksi;
  protected readonly labelKonteks = LABEL_KONTEKS;
  protected readonly labelStatus = LABEL_STATUS;
  protected readonly badgeStatus = BADGE_STATUS;
  protected readonly metode = SEMUA_METODE;
  protected readonly penjamin = PENJAMIN_LAYANAN;

  protected readonly transaksi = signal<TransaksiKasir[]>([]);
  protected readonly semuaPengajuan = signal<Koreksi[]>([]);
  protected readonly pengajuan = computed(() => this.semuaPengajuan().slice(0, 8));
  protected readonly dipilih = signal<TransaksiKasir | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected isi = { jenis: 'METODE' as 'METODE' | 'BATAL', metodeBaru: '', penjaminBaru: '', alasan: '' };

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try {
      const [t, p] = await Promise.all([this.api.get<TransaksiKasir[]>(`/koreksi-bayar/transaksi?tanggal=${this.tanggal()}`), this.api.get<Koreksi[]>('/koreksi-bayar')]);
      // Baris yang sedang diisi tetap dipilih walau daftar dimuat ulang.
      const pilih = this.dipilih();
      this.transaksi.set(t);
      if (pilih) this.dipilih.set(t.find((x) => x.konteks === pilih.konteks && x.refId === pilih.refId && !x.adaPengajuan) ?? null);
      this.semuaPengajuan.set(p);
    } catch { /* dicoba lagi */ }
  }

  protected gantiTanggal(t: string) {
    if (!t) return;
    this.tanggal.set(t);
    this.dipilih.set(null);
    this.muat();
  }

  protected buka(t: TransaksiKasir) {
    this.galat.set('');
    const bpjs = t.penjamin === 'BPJS Kesehatan';
    this.isi = { jenis: bpjs ? 'BATAL' : 'METODE', metodeBaru: this.metode.find((m) => m !== t.metode) ?? '', penjaminBaru: '', alasan: '' };
    this.dipilih.set(t);
  }

  protected async ajukan(t: TransaksiKasir) {
    if (this.isi.alasan.trim().length < 5) return this.galat.set('Tulis alasan koreksi (minimal 5 huruf).');
    const kepala = this.kepala();
    if (kepala && !confirm(`Simpan koreksi ${t.nomor} (${t.namaPasien})?\n\nPerubahan langsung dijalankan dan tercatat di audit log atas nama Anda.`)) return;
    this.proses.set(true);
    this.galat.set('');
    try {
      await this.api.post<Koreksi>(kepala ? '/koreksi-bayar/langsung' : '/koreksi-bayar', {
        konteks: t.konteks, refId: t.refId, jenis: this.isi.jenis, alasan: this.isi.alasan,
        metodeBaru: this.isi.jenis === 'METODE' ? this.isi.metodeBaru : null,
        penjaminBaru: this.isi.jenis === 'BATAL' && this.isi.penjaminBaru ? this.isi.penjaminBaru : null,
      });
      this.dipilih.set(null);
      this.klinik.beriTahu(kepala ? `Koreksi ${t.nomor} tersimpan dan tercatat di audit log.` : 'Permintaan koreksi dikirim ke kepala klinik.');
      await this.muat();
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Pengajuan gagal dikirim.');
    } finally {
      this.proses.set(false);
    }
  }
}

/** Halaman kepala klinik: setujui atau tolak koreksi pembayaran yang diajukan kasir. */
@Component({
  selector: 'app-persetujuan-koreksi',
  imports: [PageHeader],
  template: `
    <app-page-header judul="Koreksi Transaksi" sub="Permintaan koreksi dari kasir dan audit log setiap perubahan transaksi. Koreksi langsung bisa dilakukan di halaman Kasir." />
    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      <h2 class="font-extrabold px-5 pt-5 pb-2">Permintaan dari kasir @if (menunggu().length) { <span class="badge badge-sm badge-warning align-middle">{{ menunggu().length }}</span> }</h2>
      <ul class="divide-y divide-base-300">
        @for (k of menunggu(); track k.id) {
          <li class="px-5 py-4 flex flex-wrap gap-3 items-start justify-between">
            <div class="min-w-0 text-sm">
              <p class="font-bold">{{ labelKonteks[k.konteks] }} {{ k.nomor }} · {{ k.namaPasien }}</p>
              <p>{{ isiKoreksi(k) }}</p>
              <p class="text-base-content/70">Tercatat: {{ k.penjamin }} · {{ k.metodeSebelum }} · {{ rp(k.nilaiDibayar) }}</p>
              <p class="mt-1"><b>Alasan:</b> {{ k.alasan }}</p>
              <p class="text-xs text-base-content/60">Diajukan {{ k.diajukanOleh }}, {{ jam(k.diajukanPada) }}</p>
            </div>
            <div class="flex gap-2">
              <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() === k.id" (click)="setujui(k)">Setujui</button>
              <button type="button" class="btn btn-sm btn-ghost text-error" [disabled]="proses() === k.id" (click)="tolak(k)">Tolak</button>
            </div>
          </li>
        } @empty {
          <li class="px-5 pb-5 text-sm text-base-content/60">Tidak ada permintaan koreksi.</li>
        }
      </ul>
      @if (galat()) { <p role="alert" class="text-error text-sm font-semibold px-5 pb-4">{{ galat() }}</p> }
    </section>
    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden mt-4">
      <h2 class="font-extrabold px-5 pt-5 pb-2">Riwayat keputusan</h2>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Waktu</th><th>Transaksi</th><th>Koreksi</th><th>Alasan</th><th>Diajukan</th><th>Keputusan</th></tr></thead>
          <tbody>
            @for (k of riwayat(); track k.id) {
              <tr>
                <td class="whitespace-nowrap tabular-nums">{{ tgl(k.diputuskanPada!) }}</td>
                <td class="whitespace-nowrap">{{ labelKonteks[k.konteks] }} {{ k.nomor }}<span class="block text-xs text-base-content/60">{{ k.namaPasien }}</span></td>
                <td class="text-xs">{{ isiKoreksi(k) }}
                  @for (u of k.perubahan; track $index) { <span class="block text-base-content/70">{{ u.kolom }}: {{ u.nilaiLama ?? '-' }} → {{ u.nilaiBaru ?? '-' }}</span> }</td>
                <td class="text-xs">{{ k.alasan }}</td>
                <td class="text-xs">{{ k.diajukanOleh }}</td>
                <td class="text-xs"><span class="badge badge-sm" [class]="badgeStatus[k.status]">{{ labelStatus[k.status] }}</span>
                  <span class="block">{{ k.diputuskanOleh }}@if (k.catatanKeputusan) { : {{ k.catatanKeputusan }} }</span></td>
              </tr>
            } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-5">Belum ada keputusan.</td></tr> }
          </tbody>
        </table>
      </div>
    </section>
    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden mt-4">
      <h2 class="font-extrabold px-5 pt-5">Audit log</h2>
      <p class="text-xs text-base-content/60 px-5 pb-2">Setiap kolom transaksi yang diubah: siapa, kapan, nilai lama → nilai baru, dan alasannya. Tidak bisa diubah atau dihapus.</p>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Waktu</th><th>Oleh</th><th>Transaksi</th><th>Kolom</th><th>Nilai lama</th><th>Nilai baru</th><th>Alasan</th></tr></thead>
          <tbody>
            @for (a of audit(); track a.id) {
              <tr><td class="whitespace-nowrap tabular-nums">{{ tgl(a.waktu) }}</td><td class="text-xs">{{ a.olehNama }}</td><td class="text-xs">{{ a.objek }}</td>
                <td class="text-xs font-semibold">{{ a.kolom }}</td><td class="text-xs">{{ a.nilaiLama ?? '-' }}</td><td class="text-xs">{{ a.nilaiBaru ?? '-' }}</td><td class="text-xs">{{ a.alasan }}</td></tr>
            } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-5">Belum ada perubahan transaksi.</td></tr> }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class PersetujuanKoreksi {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly auth = inject(Auth);
  protected readonly rp = rupiah;
  protected readonly jam = jam;
  protected readonly isiKoreksi = isiKoreksi;
  protected readonly labelKonteks = LABEL_KONTEKS;
  protected readonly labelStatus = LABEL_STATUS;
  protected readonly badgeStatus = BADGE_STATUS;
  protected readonly semua = signal<Koreksi[]>([]);
  protected readonly audit = signal<AuditLog[]>([]);
  protected readonly menunggu = computed(() => this.semua().filter((k) => k.status === 'MENUNGGU'));
  protected readonly riwayat = computed(() => this.semua().filter((k) => k.status !== 'MENUNGGU'));
  protected readonly proses = signal<number | null>(null);
  protected readonly galat = signal('');

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try {
      const [k, a] = await Promise.all([this.api.get<Koreksi[]>('/koreksi-bayar'), this.api.get<AuditLog[]>('/koreksi-bayar/audit')]);
      this.semua.set(k);
      this.audit.set(a);
    } catch { /* dicoba lagi */ }
  }

  protected setujui(k: Koreksi) {
    if (!confirm(`Setujui koreksi ${k.nomor} (${k.namaPasien})?\n\n${isiKoreksi(k)}\nAlasan: ${k.alasan}\n\nPerubahan langsung dijalankan.`)) return;
    return this.putuskan(k, 'setujui', null, `Koreksi ${k.nomor} disetujui dan dijalankan.`);
  }

  protected tolak(k: Koreksi) {
    const catatan = prompt(`Alasan menolak koreksi ${k.nomor}? (dibaca kasir)`);
    if (catatan === null) return;
    if (!catatan.trim()) return this.galat.set('Tulis alasan penolakan.');
    return this.putuskan(k, 'tolak', catatan, `Koreksi ${k.nomor} ditolak.`);
  }

  private async putuskan(k: Koreksi, aksi: 'setujui' | 'tolak', catatan: string | null, pesan: string) {
    this.proses.set(k.id);
    this.galat.set('');
    try {
      await this.api.post(`/koreksi-bayar/${k.id}/${aksi}`, { catatan });
      this.klinik.beriTahu(pesan);
      await this.muat();
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Keputusan gagal disimpan.');
    } finally {
      this.proses.set(null);
    }
  }

  protected tgl(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
