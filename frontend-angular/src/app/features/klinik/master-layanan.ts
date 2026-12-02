import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, Plus, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { Outlet } from '../../core/outlet';
import { PageHeader } from '../../shared/ui';

type Tab = 'lab' | 'tindakan' | 'kamar' | 'obat';
interface Lab { id: number; nama: string; harga: number; rujukan: string | null; aktif: boolean }
interface Tindakan { id: number; kode: string | null; nama: string; harga: number; aktif: boolean; kodeTarif: string | null; konteks: string; poliDiaturAdmin: boolean; poli: { poliId: number }[] }
interface PoliCabang { id: number; nama: string; aktif: boolean }
const LABEL_KONTEKS: Record<string, string> = { RJ: 'Rawat jalan', IGD: 'IGD', RI: 'Rawat inap' };
interface Kamar { id: number; kode: string; nama: string; kelas: string; tarifPerHari: number; jumlahBed: number; terisi: number; aktif: boolean; kodeTarif: string | null }
interface KelasKamar { kode: string; nama: string; kelas: string; tarifPerHari: number; tarifBpjs: number }
interface Obat { id: number; kodePusat: string | null; nama: string; satuan: string; harga: number; stok: number; aktif: boolean }

// Form satu jenis data; field yang tidak dipakai jenis lain dibiarkan kosong.
interface Form { id: number | null; kode: string; nama: string; harga: number; rujukan: string; kodeTarif: string; jumlahBed: number; aktif: boolean; dariPusat: boolean }
const KOSONG: Form = { id: null, kode: '', nama: '', harga: 0, rujukan: '', kodeTarif: '', jumlahBed: 1, aktif: true, dariPusat: false };

