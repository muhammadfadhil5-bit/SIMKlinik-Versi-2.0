import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { KeyRound, LucideAngularModule, Plus, RefreshCw } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { PERAN } from '../../data/klinik-data';
import { PageHeader } from '../../shared/ui';

interface Akun {
  id: string; nama: string; userName: string; peran: string[]; aktif: boolean; dariHr: boolean; wajibGantiPassword: boolean;
  terkunci: boolean; diresetOleh: string | null; diresetPada: string | null; bolehReset: boolean; bolehUbah: boolean; punyaPassword: boolean;
}
interface HasilReset { nama: string; userName: string; passwordSementara: string }

// Akun pegawai cabang, dikelola ADMIN CABANG. Akun dari HR pusat: peran & status diatur HR (admin hanya reset password).
// Akun lokal (dibuat di sini): admin bisa menambah, mengatur peran, menonaktifkan, dan reset password. Semua tercatat di audit log.
@Component({
  selector: 'app-akun',
  imports: [FormsModule, LucideAngularModule, PageHeader],
  template: `
    <app-page-header judul="Akun Pegawai" sub="Akun dari HR pusat dikelola HR; akun lokal dikelola admin cabang. Password sementara wajib diganti saat login.">
      <button type="button" class="btn btn-sm btn-primary" (click)="bukaTambah()"><lucide-icon [img]="ikon.Plus" class="size-4" /> Akun lokal</button>
      <button type="button" class="btn btn-sm btn-ghost" (click)="muat()" aria-label="Muat ulang"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /></button>
    </app-page-header>

    @if (hasil(); as h) {
      <!-- Password sementara hanya tampil sekali: berikan langsung ke pegawai -->
      <section role="alert" class="alert alert-success alert-soft mb-4 block">
        <p class="font-bold">Password sementara untuk {{ h.nama }} ({{ h.userName }})</p>
        <p class="text-3xl font-extrabold tracking-widest my-2 font-mono select-all">{{ h.passwordSementara }}</p>
        <p class="text-sm">Berikan langsung ke pegawai (jangan lewat grup chat). Hanya tampil sekali; wajib diganti saat login.</p>
        <button type="button" class="btn btn-sm mt-2" (click)="hasil.set(null)">Sudah saya berikan, tutup</button>
      </section>
    }

    @if (formTambah()) {
      <section class="bg-base-100 border border-base-300 rounded-box p-4 mb-4">
        <h2 class="font-extrabold mb-2">Akun lokal baru</h2>
        <div class="grid sm:grid-cols-2 gap-3">
          <label class="block"><span class="block text-sm font-semibold mb-1">Username</span><input class="input w-full" name="userName" maxlength="50" [(ngModel)]="baru.userName" /></label>
          <label class="block"><span class="block text-sm font-semibold mb-1">Nama lengkap</span><input class="input w-full" name="nama" maxlength="150" [(ngModel)]="baru.nama" /></label>
        </div>
        <p class="text-sm font-semibold mt-3 mb-1">Peran</p>
        <div class="flex flex-wrap gap-x-4 gap-y-1">
          @for (p of peranTersedia(); track p) {
            <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [checked]="baru.peran.includes(p)" (change)="centang(baru.peran, p)" /> {{ namaSatuPeran(p) }}</label>
          }
        </div>
        <div class="flex gap-2 mt-3">
          <button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="tambah()">Simpan dan buat password sementara</button>
          <button type="button" class="btn btn-sm btn-ghost" (click)="formTambah.set(false)">Batal</button>
        </div>
      </section>
    }

    <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
      <div class="flex flex-wrap items-center gap-2 p-4 border-b border-base-300">
        <input type="search" class="input input-sm flex-1 min-w-48" aria-label="Cari akun" placeholder="Cari nama atau username" [ngModel]="cari()" (ngModelChange)="cari.set($event)" />
        <label class="flex items-center gap-2 text-sm cursor-pointer"><input type="checkbox" class="checkbox checkbox-sm" [ngModel]="tampilNonaktif()" (ngModelChange)="tampilNonaktif.set($event)" /> Tampilkan nonaktif</label>
      </div>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Pegawai</th><th>Peran</th><th>Sumber</th><th>Status</th><th>Reset terakhir</th><th class="text-right">Aksi</th></tr></thead>
          <tbody>
            @for (a of daftar(); track a.id) {
              <tr [class.opacity-60]="!a.aktif">
                <td><span class="font-semibold">{{ a.nama }}</span><span class="block text-xs text-base-content/60">{{ a.userName }}</span></td>
                <td class="text-sm">
                  @if (ubahPeranId() === a.id) {
                    <div class="flex flex-wrap gap-x-3 gap-y-1">
                      @for (p of peranTersedia(); track p) {
                        <label class="flex items-center gap-1 text-xs cursor-pointer"><input type="checkbox" class="checkbox checkbox-xs" [checked]="peranEdit.includes(p)" (change)="centang(peranEdit, p)" /> {{ namaSatuPeran(p) }}</label>
                      }
                    </div>
                    <div class="flex gap-1 mt-1">
                      <button type="button" class="btn btn-xs btn-primary" [disabled]="proses()" (click)="simpanPeran(a)">Simpan</button>
                      <button type="button" class="btn btn-xs btn-ghost" (click)="ubahPeranId.set(null)">Batal</button>
                    </div>
                  } @else { {{ namaPeran(a.peran) }} }
                </td>
                <td><span class="badge badge-sm" [class]="a.dariHr ? 'badge-info badge-soft' : 'badge-ghost'">{{ a.dariHr ? 'HR pusat' : 'Lokal' }}</span></td>
                <td class="text-xs space-y-0.5">
                  @if (!a.aktif) { <span class="badge badge-sm badge-ghost">Nonaktif</span> } @else { <span class="badge badge-sm badge-success badge-soft">Aktif</span> }
                  @if (a.terkunci) { <span class="badge badge-sm badge-error badge-soft">Terkunci</span> }
                  @if (!a.punyaPassword) { <span class="badge badge-sm badge-info badge-soft">Belum diaktifkan</span> }
                  @else if (a.wajibGantiPassword) { <span class="badge badge-sm badge-warning badge-soft">Belum ganti password</span> }
                </td>
                <td class="text-xs">@if (a.diresetPada) { {{ waktu(a.diresetPada) }}<span class="block text-base-content/60">oleh {{ a.diresetOleh }}</span> } @else { - }</td>
                <td class="text-right whitespace-nowrap">
                  @if (a.bolehUbah && ubahPeranId() !== a.id) {
                    <button type="button" class="btn btn-xs btn-ghost" (click)="mulaiUbahPeran(a)">Atur peran</button>
                    <button type="button" class="btn btn-xs btn-ghost" [disabled]="proses()" (click)="ubahAktif(a)">{{ a.aktif ? 'Nonaktifkan' : 'Aktifkan' }}</button>
                  }
                  @if (a.bolehReset) {
                    <button type="button" class="btn btn-xs btn-outline" [disabled]="proses()" (click)="reset(a)"><lucide-icon [img]="ikon.KeyRound" class="size-3.5" /> {{ a.punyaPassword ? 'Reset password' : 'Buat password' }}</button>
                  }
                </td>
              </tr>
            } @empty {
              <tr><td colspan="6" class="text-center text-base-content/60 py-6">Tidak ada akun.</td></tr>
            }
          </tbody>
        </table>
      </div>
      @if (galat()) { <p role="alert" class="text-error text-sm font-semibold p-4">{{ galat() }}</p> }
    </section>
    <p class="text-xs text-base-content/60 mt-3">Akun dari HR pusat dibuat tanpa password: saat pegawai datang, klik <b>Buat password</b> dan berikan password sementara langsung ke pegawainya. Peran dan status akun HR diatur HR pusat. Password Admin cabang dan Kepala Klinik hanya bisa direset Super Admin pusat.</p>
  `,
})
export class AkunPegawai {
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly ikon = { KeyRound, Plus, RefreshCw };
  protected readonly akun = signal<Akun[]>([]);
  protected readonly peranTersedia = signal<string[]>([]);
  protected readonly cari = signal('');
  protected readonly tampilNonaktif = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly hasil = signal<HasilReset | null>(null);
  protected readonly formTambah = signal(false);
  protected readonly ubahPeranId = signal<string | null>(null);
  protected baru = { userName: '', nama: '', peran: [] as string[] };
  protected peranEdit: string[] = [];

