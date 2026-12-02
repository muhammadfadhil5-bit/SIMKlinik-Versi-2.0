import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Download, LucideAngularModule, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { PageHeader } from '../../shared/ui';

type Tab = 'profil' | 'cetak' | 'backup' | 'audit' | 'satusehat';
interface StatusSatuSehat { terpasang: boolean; lingkungan: string; organizationId: string | null; clientId: string | null; authUrl: string | null; baseUrl: string | null; tokenBerlakuSampai: string | null }
interface TesSatuSehat { berhasil: boolean; lingkungan: string; organizationId: string; namaOrganisasi: string | null; tokenBerlakuSampai: string | null }
interface Profil { kode: string; nama: string; alamat: string | null; telepon: string | null; jenis: string; namaDariPusat: boolean }
interface Cetak { lebarStrukMm: number; ukuranLabel: string; kopStruk: string | null; catatanKaki: string | null; cetakOtomatis: boolean }
interface Backup { nama: string; ukuranKb: number; dibuat: string }
interface Audit { id: number; waktu: string; olehNama: string; modul: string; objek: string; kolom: string; nilaiLama: string | null; nilaiBaru: string | null; alasan: string }

// Pengaturan cabang (admin cabang): profil outlet, printer, backup database lokal, dan audit log aksi admin.
@Component({
  selector: 'app-pengaturan-cabang',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Pengaturan Cabang" sub="Profil outlet, printer, backup database, dan catatan aksi admin di cabang ini." />

    <div role="tablist" class="tabs tabs-box mb-4 w-fit">
      @for (t of TAB; track t.id) {
        <button type="button" role="tab" class="tab" [class.tab-active]="tab() === t.id" (click)="pilih(t.id)">{{ t.nama }}</button>
      }
    </div>
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    @switch (tab()) {
      @case ('profil') {
        @if (profil(); as p) {
          <section class="bg-base-100 border border-base-300 rounded-box p-4 max-w-2xl space-y-3">
            <label class="block"><span class="block text-sm font-semibold mb-1">Nama {{ p.jenis.toLowerCase() }}</span>
              <input class="input w-full" [value]="p.nama" disabled />
              @if (p.namaDariPusat) { <span class="text-xs text-base-content/60">Nama cabang mengikuti data cabang di pusat (diubah SuperAdmin).</span> }</label>
            <label class="block"><span class="block text-sm font-semibold mb-1">Alamat</span><textarea class="textarea w-full" rows="2" name="alamat" maxlength="300" [(ngModel)]="p.alamat"></textarea></label>
            <label class="block"><span class="block text-sm font-semibold mb-1">Telepon</span><input class="input w-full" name="telepon" maxlength="30" [(ngModel)]="p.telepon" /></label>
            <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpanProfil(p)">Simpan profil</button>
          </section>
        }
      }
      @case ('cetak') {
        @if (cetak(); as c) {
          <section class="bg-base-100 border border-base-300 rounded-box p-4 max-w-2xl space-y-3">
            <div class="grid sm:grid-cols-2 gap-3">
              <label class="block"><span class="block text-sm font-semibold mb-1">Lebar kertas struk & tiket</span>
                <select class="select w-full" name="lebar" [(ngModel)]="c.lebarStrukMm"><option [ngValue]="58">58 mm</option><option [ngValue]="80">80 mm</option></select></label>
              <label class="block"><span class="block text-sm font-semibold mb-1">Ukuran label obat (mm)</span>
                <select class="select w-full" name="label" [(ngModel)]="c.ukuranLabel">
                  @for (u of UKURAN_LABEL; track u) { <option [value]="u">{{ u }}</option> }
                </select></label>
            </div>
            <label class="block"><span class="block text-sm font-semibold mb-1">Teks kop struk (di bawah nama cabang)</span><textarea class="textarea w-full" rows="2" name="kop" maxlength="300" placeholder="mis. Buka 07.00–21.00 · WA 08xx" [(ngModel)]="c.kopStruk"></textarea></label>
            <label class="block"><span class="block text-sm font-semibold mb-1">Catatan kaki struk</span><textarea class="textarea w-full" rows="2" name="kaki" maxlength="300" placeholder="mis. Terima kasih, semoga lekas sembuh" [(ngModel)]="c.catatanKaki"></textarea></label>
            <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" name="otomatis" [(ngModel)]="c.cetakOtomatis" /> Langsung buka dialog cetak saat halaman struk/tiket dibuka</label>
            <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpanCetak(c)">Simpan pengaturan printer</button>
          </section>
        }
      }
      @case ('backup') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden max-w-3xl">
          <div class="flex flex-wrap items-center gap-2 p-4 border-b border-base-300">
            <p class="text-sm flex-1 min-w-60">Backup database cabang ini disimpan di folder <code>backup</code> server lokal. Unduh dan simpan salinannya di tempat lain (flashdisk/drive).</p>
            <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="buatBackup()">{{ proses() ? 'Membuat backup…' : 'Buat backup sekarang' }}</button>
          </div>
          <table class="table table-sm">
            <thead><tr><th>File</th><th>Dibuat</th><th class="text-right">Ukuran</th><th></th></tr></thead>
            <tbody>
              @for (b of backup(); track b.nama) {
                <tr><td class="font-mono text-xs">{{ b.nama }}</td><td>{{ waktu(b.dibuat) }}</td><td class="text-right tabular-nums">{{ b.ukuranKb.toLocaleString('id-ID') }} KB</td>
                  <td class="text-right"><button type="button" class="btn btn-xs btn-ghost" (click)="unduh(b)"><lucide-icon [img]="ikon.Download" class="size-3.5" /> Unduh</button></td></tr>
              } @empty { <tr><td colspan="4" class="text-center text-base-content/60 py-6">Belum ada backup.</td></tr> }
            </tbody>
          </table>
        </section>
      }
      @case ('audit') {
        <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
          <div class="flex flex-wrap items-center gap-2 p-4 border-b border-base-300">
            <select class="select select-sm w-56" aria-label="Filter modul" [ngModel]="modul()" (ngModelChange)="modul.set($event); muat()">
              <option value="">Semua modul</option>
              @for (m of MODUL; track m) { <option [value]="m">{{ m }}</option> }
            </select>
            <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
            <span class="text-xs text-base-content/60">300 catatan terbaru</span>
          </div>
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Waktu</th><th>Oleh</th><th>Modul</th><th>Objek</th><th>Kolom</th><th>Lama</th><th>Baru</th><th>Alasan</th></tr></thead>
              <tbody>
                @for (a of audit(); track a.id) {
                  <tr><td class="whitespace-nowrap text-xs">{{ waktu(a.waktu) }}</td><td>{{ a.olehNama }}</td><td>{{ a.modul }}</td><td>{{ a.objek }}</td><td>{{ a.kolom }}</td>
                    <td class="text-xs">{{ a.nilaiLama ?? '-' }}</td><td class="text-xs">{{ a.nilaiBaru ?? '-' }}</td><td class="text-xs">{{ a.alasan || '-' }}</td></tr>
                } @empty { <tr><td colspan="8" class="text-center text-base-content/60 py-6">Belum ada catatan.</td></tr> }
              </tbody>
            </table>
          </div>
        </section>
      }
      @case ('satusehat') {
        <!-- Bridging SATUSEHAT (Kemenkes): kredensial diatur di file lokal satusehat.json di server, tidak lewat layar ini -->
        @if (ss(); as s) {
          <section class="bg-base-100 border border-base-300 rounded-box p-4 max-w-3xl space-y-3">
            @if (!s.terpasang) {
              <p class="alert alert-warning alert-soft text-sm">Bridging SATUSEHAT belum diatur untuk cabang ini, jadi pencarian IHS di pendaftaran masih simulasi.
                Isi <b>satusehat.json</b> di komputer server (contoh: satusehat.example.json) lalu jalankan ulang server.</p>
            } @else {
              @if (s.lingkungan === 'Production') { <p class="alert alert-error alert-soft text-sm">Mode <b>Production</b>: terhubung ke data pasien ASLI di SATUSEHAT.</p> }
              <table class="table table-sm">
                <tbody>
                  <tr><td class="w-48 font-semibold">Status</td><td><span class="badge badge-success badge-sm">Terpasang</span> · {{ s.lingkungan }}</td></tr>
                  <tr><td class="font-semibold">Organization ID</td><td class="font-mono">{{ s.organizationId }}</td></tr>
                  <tr><td class="font-semibold">Client ID</td><td class="font-mono">{{ s.clientId }}</td></tr>
                  <tr><td class="font-semibold">Auth URL</td><td class="font-mono text-xs">{{ s.authUrl }}</td></tr>
                  <tr><td class="font-semibold">Base URL (FHIR)</td><td class="font-mono text-xs">{{ s.baseUrl }}</td></tr>
                </tbody>
              </table>
              <div class="flex flex-wrap items-center gap-3">
                <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="tesSatuSehat()">Testing akses SATUSEHAT</button>
                <span class="text-xs text-base-content/60">Hanya meminta token dan membaca data organisasi; tidak mengirim data pasien.</span>
              </div>
              @if (tesSs(); as t) {
                <p class="alert alert-success alert-soft text-sm">Akses berhasil · {{ t.namaOrganisasi ?? 'organisasi ' + t.organizationId }} ({{ t.lingkungan }})@if (t.tokenBerlakuSampai) { · token berlaku sampai {{ jamToken(t.tokenBerlakuSampai) }} }</p>
              }
            }
          </section>
        }
      }
    }
  `,
})
export class PengaturanCabang {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { Download, RefreshCw };
  protected readonly TAB: { id: Tab; nama: string }[] = [
    { id: 'profil', nama: 'Profil outlet' }, { id: 'cetak', nama: 'Printer' }, { id: 'backup', nama: 'Backup database' }, { id: 'audit', nama: 'Audit log' },
    { id: 'satusehat', nama: 'SATUSEHAT' },
  ];
  protected readonly ss = signal<StatusSatuSehat | null>(null);
  protected readonly tesSs = signal<TesSatuSehat | null>(null);
  protected readonly UKURAN_LABEL = ['50x30', '60x40', '70x50', '40x30'];
  protected readonly MODUL = ['Akun', 'Jadwal Dokter', 'Master Poli', 'Master Lab', 'Master Tindakan', 'Master Kamar', 'Profil Outlet', 'Pengaturan Cetak', 'Backup', 'Kasir'];
  protected readonly tab = signal<Tab>('profil');
  protected readonly profil = signal<Profil | null>(null);
  protected readonly cetak = signal<Cetak | null>(null);
  protected readonly backup = signal<Backup[]>([]);
  protected readonly audit = signal<Audit[]>([]);
  protected readonly modul = signal('');
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  constructor() { this.muat(); }

  protected pilih(t: Tab) { this.tab.set(t); this.galat.set(''); this.muat(); }

  protected async muat() {
    try {
      switch (this.tab()) {
        case 'profil': this.profil.set(await this.api.get<Profil>('/admin/profil')); break;
        case 'cetak': this.cetak.set(await this.api.get<Cetak>('/pengaturan-cetak')); break;
        case 'backup': this.backup.set(await this.api.get<Backup[]>('/admin/backup')); break;
        case 'satusehat': this.ss.set(await this.api.get<StatusSatuSehat>('/satusehat/status')); break;
        case 'audit': this.audit.set(await this.api.get<Audit[]>(`/admin/audit${this.modul() ? '?modul=' + encodeURIComponent(this.modul()) : ''}`)); break;
      }
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Data gagal dimuat.'); }
  }

  /** Tes akses SATUSEHAT: token baru + baca Organization milik klinik (tanpa mengirim data). */
  protected async tesSatuSehat() {
    this.proses.set(true); this.galat.set(''); this.tesSs.set(null);
    try { this.tesSs.set(await this.api.post<TesSatuSehat>('/satusehat/tes', {})); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Tes akses SATUSEHAT gagal.'); }
    finally { this.proses.set(false); }
  }
  protected jamToken(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }

  protected simpanProfil(p: Profil) {
    return this.jalankan(async () => this.profil.set(await this.api.put<Profil>('/admin/profil', { alamat: p.alamat, telepon: p.telepon })), 'Profil outlet tersimpan.');
  }

  protected simpanCetak(c: Cetak) {
    return this.jalankan(async () => this.cetak.set(await this.api.put<Cetak>('/admin/cetak', { ...c, lebarStrukMm: Number(c.lebarStrukMm) })), 'Pengaturan printer tersimpan.');
  }

  protected buatBackup() {
    return this.jalankan(async () => {
      const b = await this.api.post<Backup>('/admin/backup', {});
      this.backup.update((d) => [b, ...d]);
    }, 'Backup selesai dibuat.');
  }

  protected async unduh(b: Backup) {
    try {
      const isi = await this.api.blob(`/admin/backup/${encodeURIComponent(b.nama)}`);
      const url = URL.createObjectURL(isi);
      const a = document.createElement('a');
      a.href = url;
      a.download = b.nama;
      a.click();
      setTimeout(() => URL.revokeObjectURL(url), 2000);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Backup gagal diunduh.'); }
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }); }
}