// Master layanan cabang (admin cabang): pemeriksaan lab, tindakan, dan kamar rawat inap bisa ditambah/diubah/dinonaktifkan.
// "Hapus" = nonaktifkan supaya riwayat kunjungan & tagihan lama tetap utuh. Master obat dari pusat: hanya lihat.
@Component({
  selector: 'app-master-layanan',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Master Layanan" sub="Kelola pemeriksaan lab dan kamar cabang ini. Obat, tindakan, tarif & kelas kamar diatur Master Tarif pusat.">
      @if (tab() === 'lab' || tab() === 'kamar') { <button type="button" class="btn btn-sm btn-primary" (click)="buka(null)"><lucide-icon [img]="ikon.Plus" class="size-4" /> Tambah</button> }
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    <div role="tablist" class="tabs tabs-box mb-4 w-fit">
      @for (t of tabTersedia(); track t.id) {
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === t.id" (click)="pilihTab(t.id)">{{ t.nama }}</button>
      }
    </div>

    @if (form(); as f) {
      <section class="bg-base-100 border border-base-300 rounded-box p-4 mb-4">
        <h2 class="font-extrabold mb-2">{{ f.id ? 'Ubah' : 'Tambah' }} {{ judulTab() }}</h2>
        <div class="grid sm:grid-cols-2 lg:grid-cols-3 gap-3">
          @if (f.dariPusat) { <p class="text-sm text-base-content/70 sm:col-span-full">Tindakan ini dari Master Tarif pusat ({{ f.kode || 'tanpa ICD-9' }}): nama, kode, harga, dan aturan jasa medis diatur pusat. Cabang hanya mengatur aktif/nonaktif.</p> }
          @if (tab() !== 'lab') {
            <label class="block"><span class="block text-sm font-semibold mb-1">{{ tab() === 'kamar' ? 'Kode kamar' : 'Kode ICD-9 (opsional)' }}</span><input class="input w-full" name="kode" maxlength="20" [disabled]="f.dariPusat" [(ngModel)]="f.kode" /></label>
          }
          <label class="block"><span class="block text-sm font-semibold mb-1">Nama</span><input class="input w-full" name="nama" maxlength="150" [disabled]="f.dariPusat" [(ngModel)]="f.nama" /></label>
          @if (tab() !== 'kamar') {
            <label class="block"><span class="block text-sm font-semibold mb-1">Harga (Rp)</span><input type="number" min="0" class="input w-full" name="harga" [disabled]="f.dariPusat" [(ngModel)]="f.harga" /></label>
          }
          @if (tab() === 'lab') {
            <label class="block"><span class="block text-sm font-semibold mb-1">Nilai rujukan</span><input class="input w-full" name="rujukan" maxlength="200" placeholder="mis. 70-100 mg/dL" [(ngModel)]="f.rujukan" /></label>
          }
          @if (tab() === 'kamar') {
            <label class="block"><span class="block text-sm font-semibold mb-1">Kelas & tarif (Master Tarif pusat)</span>
              <select class="select w-full" name="kelas" [(ngModel)]="f.kodeTarif">
                <option value="">Pilih kelas</option>
                @for (k of kelasKamar(); track k.kode) { <option [value]="k.kode">{{ k.kelas }} · {{ rp(k.tarifPerHari) }}/hari</option> }
              </select></label>
            <label class="block"><span class="block text-sm font-semibold mb-1">Jumlah bed</span><input type="number" min="1" max="50" class="input w-full" name="bed" [(ngModel)]="f.jumlahBed" /></label>
          }
        </div>
        <label class="flex items-center gap-2 text-sm cursor-pointer mt-3"><input type="checkbox" class="checkbox checkbox-sm" name="aktif" [(ngModel)]="f.aktif" /> Aktif (bisa dipilih petugas)</label>
        <div class="flex gap-2 mt-3">
          <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpan(f)">Simpan</button>
          <button type="button" class="btn btn-sm btn-ghost" (click)="form.set(null)">Batal</button>
        </div>
      </section>
    }
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      <div class="overflow-x-auto">
        <table class="table table-sm">
          @switch (tab()) {
            @case ('lab') {
              <thead><tr><th>Pemeriksaan</th><th>Nilai rujukan</th><th class="text-right">Harga</th><th>Status</th><th></th></tr></thead>
              <tbody>
                @for (l of lab(); track l.id) {
                  <tr [class.opacity-60]="!l.aktif"><td class="font-semibold">{{ l.nama }}</td><td>{{ l.rujukan || '-' }}</td><td class="text-right tabular-nums">{{ rp(l.harga) }}</td>
                    <td>{{ l.aktif ? 'Aktif' : 'Nonaktif' }}</td>
                    <td class="text-right whitespace-nowrap"><button type="button" class="btn btn-xs btn-ghost" (click)="buka(l)">Ubah</button>
                      <button type="button" class="btn btn-xs btn-ghost" [disabled]="proses()" (click)="ubahAktif(l)">{{ l.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button></td></tr>
                } @empty { <tr><td colspan="5" class="text-center text-base-content/60 py-6">Belum ada pemeriksaan lab.</td></tr> }
              </tbody>
            }
            @case ('tindakan') {
              <thead><tr><th>Kode</th><th>Tindakan</th><th class="text-right">Harga</th><th>Konteks (pusat)</th><th>Poli (rawat jalan)</th><th>Status</th><th></th></tr></thead>
              <tbody>
                @for (t of tindakan(); track t.id) {
                  <tr [class.opacity-60]="!t.aktif"><td class="tabular-nums">{{ t.kode || '-' }}</td><td class="font-semibold">{{ t.nama }}@if (t.kodeTarif) { <span class="badge badge-xs badge-info badge-soft ml-1">pusat {{ t.kodeTarif }}</span> }</td><td class="text-right tabular-nums">{{ rp(t.harga) }}</td>
                    <td class="text-xs">@for (k of konteks(t); track k) { <span class="badge badge-xs mr-1">{{ labelKonteks[k] }}</span> }</td>
                    <td class="text-xs">
                      @if (!rawatJalan(t)) { <span class="text-base-content/50">- (bukan rawat jalan)</span> }
                      @else if (aturPoli() === t.id) {
                        <div class="flex flex-wrap gap-x-3 gap-y-1">
                          @for (p of poliCabang(); track p.id) { <label class="flex items-center gap-1"><input type="checkbox" class="checkbox checkbox-xs" [checked]="pilihPoli.has(p.id)" (change)="togglePoli(p.id)" /> {{ p.nama }}</label> }
                        </div>
                        <button type="button" class="btn btn-xs btn-primary mt-1" [disabled]="proses()" (click)="simpanPoli(t)">Simpan</button>
                        <button type="button" class="btn btn-xs btn-ghost mt-1" (click)="aturPoli.set(null)">Batal</button>
                      } @else {
                        {{ namaPoli(t) || 'belum ada poli' }}@if (!t.poliDiaturAdmin) { <span class="text-base-content/50"> (otomatis)</span> }
                        <button type="button" class="btn btn-xs btn-ghost" (click)="bukaPoli(t)">Atur</button>
                      }
                    </td>
                    <td>{{ t.aktif ? 'Aktif' : 'Nonaktif' }}</td>
                    <td class="text-right whitespace-nowrap"><button type="button" class="btn btn-xs btn-ghost" (click)="buka(t)">Ubah</button>
                      <button type="button" class="btn btn-xs btn-ghost" [disabled]="proses()" (click)="ubahAktif(t)">{{ t.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button></td></tr>
                } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Belum ada tindakan.</td></tr> }
              </tbody>
            }
            @case ('kamar') {
              <thead><tr><th>Kode</th><th>Kamar</th><th>Kelas</th><th class="text-right">Tarif/hari</th><th>Bed</th><th>Status</th><th></th></tr></thead>
              <tbody>
                @for (k of kamar(); track k.id) {
                  <tr [class.opacity-60]="!k.aktif"><td>{{ k.kode }}</td><td class="font-semibold">{{ k.nama }}</td><td>{{ k.kelas }}</td><td class="text-right tabular-nums">{{ rp(k.tarifPerHari) }}</td>
                    <td class="tabular-nums">{{ k.terisi }}/{{ k.jumlahBed }} terisi</td><td>{{ k.aktif ? 'Aktif' : 'Nonaktif' }}</td>
                    <td class="text-right whitespace-nowrap"><button type="button" class="btn btn-xs btn-ghost" (click)="buka(k)">Ubah</button>
                      <button type="button" class="btn btn-xs btn-ghost" [disabled]="proses() || (k.aktif && k.terisi > 0)" (click)="ubahAktif(k)">{{ k.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button></td></tr>
                } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Belum ada kamar.</td></tr> }
              </tbody>
            }
            @case ('obat') {
              <thead><tr><th>Kode pusat</th><th>Obat</th><th>Satuan</th><th class="text-right">Harga</th><th class="text-right">Stok</th><th>Status</th></tr></thead>
              <tbody>
                @for (o of obat(); track o.id) {
                  <tr [class.opacity-60]="!o.aktif"><td class="tabular-nums">{{ o.kodePusat || '-' }}</td><td class="font-semibold">{{ o.nama }}</td><td>{{ o.satuan }}</td>
                    <td class="text-right tabular-nums">{{ rp(o.harga) }}</td><td class="text-right tabular-nums">{{ o.stok }}</td><td>{{ o.aktif ? 'Aktif' : 'Nonaktif' }}</td></tr>
                } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-6">Belum ada obat dari pusat. Tunggu sinkron.</td></tr> }
              </tbody>
            }
          }
        </table>
      </div>
      @if (tab() === 'obat') {
        <p class="text-xs text-base-content/60 p-4 border-t border-base-300">Hanya lihat. Obat baru dan harga diatur manajemen pusat; cabang menerima lewat sinkron otomatis. Stok bertambah lewat penerimaan barang di Stok Farmasi (hanya obat yang ada di master pusat).</p>
      }
    </section>
  `,
})
export class MasterLayanan {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  private readonly outlet = inject(Outlet);
  protected readonly ikon = { Plus, RefreshCw };
  protected readonly tab = signal<Tab>('lab');
  protected readonly lab = signal<Lab[]>([]);
  protected readonly tindakan = signal<Tindakan[]>([]);
  // Pemetaan tindakan ↔ poli (Admin cabang); konteks layanan (rawat jalan/IGD/rawat inap) diatur pusat di Master Tarif.
  protected readonly poliCabang = signal<PoliCabang[]>([]);
  protected readonly aturPoli = signal<number | null>(null);
  protected pilihPoli = new Set<number>();
  protected readonly labelKonteks = LABEL_KONTEKS;
  protected konteks(t: Tindakan) { return (t.konteks || 'RJ,IGD,RI').split(',').filter(Boolean); }
  protected rawatJalan(t: Tindakan) { return this.konteks(t).includes('RJ'); }
  protected namaPoli(t: Tindakan) { return t.poli.map((p) => this.poliCabang().find((x) => x.id === p.poliId)?.nama ?? '?').join(', '); }
  protected bukaPoli(t: Tindakan) { this.pilihPoli = new Set(t.poli.map((p) => p.poliId)); this.aturPoli.set(t.id); }
  protected togglePoli(id: number) { if (this.pilihPoli.has(id)) this.pilihPoli.delete(id); else this.pilihPoli.add(id); }
  protected async simpanPoli(t: Tindakan) {
    await this.jalankan(() => this.api.put(`/admin/tindakan/${t.id}/poli`, { poliIds: [...this.pilihPoli] }), `Poli ${t.nama} disimpan.`);
    this.aturPoli.set(null);
  }
  protected readonly kamar = signal<Kamar[]>([]);
  protected readonly kelasKamar = signal<KelasKamar[]>([]);
  protected readonly obat = signal<Obat[]>([]);
  protected readonly form = signal<Form | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  protected readonly tabTersedia = computed(() => {
    const info = this.outlet.info();
    if (info.jenis === 'apotek') return [{ id: 'obat' as Tab, nama: 'Obat pusat' }];
    const t: { id: Tab; nama: string }[] = [{ id: 'lab', nama: 'Pemeriksaan lab' }, { id: 'tindakan', nama: 'Tindakan' }];
    if (info.rawatInap) t.push({ id: 'kamar', nama: 'Kamar rawat inap' });
    t.push({ id: 'obat', nama: 'Obat pusat' });
    return t;
  });
  protected readonly judulTab = computed(() => ({ lab: 'pemeriksaan lab', tindakan: 'tindakan', kamar: 'kamar', obat: 'obat' })[this.tab()]);

  constructor() {
    if (this.outlet.info().jenis === 'apotek') this.tab.set('obat');
    this.muat();
  }

  protected pilihTab(t: Tab) { this.tab.set(t); this.form.set(null); this.galat.set(''); this.muat(); }

  protected async muat() {
    try {
      switch (this.tab()) {
        case 'lab': this.lab.set(await this.api.get<Lab[]>('/admin/lab')); break;
        case 'tindakan':
          this.tindakan.set(await this.api.get<Tindakan[]>('/admin/tindakan'));
          this.poliCabang.set((await this.api.get<PoliCabang[]>('/poli')).filter((p) => p.aktif));
          break;
        case 'kamar':
          this.kamar.set(await this.api.get<Kamar[]>('/admin/kamar'));
          this.kelasKamar.set(await this.api.get<KelasKamar[]>('/admin/kelas-kamar'));
          break;
        case 'obat': this.obat.set(await this.api.get<Obat[]>('/admin/obat')); break;
      }
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Data gagal dimuat.'); }
  }

  protected buka(x: Lab | Tindakan | Kamar | null) {
    this.galat.set('');
    if (!x) { this.form.set({ ...KOSONG }); return; }
    const a = x as Partial<Lab & Tindakan & Kamar>;
    this.form.set({
      id: x.id, kode: a.kode ?? '', nama: x.nama, harga: a.harga ?? a.tarifPerHari ?? 0, rujukan: a.rujukan ?? '',
      kodeTarif: a.kodeTarif ?? '', jumlahBed: a.jumlahBed ?? 1, aktif: x.aktif, dariPusat: this.tab() === 'tindakan' && !!a.kodeTarif,
    });
  }

  private isi(f: Form) {
    switch (this.tab()) {
      case 'lab': return { nama: f.nama, harga: Number(f.harga), rujukan: f.rujukan || null, aktif: f.aktif };
      case 'tindakan': return { kode: f.kode || null, nama: f.nama, harga: Number(f.harga), aktif: f.aktif };
      default: return { kode: f.kode, nama: f.nama, kodeTarif: f.kodeTarif, jumlahBed: Number(f.jumlahBed), aktif: f.aktif };
    }
  }

  protected async simpan(f: Form) {
    await this.jalankan(async () => {
      const jalur = `/admin/${this.tab()}`;
      if (f.id) await this.api.put(`${jalur}/${f.id}`, this.isi(f)); else await this.api.post(jalur, this.isi(f));
      this.form.set(null);
    }, 'Data tersimpan.');
  }

  protected async ubahAktif(x: Lab | Tindakan | Kamar) {
    if (!confirm(`${x.aktif ? 'Nonaktifkan' : 'Aktifkan'} ${x.nama}?`)) return;
    this.buka(x);
    const f = this.form()!;
    this.form.set(null);
    await this.jalankan(() => this.api.put(`/admin/${this.tab()}/${x.id}`, this.isi({ ...f, aktif: !x.aktif })), `${x.nama} ${x.aktif ? 'dinonaktifkan' : 'diaktifkan'}.`);
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected rp(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
}
