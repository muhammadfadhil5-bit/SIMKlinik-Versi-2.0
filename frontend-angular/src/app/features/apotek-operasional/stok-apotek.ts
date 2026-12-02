import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { PageHeader } from '../../shared/ui';

type Tab = 'stok' | 'batch' | 'opname' | 'kartu' | 'retur' | 'pengaturan';
interface Stok { id: number; kodePusat: string | null; nama: string; kategori: string; satuan: string; stok: number; bolehDijual: number; kedaluwarsa: number; edTerdekat: string | null; mendekatiEd: boolean; aktif: boolean }
interface Batch { id: number; obatId: number; obat: string; noBatch: string; kedaluwarsa: string | null; sisa: number; sumber: string; sisaHari: number | null; status: string }
interface Kartu { id: number; waktu: string; obat: string; jenis: string; masuk: number; keluar: number; saldo: number; noBatch: string | null; referensi: string | null; oleh: string | null }
interface Retur { id: number; nomor: string; waktu: string; alasan: string; olehNama: string; item: { namaObat: string; noBatch: string; kedaluwarsa: string | null; jumlah: number }[] }
interface Pengaturan { peringatanEdHari: number; tarifRacik: number; kodeTarifRacik: string | null }

const JENIS: Record<string, string> = {
  MASUK: 'Penerimaan', TRANSFER_PUSAT: 'Transfer pusat', KELUAR_JUAL: 'Penjualan', KEMBALI_BATAL: 'Batal pesanan', OPNAME: 'Opname',
  KOREKSI: 'Penyesuaian', RETUR_JUAL: 'Retur pasien', RETUR_PUSAT: 'Retur ke pusat', RACIK: 'Peracikan',
};
const hariIni = () => new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);

