import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { LABEL_MUTASI, Mutasi, jamTanggal } from '../../core/layanan';
import { Obat } from '../../core/model';
import { PageHeader } from '../../shared/ui';

type Tab = 'opname' | 'terima' | 'sesuai' | 'batch' | 'kartu';
interface Batch { id: number; obatId: number; obat: string; noBatch: string; kedaluwarsa: string | null; sisa: number; sumber: string; sisaHari: number | null; status: string }
interface Retur { id: number; nomor: string; waktu: string; alasan: string; olehNama: string; item: { namaObat: string; noBatch: string; jumlah: number }[] }

// Stok farmasi klinik: stok opname (hitung fisik), penerimaan barang, dan kartu stok (riwayat mutasi).
// Semua perubahan stok tercatat siapa, kapan, berapa, dan sisa sesudahnya.
@Component({
  selector: 'app-stok-farmasi',
  imports: [FormsModule, PageHeader],
  template: `
    <app-page-header judul="Stok Farmasi" sub="Stok opname, penerimaan barang, dan kartu stok obat farmasi klinik." />
    <div role="tablist" class="tabs tabs-box w-fit mb-4">
      <button role="tab" class="tab" [class.tab-active]="tab() === 'opname'" (click)="tab.set('opname')">Stok &amp; opname</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'terima'" (click)="tab.set('terima')">Penerimaan barang</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'sesuai'" (click)="tab.set('sesuai')">Penyesuaian</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'batch'" (click)="tab.set('batch'); muatBatch()">Batch &amp; kedaluwarsa @if (jumlahPeringatan()) { <span class="badge badge-sm badge-error ml-1">{{ jumlahPeringatan() }}</span> }</button>
      <button role="tab" class="tab" [class.tab-active]="tab() === 'kartu'" (click)="tab.set('kartu'); muatMutasi()">Kartu stok</button>
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @switch (tab()) {
      @case ('opname') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="p-4 border-b border-base-300 text-sm text-base-content/70">
            Isi kolom <b>Hitung fisik</b> hanya untuk obat yang sudah dihitung. Stok sistem akan disamakan dengan hasil hitung, selisihnya tercatat di kartu stok.
            Sebaiknya opname dilakukan saat farmasi tidak sedang menyerahkan obat.
          </div>
          <div class="overflow-x-auto">
            <table class="table">
              <thead><tr><th>Obat</th><th>Batch</th><th>Kedaluwarsa</th><th class="text-right">Stok sistem</th><th class="w-36">Hitung fisik</th><th class="text-right">Selisih</th></tr></thead>
              <tbody>
                @for (o of klinik.obat(); track o.id) {
                  <tr>
                    <td class="font-semibold">{{ o.nama }} <span class="text-xs font-normal text-base-content/60">/{{ o.satuan }}</span>
                      @if (o.stok < 50) { <span class="badge badge-xs badge-warning ml-1">menipis</span> }</td>
                    <td>{{ o.batch ?? '-' }}</td>
                    <td [class.text-error]="kedaluwarsaDekat(o)">{{ o.kedaluwarsa ?? '-' }}</td>
                    <td class="text-right tabular-nums">{{ o.stok }}</td>
                    <td><input type="number" min="0" class="input input-sm w-full" [name]="'fisik' + o.id" [ngModel]="fisik()[o.id]" (ngModelChange)="isiFisik(o.id, $event)" /></td>
                    <td class="text-right tabular-nums font-bold" [class]="warnaSelisih(o)">{{ teksSelisih(o) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          @if (bolehUbah()) {
            <div class="p-4 border-t border-base-300 flex flex-wrap gap-2 items-center">
              <input class="input input-sm flex-1 min-w-48" name="catatanOpname" maxlength="150" placeholder="Catatan (mis. opname akhir bulan)" [(ngModel)]="catatanOpname" />
              <button type="button" class="btn btn-primary btn-sm" [disabled]="menyimpan() || jumlahDiisi() === 0" (click)="simpanOpname()">Simpan opname ({{ jumlahDiisi() }} obat)</button>
            </div>
          }
        </section>
      }
      @case ('terima') {
        <section class="bg-base-100 border border-base-300 rounded-box p-5 max-w-xl">
          <h2 class="font-extrabold mb-3">Catat barang masuk</h2>
          @if (!bolehUbah()) { <p class="text-sm text-base-content/70">Hanya petugas farmasi yang mencatat penerimaan barang.</p> } @else {
            <form class="grid sm:grid-cols-2 gap-3" (ngSubmit)="terima()" novalidate>
              <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Obat</span>
                <select class="select w-full" name="obat" [(ngModel)]="masuk.obatId">
                  @for (o of klinik.obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }} (stok {{ o.stok }})</option> }
                </select></label>
              <label class="block"><span class="block text-sm font-semibold mb-1.5">Jumlah</span><input type="number" min="1" class="input w-full" name="jumlah" [(ngModel)]="masuk.jumlah" /></label>
              <label class="block"><span class="block text-sm font-semibold mb-1.5">Pemasok</span><input class="input w-full" name="pemasok" maxlength="150" [(ngModel)]="masuk.pemasok" placeholder="mis. Gudang pusat" /></label>
              <label class="block"><span class="block text-sm font-semibold mb-1.5">Nomor batch</span><input class="input w-full" name="batch" maxlength="30" [(ngModel)]="masuk.batch" /></label>
              <label class="block"><span class="block text-sm font-semibold mb-1.5">Kedaluwarsa</span><input type="month" class="input w-full" name="ed" [(ngModel)]="masuk.kedaluwarsa" /></label>
              <button class="btn btn-primary sm:col-span-2" [disabled]="menyimpan()">Simpan penerimaan</button>
            </form>
          }
        </section>
      }
      @case ('sesuai') {
        <!-- Ubah stok di luar penerimaan/opname: wajib alasan, tercatat di kartu stok & audit log. -->
        <section class="bg-base-100 border border-base-300 rounded-box p-4 max-w-2xl space-y-3">
          <label class="block"><span class="block text-sm font-semibold mb-1">Obat</span>
            <select class="select w-full" name="sObat" [(ngModel)]="sesuai.obatId" (ngModelChange)="pilihSesuai($event)">
              @for (o of klinik.obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }} (stok {{ o.stok }})</option> }
            </select></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Stok seharusnya</span><input type="number" min="0" class="input w-40" name="sStok" [(ngModel)]="sesuai.stokBaru" /></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Alasan (wajib)</span><input class="input w-full" name="sAlasan" maxlength="300" placeholder="mis. kemasan rusak, salah input penerimaan, hilang" [(ngModel)]="sesuai.alasan" /></label>
          <button type="button" class="btn btn-sm btn-primary" [disabled]="menyimpan() || !bolehUbah()" (click)="simpanSesuai()">Simpan penyesuaian</button>
        </section>
      }
      @case ('batch') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="flex flex-wrap items-center gap-2 p-3 border-b border-base-300">
            <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [checked]="hanyaPeringatan()" (change)="hanyaPeringatan.set(!hanyaPeringatan()); muatBatch()" /> Hanya kedaluwarsa & mendekati ED (≤ {{ edHari() }} hari)</label>
            @if (adminCabang()) {
              <label class="flex items-center gap-1 text-xs">batas <input type="number" min="7" max="730" class="input input-xs w-20" aria-label="Batas hari peringatan" [ngModel]="edHari()" (change)="ubahEdHari($any($event.target).value)" /> hari</label>
            }
            <span class="flex-1"></span>
            <span class="text-xs text-base-content/60">Batch kedaluwarsa tidak bisa diserahkan ke pasien. Centang untuk retur ke Gudang Pusat.</span>
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th></th><th>Obat</th><th>Batch</th><th>Kedaluwarsa</th><th class="text-right">Sisa</th><th>Status</th><th class="text-right">Jumlah retur</th></tr></thead>
              <tbody>
                @for (b of batch(); track b.id) {
                  <tr>
                    <td><input type="checkbox" class="checkbox checkbox-sm" [disabled]="!bolehRetur()" [checked]="pilihRetur[b.id] !== undefined" (change)="centangRetur(b)" [attr.aria-label]="'Retur batch ' + b.noBatch" /></td>
                    <td class="font-semibold">{{ b.obat }}</td><td class="font-mono text-xs">{{ b.noBatch }}</td>
                    <td class="tabular-nums">{{ b.kedaluwarsa ?? '-' }}@if (b.sisaHari !== null) { <span class="block text-xs text-base-content/60">{{ b.sisaHari < 0 ? (-b.sisaHari) + ' hari lalu' : b.sisaHari + ' hari lagi' }}</span> }</td>
                    <td class="text-right tabular-nums">{{ b.sisa }}</td>
                    <td><span class="badge badge-sm" [class]="b.status === 'Kedaluwarsa' ? 'badge-error' : b.status === 'Mendekati ED' ? 'badge-warning badge-soft' : 'badge-success badge-soft'">{{ b.status }}</span></td>
                    <td class="text-right">@if (pilihRetur[b.id] !== undefined) { <input type="number" min="1" [max]="b.sisa" class="input input-xs w-20 text-right" [attr.aria-label]="'Jumlah retur ' + b.noBatch" [(ngModel)]="pilihRetur[b.id]" /> }</td>
                  </tr>
                } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Tidak ada batch{{ hanyaPeringatan() ? ' yang perlu perhatian' : '' }}.</td></tr> }
              </tbody>
            </table>
          </div>
          @if (jumlahDipilihRetur()) {
            <div class="flex flex-wrap gap-2 p-3 border-t border-base-300">
              <input class="input input-sm flex-1 min-w-60" maxlength="300" placeholder="Alasan retur (wajib): kedaluwarsa, rusak, salah kirim..." aria-label="Alasan retur" [(ngModel)]="alasanRetur" />
              <button type="button" class="btn btn-sm btn-warning" [disabled]="menyimpan()" (click)="kirimRetur()">Retur {{ jumlahDipilihRetur() }} batch ke Gudang Pusat</button>
            </div>
          }
        </section>
        @if (retur().length) {
          <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto mt-4">
            <h2 class="font-extrabold px-4 pt-4">Riwayat retur ke pusat</h2>
            <table class="table table-sm"><thead><tr><th>Nomor</th><th>Waktu</th><th>Obat · batch</th><th>Alasan</th><th>Oleh</th></tr></thead>
              <tbody>@for (r of retur(); track r.id) {
                <tr><td class="font-semibold">{{ r.nomor }}</td><td class="text-xs">{{ jam(r.waktu) }}</td>
                  <td class="text-xs">@for (i of r.item; track $index) { <div>{{ i.namaObat }} · {{ i.noBatch }} ×{{ i.jumlah }}</div> }</td><td class="text-xs">{{ r.alasan }}</td><td class="text-xs">{{ r.olehNama }}</td></tr>
              }</tbody></table>
          </section>
        }
      }
      @case ('kartu') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="p-4 border-b border-base-300 flex flex-wrap gap-2 items-center">
            <select class="select select-sm" name="filterObat" [ngModel]="filterObat()" (ngModelChange)="filterObat.set($event); muatMutasi()">
              <option [ngValue]="null">Semua obat</option>
              @for (o of klinik.obat(); track o.id) { <option [ngValue]="o.id">{{ o.nama }}</option> }
            </select>
            <span class="text-xs text-base-content/60">200 mutasi terbaru</span>
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Waktu</th><th>Obat</th><th>Jenis</th><th class="text-right">Jumlah</th><th class="text-right">Sisa</th><th>Keterangan</th><th>Oleh</th></tr></thead>
              <tbody>
                @for (m of mutasi(); track m.id) {
                  <tr>
                    <td class="whitespace-nowrap tabular-nums">{{ jam(m.waktu) }}</td><td>{{ m.obat }}</td><td>{{ labelMutasi[m.jenis] }}</td>
                    <td class="text-right tabular-nums font-bold" [class]="m.jumlah > 0 ? 'text-success' : 'text-error'">{{ m.jumlah > 0 ? '+' : '' }}{{ m.jumlah }}</td>
                    <td class="text-right tabular-nums">{{ m.stokSesudah }}</td><td>{{ m.keterangan ?? '-' }}</td><td>{{ m.oleh ?? '-' }}</td>
                  </tr>
                } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Belum ada mutasi stok.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
  `,
})
export class StokFarmasi {
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  protected readonly labelMutasi = LABEL_MUTASI;
  protected readonly jam = jamTanggal;

