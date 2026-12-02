import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, Plus, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { PageHeader } from '../../shared/ui';

interface DokterCabang { id: number; kodePusat: string | null; nama: string; nik: string | null; nomorStr: string; nomorSip: string | null; spesialisasi: string | null; aktif: boolean }
interface Jadwal {
  id: number; dokterId: number; dokter: string; dokterAktif: boolean; poliId: number; poli: string; hari: number[];
  jamMulai: string; jamSelesai: string; lamaSlotMenit: number; slot: string[]; aktif: boolean;
}

const NAMA_HARI = ['Min', 'Sen', 'Sel', 'Rab', 'Kam', 'Jum', 'Sab'];
const KOSONG = { id: null as number | null, dokterId: 0, poliId: 0, hari: [] as number[], jamMulai: '08.00', jamSelesai: '12.00', lamaSlotMenit: 30, aktif: true };

// Jadwal praktik dokter di cabang ini (admin cabang). Data dokter (nama, NIK, STR, SIP, spesialisasi, status) dari master pusat
// dan tidak bisa diubah di sini. Dokter yang dinonaktifkan pusat tidak bisa diberi jadwal aktif dan jadwalnya tidak tampil ke pasien.
@Component({
  selector: 'app-jadwal-dokter',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Jadwal Dokter" sub="Pilih dokter dari master pusat, lalu atur poli, hari, dan jam praktiknya di cabang ini.">
      <button type="button" class="btn btn-sm btn-primary" [disabled]="!dokterAktif().length" (click)="buka(null)"><lucide-icon [img]="ikon.Plus" class="size-4" /> Jadwal</button>
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    @if (form(); as f) {
      <section class="bg-base-100 border border-base-300 rounded-box p-4 mb-4">
        <h2 class="font-extrabold mb-2">{{ f.id ? 'Ubah jadwal' : 'Jadwal baru' }}</h2>
        <div class="grid sm:grid-cols-2 gap-3">
          <label class="block"><span class="block text-sm font-semibold mb-1">Dokter (master pusat)</span>
            <select class="select w-full" name="dokter" [(ngModel)]="f.dokterId">
              @for (d of dokterAktif(); track d.id) { <option [ngValue]="d.id">{{ d.nama }} · {{ d.spesialisasi ?? '-' }}</option> }
            </select></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Poli</span>
            <select class="select w-full" name="poli" [(ngModel)]="f.poliId">
              @for (p of poliAktif(); track p.id) { <option [ngValue]="p.id">{{ p.nama }}</option> }
            </select></label>
        </div>
        <p class="text-sm font-semibold mt-3 mb-1">Hari praktik</p>
        <div class="flex flex-wrap gap-2">
          @for (h of [1, 2, 3, 4, 5, 6, 0]; track h) {
            <label class="flex items-center gap-1.5 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [checked]="f.hari.includes(h)" (change)="centangHari(f.hari, h)" /> {{ namaHari[h] }}</label>
          }
        </div>
        <div class="grid grid-cols-3 gap-3 mt-3 max-w-lg">
          <label class="block"><span class="block text-sm font-semibold mb-1">Jam mulai</span><input class="input w-full" name="mulai" placeholder="08.00" maxlength="5" [(ngModel)]="f.jamMulai" /></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Jam selesai</span><input class="input w-full" name="selesai" placeholder="12.00" maxlength="5" [(ngModel)]="f.jamSelesai" /></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Menit / pasien</span><input type="number" min="5" max="240" class="input w-full" name="lama" [(ngModel)]="f.lamaSlotMenit" /></label>
        </div>
        <label class="flex items-center gap-2 text-sm cursor-pointer mt-3"><input type="checkbox" class="checkbox checkbox-sm" name="aktif" [(ngModel)]="f.aktif" /> Jadwal aktif</label>
        <div class="flex gap-2 mt-3">
          <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="simpan(f)">Simpan</button>
          <button type="button" class="btn btn-sm btn-ghost" (click)="form.set(null)">Batal</button>
        </div>
      </section>
    }
    @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mb-4">{{ galat() }}</p> }

    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      <h2 class="font-extrabold px-4 pt-4 pb-2">Jadwal praktik</h2>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Dokter</th><th>Poli</th><th>Hari</th><th>Jam</th><th>Slot</th><th>Status</th><th class="text-right">Aksi</th></tr></thead>
          <tbody>
            @for (j of jadwal(); track j.id) {
              <tr [class.opacity-60]="!j.aktif || !j.dokterAktif">
                <td class="font-semibold">{{ j.dokter }}</td>
                <td>{{ j.poli }}</td>
                <td>{{ hariTeks(j.hari) }}</td>
                <td class="tabular-nums whitespace-nowrap">{{ j.jamMulai }}–{{ j.jamSelesai }} · {{ j.lamaSlotMenit }} mnt</td>
                <td class="tabular-nums">{{ j.slot.length }}</td>
                <td>
                  @if (!j.dokterAktif) { <span class="badge badge-sm badge-error badge-soft">Dokter nonaktif di pusat</span> }
                  @else if (!j.aktif) { <span class="badge badge-sm badge-ghost">Nonaktif</span> }
                  @else { <span class="badge badge-sm badge-success badge-soft">Aktif</span> }
                </td>
                <td class="text-right whitespace-nowrap">
                  <button type="button" class="btn btn-xs btn-ghost" (click)="buka(j)">Ubah</button>
                  <button type="button" class="btn btn-xs btn-ghost text-error" [disabled]="proses()" (click)="hapus(j)">Hapus</button>
                </td>
              </tr>
            } @empty { <tr><td colspan="7" class="text-center text-base-content/60 py-6">Belum ada jadwal.</td></tr> }
          </tbody>
        </table>
      </div>
    </section>

    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden mt-4">
      <h2 class="font-extrabold px-4 pt-4">Master dokter dari pusat <span class="badge badge-sm badge-info badge-soft align-middle">hanya lihat</span></h2>
      <p class="text-xs text-base-content/60 px-4 pb-2">Tambah dokter, ubah data, atau nonaktifkan dilakukan manajemen pusat (HR: data pegawai dan kredensial STR/SIP). Cabang menerima otomatis lewat sinkron.</p>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Nama</th><th>NIK</th><th>STR</th><th>SIP</th><th>Spesialisasi</th><th>Status</th></tr></thead>
          <tbody>
            @for (d of dokter(); track d.id) {
              <tr [class.opacity-60]="!d.aktif">
                <td class="font-semibold">{{ d.nama }}@if (!d.kodePusat) { <span class="block text-xs text-base-content/60">data contoh lama</span> }</td>
                <td class="tabular-nums">{{ d.nik ?? '-' }}</td><td>{{ d.nomorStr }}</td><td>{{ d.nomorSip ?? '-' }}</td><td>{{ d.spesialisasi ?? '-' }}</td>
                <td>@if (d.aktif) { <span class="badge badge-sm badge-success badge-soft">Aktif</span> } @else { <span class="badge badge-sm badge-ghost">Nonaktif</span> }</td>
              </tr>
            } @empty { <tr><td colspan="6" class="text-center text-base-content/60 py-5">Belum ada data dokter dari pusat.</td></tr> }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class JadwalDokter {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { Plus, RefreshCw };
  protected readonly namaHari = NAMA_HARI;
  protected readonly dokter = signal<DokterCabang[]>([]);
  protected readonly jadwal = signal<Jadwal[]>([]);
  protected readonly form = signal<typeof KOSONG | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly dokterAktif = computed(() => this.dokter().filter((d) => d.aktif));
  protected readonly poliAktif = computed(() => this.klinik.poli().filter((p) => p.aktif));

  constructor() { this.muat(); }

  protected async muat() {
    try {
      const [d, j] = await Promise.all([this.api.get<DokterCabang[]>('/admin/dokter'), this.api.get<Jadwal[]>('/admin/jadwal')]);
      this.dokter.set(d);
      this.jadwal.set(j);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Data gagal dimuat.'); }
  }

  protected buka(j: Jadwal | null) {
    this.galat.set('');
    this.form.set(j
      ? { id: j.id, dokterId: j.dokterId, poliId: j.poliId, hari: [...j.hari], jamMulai: j.jamMulai, jamSelesai: j.jamSelesai, lamaSlotMenit: j.lamaSlotMenit, aktif: j.aktif }
      : { ...KOSONG, hari: [1, 2, 3, 4, 5], dokterId: this.dokterAktif()[0]?.id ?? 0, poliId: this.poliAktif()[0]?.id ?? 0 });
  }

  protected centangHari(hari: number[], h: number) {
    const i = hari.indexOf(h);
    if (i >= 0) hari.splice(i, 1); else hari.push(h);
  }

  protected async simpan(f: typeof KOSONG) {
    this.proses.set(true);
    this.galat.set('');
    try {
      const isi = { dokterId: f.dokterId, poliId: f.poliId, hari: f.hari, jamMulai: f.jamMulai, jamSelesai: f.jamSelesai, lamaSlotMenit: Number(f.lamaSlotMenit), aktif: f.aktif };
      if (f.id) await this.api.put(`/admin/jadwal/${f.id}`, isi); else await this.api.post('/admin/jadwal', isi);
      this.form.set(null);
      this.klinik.beriTahu('Jadwal tersimpan.');
      await this.muat();
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Jadwal gagal disimpan.'); }
    finally { this.proses.set(false); }
  }

  protected async hapus(j: Jadwal) {
    if (!confirm(`Hapus jadwal ${j.dokter} di ${j.poli} (${this.hariTeks(j.hari)} ${j.jamMulai}–${j.jamSelesai})?`)) return;
    this.proses.set(true);
    try { await this.api.delete(`/admin/jadwal/${j.id}`); this.klinik.beriTahu('Jadwal dihapus.'); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Jadwal gagal dihapus.'); }
    finally { this.proses.set(false); }
  }

  protected hariTeks(h: number[]) { return [...h].sort((a, b) => ((a + 6) % 7) - ((b + 6) % 7)).map((x) => NAMA_HARI[x]).join(', '); }
}