// Stok apotek: setiap perubahan stok tercatat di kartu stok. Tidak ada ubah stok tanpa jejak: penyesuaian (alasan wajib) atau opname.
// Batch kedaluwarsa tidak bisa dijual (diblokir server) dan diretur ke Gudang Pusat.
@Component({
  selector: 'app-stok-apotek',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Stok Apotek" sub="Stok per batch & kedaluwarsa, penyesuaian, opname, kartu stok, dan retur ke Gudang Pusat.">
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    <div role="tablist" class="tabs tabs-box mb-4 w-fit flex-wrap">
      @for (t of TAB; track t.id) {
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === t.id" (click)="pilih(t.id)">{{ t.nama }}
          @if (t.id === 'batch' && jumlahPeringatan()) { <span class="badge badge-sm badge-error ml-1">{{ jumlahPeringatan() }}</span> }</button>
      }
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @switch (tab()) {
      @case ('stok') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="p-3 border-b border-base-300"><input type="search" class="input input-sm w-full max-w-sm" placeholder="Cari obat" aria-label="Cari obat" [ngModel]="cari()" (ngModelChange)="cari.set($event)" /></div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Obat</th><th class="text-right">Stok</th><th class="text-right">Boleh dijual</th><th>ED terdekat</th><th>Penyesuaian stok</th></tr></thead>
              <tbody>
                @for (o of stokTampil(); track o.id) {
                  <tr [class.opacity-60]="!o.aktif">
                    <td><span class="font-semibold">{{ o.nama }}</span><span class="block text-xs text-base-content/60">{{ o.kodePusat ?? '-' }} · {{ o.satuan }}</span></td>
                    <td class="text-right tabular-nums">{{ o.stok }}</td>
                    <td class="text-right tabular-nums">{{ o.bolehDijual }}@if (o.kedaluwarsa) { <span class="block text-xs text-error">{{ o.kedaluwarsa }} kedaluwarsa</span> }</td>
                    <td class="tabular-nums" [class.text-warning]="o.mendekatiEd">{{ o.edTerdekat ?? '-' }}@if (o.mendekatiEd) { <span class="badge badge-xs badge-warning ml-1">segera</span> }</td>
                    <td>
                      @if (sesuai()?.id === o.id) {
                        <div class="flex flex-wrap gap-1 items-center">
                          <input type="number" min="0" class="input input-xs w-20" aria-label="Stok baru" [(ngModel)]="stokBaru" />
                          <input class="input input-xs w-56" maxlength="300" placeholder="Alasan (wajib): salah hitung, rusak, hilang..." aria-label="Alasan penyesuaian" [(ngModel)]="alasan" />
                          <button type="button" class="btn btn-xs btn-primary" [disabled]="proses()" (click)="simpanPenyesuaian(o)">Simpan</button>
                          <button type="button" class="btn btn-xs btn-ghost" (click)="sesuai.set(null)">Batal</button>
                        </div>
                      } @else { <button type="button" class="btn btn-xs btn-ghost" (click)="mulaiSesuai(o)">Sesuaikan</button> }
                    </td>
                  </tr>
                } @empty { <tr><td colspan="5" class="text-center text-base-content/60 py-6">Tidak ada obat.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
      @case ('batch') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="flex flex-wrap items-center gap-2 p-3 border-b border-base-300">
            <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [checked]="hanyaPeringatan()" (change)="hanyaPeringatan.set(!hanyaPeringatan()); muat()" /> Hanya kedaluwarsa & mendekati ED (≤ {{ atur()?.peringatanEdHari ?? 90 }} hari)</label>
            <span class="flex-1"></span>
            @if (bolehRetur()) { <span class="text-xs text-base-content/60">Centang batch lalu isi jumlah untuk diretur ke Gudang Pusat.</span> }
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr>@if (bolehRetur()) { <th></th> }<th>Obat</th><th>Batch</th><th>Kedaluwarsa</th><th class="text-right">Sisa</th><th>Status</th><th>Asal</th>@if (bolehRetur()) { <th class="text-right">Jumlah retur</th> }</tr></thead>
              <tbody>
                @for (b of batch(); track b.id) {
                  <tr>
                    @if (bolehRetur()) { <td><input type="checkbox" class="checkbox checkbox-sm" [checked]="pilihRetur[b.id] !== undefined" (change)="centangRetur(b)" [attr.aria-label]="'Retur batch ' + b.noBatch" /></td> }
                    <td class="font-semibold">{{ b.obat }}</td><td class="font-mono text-xs">{{ b.noBatch }}</td>
                    <td class="tabular-nums">{{ b.kedaluwarsa ?? '-' }}@if (b.sisaHari !== null) { <span class="block text-xs text-base-content/60">{{ b.sisaHari < 0 ? (-b.sisaHari) + ' hari lalu' : b.sisaHari + ' hari lagi' }}</span> }</td>
                    <td class="text-right tabular-nums">{{ b.sisa }}</td>
                    <td><span class="badge badge-sm" [class]="b.status === 'Kedaluwarsa' ? 'badge-error' : b.status === 'Mendekati ED' ? 'badge-warning badge-soft' : 'badge-success badge-soft'">{{ b.status }}</span></td>
                    <td class="text-xs">{{ b.sumber }}</td>
                    @if (bolehRetur()) {
                      <td class="text-right">@if (pilihRetur[b.id] !== undefined) { <input type="number" min="1" [max]="b.sisa" class="input input-xs w-20 text-right" [attr.aria-label]="'Jumlah retur ' + b.noBatch" [(ngModel)]="pilihRetur[b.id]" /> }</td>
                    }
                  </tr>
                } @empty { <tr><td colspan="8" class="text-center text-base-content/60 py-6">Tidak ada batch{{ hanyaPeringatan() ? ' yang perlu perhatian' : '' }}.</td></tr> }
              </tbody>
            </table>
          </div>
          @if (bolehRetur() && jumlahDipilihRetur()) {
            <div class="flex flex-wrap gap-2 p-3 border-t border-base-300">
              <input class="input input-sm flex-1 min-w-60" maxlength="300" placeholder="Alasan retur ke pusat (wajib): kedaluwarsa, rusak, salah kirim..." aria-label="Alasan retur" [(ngModel)]="alasanRetur" />
              <button type="button" class="btn btn-sm btn-warning" [disabled]="proses()" (click)="kirimRetur()">Retur {{ jumlahDipilihRetur() }} batch ke Gudang Pusat</button>
            </div>
          }
        </section>
      }
      @case ('opname') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <p class="text-sm p-3 border-b border-base-300">Isi stok fisik hasil hitung. Selisih dengan stok sistem tampil langsung; yang berbeda disimpan sebagai penyesuaian <b>Opname</b> (kartu stok + audit log).</p>
          <div class="overflow-x-auto max-h-[60vh]">
            <table class="table table-sm table-pin-rows">
              <thead><tr><th>Obat</th><th class="text-right">Stok sistem</th><th class="text-right">Stok fisik</th><th class="text-right">Selisih</th></tr></thead>
              <tbody>
                @for (o of stok(); track o.id) {
                  <tr>
                    <td class="font-semibold">{{ o.nama }}</td><td class="text-right tabular-nums">{{ o.stok }}</td>
                    <td class="text-right"><input type="number" min="0" class="input input-xs w-24 text-right" [attr.aria-label]="'Stok fisik ' + o.nama" [ngModel]="fisik[o.id]" (ngModelChange)="fisik[o.id] = $event === '' || $event === null ? undefined : +$event" /></td>
                    <td class="text-right tabular-nums font-semibold" [class.text-error]="selisih(o) < 0" [class.text-success]="selisih(o) > 0">@if (fisik[o.id] !== undefined) { {{ selisih(o) > 0 ? '+' : '' }}{{ selisih(o) }} }</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <div class="flex flex-wrap gap-2 p-3 border-t border-base-300">
            <input class="input input-sm flex-1 min-w-60" maxlength="300" placeholder="Catatan opname (opsional)" aria-label="Catatan opname" [(ngModel)]="catatanOpname" />
            <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || !jumlahFisik()" (click)="simpanOpname()">Simpan opname ({{ jumlahFisik() }} obat dihitung)</button>
          </div>
          @if (hasilOpname(); as h) { <div class="p-3 text-sm border-t border-base-300"><b>{{ h.disesuaikan }}</b> disesuaikan, {{ h.sama }} sama.@for (x of h.selisih; track $index) { <div class="text-xs">{{ x }}</div> }</div> }
        </section>
      }
      @case ('kartu') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="flex flex-wrap items-end gap-2 p-3 border-b border-base-300">
            <label class="block"><span class="text-xs font-semibold">Obat</span>
              <select class="select select-sm w-64" aria-label="Pilih obat" [(ngModel)]="kartuObat" (ngModelChange)="muat()">
                <option [ngValue]="null">Semua obat</option>
                @for (o of stok(); track o.id) { <option [ngValue]="o.id">{{ o.nama }}</option> }
              </select></label>
            <label class="block"><span class="text-xs font-semibold">Dari</span><input type="date" class="input input-sm" [(ngModel)]="kartuDari" (ngModelChange)="muat()" /></label>
            <label class="block"><span class="text-xs font-semibold">Sampai</span><input type="date" class="input input-sm" [(ngModel)]="kartuSampai" (ngModelChange)="muat()" /></label>
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Waktu</th><th>Obat</th><th>Jenis</th><th class="text-right">Masuk</th><th class="text-right">Keluar</th><th class="text-right">Saldo</th><th>Batch</th><th>Referensi</th><th>User</th></tr></thead>
              <tbody>
                @for (k of kartu(); track k.id) {
                  <tr>
                    <td class="text-xs whitespace-nowrap">{{ waktu(k.waktu) }}</td><td class="font-semibold">{{ k.obat }}</td><td class="text-xs">{{ jenis(k.jenis) }}</td>
                    <td class="text-right tabular-nums text-success">{{ k.masuk || '' }}</td><td class="text-right tabular-nums text-error">{{ k.keluar || '' }}</td>
                    <td class="text-right tabular-nums font-semibold">{{ k.saldo }}</td><td class="font-mono text-xs">{{ k.noBatch ?? '-' }}</td>
                    <td class="text-xs">{{ k.referensi }}</td><td class="text-xs">{{ k.oleh ?? '-' }}</td>
                  </tr>
                } @empty { <tr><td colspan="9" class="text-center text-base-content/60 py-6">Belum ada mutasi pada periode ini.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
      @case ('retur') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-x-auto">
          <p class="text-sm p-3 border-b border-base-300">Retur dibuat dari tab <b>Batch & ED</b> (centang batch). Dikirim ke Gudang Pusat lewat sinkron; stok berkurang per batch dan tercatat di kartu stok.</p>
          <table class="table table-sm">
            <thead><tr><th>Nomor</th><th>Waktu</th><th>Obat · batch</th><th>Alasan</th><th>Oleh</th></tr></thead>
            <tbody>
              @for (r of retur(); track r.id) {
                <tr><td class="font-semibold">{{ r.nomor }}</td><td class="text-xs">{{ waktu(r.waktu) }}</td>
                  <td class="text-xs">@for (i of r.item; track $index) { <div>{{ i.namaObat }} · {{ i.noBatch }} ×{{ i.jumlah }}</div> }</td>
                  <td class="text-xs">{{ r.alasan }}</td><td class="text-xs">{{ r.olehNama }}</td></tr>
              } @empty { <tr><td colspan="5" class="text-center text-base-content/60 py-6">Belum ada retur ke pusat.</td></tr> }
            </tbody>
          </table>
        </section>
      }
      @case ('pengaturan') {
        @if (atur(); as a) {
          <section class="bg-base-100 border border-base-300 rounded-box p-4 max-w-xl space-y-3">
            <label class="block"><span class="block text-sm font-semibold mb-1">Peringatan mendekati kedaluwarsa (hari)</span>
              <input type="number" min="7" max="730" class="input w-40" [disabled]="!adminCabang()" [(ngModel)]="a.peringatanEdHari" /></label>
            @if (adminCabang()) { <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpanPengaturan(a)">Simpan</button> }
            @else { <p class="text-xs text-base-content/60">Diatur Admin cabang.</p> }
            <p class="text-sm border-t border-base-300 pt-3">Tarif jasa racik dari pusat: <b>{{ a.tarifRacik ? 'Rp' + a.tarifRacik.toLocaleString('id-ID') + ' per bungkus/kapsul' : 'belum ada' }}</b>@if (a.kodeTarifRacik) { ({{ a.kodeTarifRacik }}) }. Diatur di Master Tarif pusat.</p>
          </section>
        }
      }
    }
  `,
})
export class StokApotek {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { RefreshCw };
  protected readonly TAB: { id: Tab; nama: string }[] = [
    { id: 'stok', nama: 'Stok & penyesuaian' }, { id: 'batch', nama: 'Batch & ED' }, { id: 'opname', nama: 'Opname' },
    { id: 'kartu', nama: 'Kartu stok' }, { id: 'retur', nama: 'Retur ke pusat' }, { id: 'pengaturan', nama: 'Pengaturan' },
  ];
  protected readonly tab = signal<Tab>('stok');
  protected readonly stok = signal<Stok[]>([]);
  protected readonly batch = signal<Batch[]>([]);
  protected readonly kartu = signal<Kartu[]>([]);
  protected readonly retur = signal<Retur[]>([]);
  protected readonly atur = signal<Pengaturan | null>(null);
  protected readonly cari = signal('');
  protected readonly hanyaPeringatan = signal(true);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly sesuai = signal<Stok | null>(null);
  protected readonly hasilOpname = signal<{ disesuaikan: number; sama: number; selisih: string[] } | null>(null);
  protected stokBaru = 0;
  protected alasan = '';
  protected fisik: Record<number, number | undefined> = {};
  protected catatanOpname = '';
  protected pilihRetur: Record<number, number | undefined> = {};
  protected alasanRetur = '';
  protected kartuObat: number | null = null;
  protected kartuDari = hariIni().slice(0, 8) + '01';
  protected kartuSampai = hariIni();

  protected readonly stokTampil = computed(() => {
    const k = this.cari().trim().toLowerCase();
    return this.stok().filter((o) => !k || o.nama.toLowerCase().includes(k));
  });
  protected readonly jumlahPeringatan = computed(() => this.stok().filter((o) => o.kedaluwarsa > 0 || o.mendekatiEd).length);
  protected readonly adminCabang = () => this.auth.user()?.roles.includes('Admin') ?? false;
  protected readonly bolehRetur = () => this.auth.user()?.roles.includes('Apotek') ?? false;
  protected readonly jumlahFisik = () => Object.values(this.fisik).filter((v) => v !== undefined).length;
  protected readonly jumlahDipilihRetur = () => Object.values(this.pilihRetur).filter((v) => v !== undefined).length;

  constructor() { this.muat(); this.api.get<Pengaturan>('/apotek/stok/pengaturan').then((a) => this.atur.set(a)).catch(() => {}); }

  protected pilih(t: Tab) { this.tab.set(t); this.galat.set(''); this.muat(); }

  protected async muat() {
    try {
      if (['stok', 'opname', 'kartu'].includes(this.tab()) || !this.stok().length) this.stok.set(await this.api.get<Stok[]>('/apotek/stok'));
      switch (this.tab()) {
        case 'batch': this.batch.set(await this.api.get<Batch[]>(`/apotek/stok/batch?hanyaPeringatan=${this.hanyaPeringatan()}`)); break;
        case 'kartu': {
          const q = new URLSearchParams({ dari: this.kartuDari, sampai: this.kartuSampai });
          if (this.kartuObat) q.set('obatId', String(this.kartuObat));
          this.kartu.set(await this.api.get<Kartu[]>(`/apotek/stok/kartu?${q}`));
          break;
        }
        case 'retur': this.retur.set(await this.api.get<Retur[]>('/apotek/stok/retur-pusat')); break;
        case 'pengaturan': this.atur.set(await this.api.get<Pengaturan>('/apotek/stok/pengaturan')); break;
      }
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Data gagal dimuat.'); }
  }

  protected mulaiSesuai(o: Stok) { this.stokBaru = o.stok; this.alasan = ''; this.sesuai.set(o); }
  protected async simpanPenyesuaian(o: Stok) {
    await this.jalankan(() => this.api.post('/apotek/stok/penyesuaian', { obatId: o.id, stokBaru: Number(this.stokBaru), alasan: this.alasan }), `Stok ${o.nama} disesuaikan.`);
    this.sesuai.set(null);
  }

  protected selisih(o: Stok) { return (this.fisik[o.id] ?? o.stok) - o.stok; }
  protected async simpanOpname() {
    const item = Object.entries(this.fisik).filter(([, v]) => v !== undefined).map(([id, v]) => ({ obatId: Number(id), stokFisik: Number(v) }));
    if (!confirm(`Simpan opname ${item.length} obat? Obat yang berbeda akan disesuaikan dan tercatat di kartu stok.`)) return;
    await this.jalankan(async () => {
      this.hasilOpname.set(await this.api.post('/apotek/stok/opname', { item, catatan: this.catatanOpname || null }));
      this.fisik = {};
      this.catatanOpname = '';
    }, 'Opname tersimpan.');
  }

  protected centangRetur(b: Batch) {
    if (this.pilihRetur[b.id] !== undefined) { delete this.pilihRetur[b.id]; return; }
    this.pilihRetur[b.id] = b.sisa;
  }
  protected async kirimRetur() {
    const item = Object.entries(this.pilihRetur).filter(([, v]) => v !== undefined).map(([id, v]) => ({ batchId: Number(id), jumlah: Number(v) }));
    if (!confirm(`Retur ${item.length} batch ke Gudang Pusat? Stok apotek berkurang sekarang.`)) return;
    await this.jalankan(async () => {
      await this.api.post('/apotek/stok/retur-pusat', { item, alasan: this.alasanRetur });
      this.pilihRetur = {};
      this.alasanRetur = '';
    }, 'Retur ke pusat tersimpan dan masuk antrean kiriman.');
  }

  protected async simpanPengaturan(a: Pengaturan) {
    await this.jalankan(async () => { this.atur.set(await this.api.put<Pengaturan>('/apotek/stok/pengaturan', { peringatanEdHari: Number(a.peringatanEdHari) })); }, 'Pengaturan disimpan.');
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected jenis(j: string) { return JENIS[j] ?? j; }
  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