  protected readonly tab = signal<Tab>('opname');
  protected readonly fisik = signal<Record<number, number | null>>({});
  protected catatanOpname = '';
  protected masuk = { obatId: 0, jumlah: 0, pemasok: '', batch: '', kedaluwarsa: '' };
  protected readonly mutasi = signal<Mutasi[]>([]);
  protected readonly filterObat = signal<number | null>(null);
  protected readonly menyimpan = signal(false);
  protected readonly galat = signal('');
  /** Kepala klinik hanya melihat; farmasi dan superadmin boleh mengubah stok. */
  // ---- Penyesuaian, batch & retur ----
  protected sesuai = { obatId: 0, stokBaru: 0, alasan: '' };
  protected readonly batch = signal<Batch[]>([]);
  protected readonly retur = signal<Retur[]>([]);
  protected readonly hanyaPeringatan = signal(true);
  protected readonly edHari = signal(90);
  protected readonly jumlahPeringatan = signal(0);
  protected pilihRetur: Record<number, number | undefined> = {};
  protected alasanRetur = '';
  protected readonly adminCabang = () => this.auth.user()?.roles.includes('Admin') ?? false;
  protected readonly bolehRetur = () => (this.auth.user()?.roles ?? []).some((r) => ['Farmasi', 'Admin'].includes(r));
  protected readonly jumlahDipilihRetur = () => Object.values(this.pilihRetur).filter((v) => v !== undefined).length;