  protected readonly daftar = computed(() => {
    const kata = this.cari().trim().toLowerCase();
    return this.akun().filter((a) => (this.tampilNonaktif() || a.aktif)
      && (!kata || a.nama.toLowerCase().includes(kata) || a.userName.toLowerCase().includes(kata)));
  });

  constructor() {
    this.muat();
    this.api.get<string[]>('/akun/peran').then((p) => this.peranTersedia.set(p)).catch(() => {});
  }

  protected async muat() {
    try { this.akun.set(await this.api.get<Akun[]>('/akun')); this.galat.set(''); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Daftar akun gagal dimuat.'); }
  }

  protected centang(daftar: string[], p: string) {
    const i = daftar.indexOf(p);
    if (i >= 0) daftar.splice(i, 1); else daftar.push(p);
  }

  protected bukaTambah() { this.baru = { userName: '', nama: '', peran: [] }; this.galat.set(''); this.formTambah.set(true); }

  protected async tambah() {
    await this.jalankan(async () => {
      this.hasil.set(await this.api.post<HasilReset>('/akun', this.baru));
      this.formTambah.set(false);
    }, 'Akun lokal dibuat.');
  }

  protected mulaiUbahPeran(a: Akun) { this.peranEdit = [...a.peran]; this.ubahPeranId.set(a.id); }

  protected simpanPeran(a: Akun) {
    return this.jalankan(async () => {
      await this.api.put(`/akun/${a.id}/peran`, { peran: this.peranEdit });
      this.ubahPeranId.set(null);
    }, `Peran ${a.nama} diperbarui.`);
  }

  protected ubahAktif(a: Akun) {
    if (!confirm(`${a.aktif ? 'Nonaktifkan' : 'Aktifkan'} akun ${a.nama} (${a.userName})?`)) return;
    return this.jalankan(() => this.api.post(`/akun/${a.id}/aktif`, { aktif: !a.aktif }), `Akun ${a.nama} ${a.aktif ? 'dinonaktifkan' : 'diaktifkan'}.`);
  }

  protected reset(a: Akun) {
    if (!confirm(a.punyaPassword
      ? `Buat password sementara untuk ${a.nama} (${a.userName})?\n\nPassword lama tidak berlaku lagi. Pastikan yang meminta benar pegawai ini.`
      : `Aktifkan akun ${a.nama} (${a.userName}) dengan password sementara?\n\nPastikan pegawainya hadir: berikan password langsung ke yang bersangkutan.`)) return;
    return this.jalankan(async () => { this.hasil.set(await this.api.post<HasilReset>(`/akun/${a.id}/reset-password`, {})); }, `Password ${a.nama} sudah direset.`);
  }

  private async jalankan(aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected namaSatuPeran(p: string) { return PERAN.find((x) => x.id === p)?.nama ?? p; }
  protected namaPeran(peran: string[]) { return peran.map((p) => this.namaSatuPeran(p)).join(', ') || '-'; }
  protected waktu(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }
}