  protected pilihSesuai(id: number) { this.sesuai.stokBaru = this.klinik.obat().find((o) => o.id === id)?.stok ?? 0; }
  protected async simpanSesuai() {
    await this.jalankan(async () => {
      await this.api.post('/farmasi/penyesuaian', { obatId: this.sesuai.obatId, stokBaru: Number(this.sesuai.stokBaru), alasan: this.sesuai.alasan });
      this.sesuai.alasan = '';
      this.klinik.beriTahu('Penyesuaian stok tersimpan.');
    });
  }
  protected async muatBatch() {
    try {
      const [b, semua, r, atur] = await Promise.all([
        this.api.get<Batch[]>(`/farmasi/batch?hanyaPeringatan=${this.hanyaPeringatan()}`),
        this.api.get<Batch[]>('/farmasi/batch?hanyaPeringatan=true'),
        this.api.get<Retur[]>('/farmasi/retur-pusat'),
        this.api.get<{ peringatanEdHari: number }>('/farmasi/pengaturan'),
      ]);
      this.batch.set(b); this.jumlahPeringatan.set(semua.length); this.retur.set(r); this.edHari.set(atur.peringatanEdHari);
    } catch { /* biarkan */ }
  }
  protected async ubahEdHari(nilai: string) {
    await this.jalankan(async () => { await this.api.put('/farmasi/pengaturan', { peringatanEdHari: Number(nilai) }); await this.muatBatch(); });
  }
  protected centangRetur(b: Batch) {
    if (this.pilihRetur[b.id] !== undefined) { delete this.pilihRetur[b.id]; return; }
    this.pilihRetur[b.id] = b.sisa;
  }
  protected async kirimRetur() {
    const item = Object.entries(this.pilihRetur).filter(([, v]) => v !== undefined).map(([id, v]) => ({ batchId: Number(id), jumlah: Number(v) }));
    if (!confirm(`Retur ${item.length} batch ke Gudang Pusat? Stok farmasi berkurang sekarang.`)) return;
    await this.jalankan(async () => {
      await this.api.post('/farmasi/retur-pusat', { item, alasan: this.alasanRetur });
      this.pilihRetur = {};
      this.alasanRetur = '';
      this.klinik.beriTahu('Retur ke pusat tersimpan dan masuk antrean kiriman.');
      await this.muatBatch();
    });
  }

  protected readonly bolehUbah = computed(() => (this.auth.user()?.roles ?? []).some((r) => ['Farmasi', 'KepalaKlinik', 'Admin'].includes(r)));
  protected readonly jumlahDiisi = computed(() => Object.values(this.fisik()).filter((v) => v !== null && v !== undefined && `${v}` !== '').length);

  constructor() {
    // Kepala klinik / superadmin tidak memuat data obat lewat layanan pelayanan, jadi muat di sini.
    this.muatObat();
    this.muatBatch(); // lencana jumlah batch kedaluwarsa/mendekati ED di tab
  }

  private async muatObat() {
    try {
      const o = await this.api.get<Obat[]>('/pelayanan/obat');
      this.klinik.obat.set(o);
      if (!this.masuk.obatId) this.masuk.obatId = o[0]?.id ?? 0;
    } catch { /* tidak berhak / gagal: biarkan kosong */ }
  }

  protected isiFisik(id: number, nilai: number | string | null) {
    this.fisik.update((f) => ({ ...f, [id]: nilai === '' || nilai === null ? null : Number(nilai) }));
  }

  private selisih(o: Obat) {
    const f = this.fisik()[o.id];
    return f === null || f === undefined ? null : f - o.stok;
  }
  protected teksSelisih(o: Obat) {
    const s = this.selisih(o);
    return s === null ? '' : s > 0 ? `+${s}` : `${s}`;
  }
  protected warnaSelisih(o: Obat) {
    const s = this.selisih(o);
    return s === null || s === 0 ? '' : s > 0 ? 'text-success' : 'text-error';
  }
  protected kedaluwarsaDekat(o: Obat) {
    if (!o.kedaluwarsa) return false;
    const batas = new Date(); batas.setMonth(batas.getMonth() + 3);
    return o.kedaluwarsa <= `${batas.getFullYear()}-${String(batas.getMonth() + 1).padStart(2, '0')}`;
  }

  protected async simpanOpname() {
    const item = Object.entries(this.fisik()).filter(([, v]) => v !== null && v !== undefined)
      .map(([id, v]) => ({ obatId: Number(id), stokFisik: Number(v) }));
    if (item.some((i) => i.stokFisik < 0 || !Number.isInteger(i.stokFisik))) return this.galat.set('Hitung fisik harus bilangan bulat 0 atau lebih.');
    await this.jalankan(async () => {
      const h = await this.api.post<{ disesuaikan: number; sama: number }>('/farmasi/opname', { item, catatan: this.catatanOpname || null });
      this.fisik.set({});
      this.catatanOpname = '';
      this.klinik.beriTahu(`Opname tersimpan: ${h.disesuaikan} obat disesuaikan, ${h.sama} sudah sesuai.`);
    });
  }

  protected async terima() {
    if (!(Number(this.masuk.jumlah) > 0)) return this.galat.set('Jumlah minimal 1.');
    await this.jalankan(async () => {
      await this.api.post('/farmasi/terima', {
        obatId: Number(this.masuk.obatId), jumlah: Number(this.masuk.jumlah), pemasok: this.masuk.pemasok || null,
        batch: this.masuk.batch || null, kedaluwarsa: this.masuk.kedaluwarsa || null,
      });
      this.klinik.beriTahu('Penerimaan barang tercatat.');
      this.masuk = { ...this.masuk, jumlah: 0, pemasok: '', batch: '', kedaluwarsa: '' };
    });
  }

  protected async muatMutasi() {
    const f = this.filterObat();
    try { this.mutasi.set(await this.api.get<Mutasi[]>(`/farmasi/mutasi${f ? '?obatId=' + f : ''}`)); } catch { /* biarkan */ }
  }

  private async jalankan(aksi: () => Promise<void>) {
    this.menyimpan.set(true);
    this.galat.set('');
    try { await aksi(); await this.muatObat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Penyimpanan gagal.'); }
    finally { this.menyimpan.set(false); }
  }
}
