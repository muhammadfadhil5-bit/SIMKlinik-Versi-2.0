import { Component, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Eye, EyeOff, KeyRound, LucideAngularModule } from 'lucide-angular';
import { ApiError } from '../../core/api';
import { Auth, halamanAwal } from '../../core/auth';
import { Outlet } from '../../core/outlet';

// Ganti password sendiri. Akun yang dibuat HR di cloud masuk dengan password awal dan diarahkan ke sini
// (server menolak API lain sampai password diganti). Petugas lain juga boleh membuka halaman ini.
@Component({
  selector: 'app-ganti-password',
  imports: [FormsModule, LucideAngularModule],
  template: `
    <main class="min-h-screen grid place-items-center p-4 py-10 bg-linear-to-br from-primary/5 via-base-200 to-primary/40">
      <section class="w-full max-w-sm bg-base-100 rounded-box shadow-xl p-7">
        <div class="text-center">
          <div class="mx-auto grid place-items-center size-14 rounded-full bg-primary/10 text-primary">
            <lucide-icon [img]="ikon.KeyRound" class="size-6" />
          </div>
          <h1 class="mt-4 text-xl font-bold text-primary">Ganti kata sandi</h1>
          @if (auth.user()?.wajibGantiPassword) {
            <p class="text-xs text-base-content/70 mt-1">Akun Anda dibuat oleh HR pusat dengan kata sandi awal. Buat kata sandi baru sebelum mulai bekerja.</p>
          } @else {
            <p class="text-xs text-base-content/70 mt-1">{{ auth.user()?.namaLengkap }}</p>
          }
        </div>

        @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mt-5">{{ galat() }}</p> }

        <form (ngSubmit)="simpan()" class="space-y-4 mt-6" novalidate>
          <div>
            <label for="lama" class="block text-xs font-semibold mb-1.5">Kata sandi saat ini</label>
            <input id="lama" class="input w-full" [type]="lihat() ? 'text' : 'password'" name="lama" [(ngModel)]="lama" autocomplete="current-password" autofocus />
          </div>
          <div>
            <label for="baru" class="block text-xs font-semibold mb-1.5">Kata sandi baru <span class="font-normal text-base-content/60">(minimal 8 karakter)</span></label>
            <input id="baru" class="input w-full" [type]="lihat() ? 'text' : 'password'" name="baru" [(ngModel)]="baru" autocomplete="new-password" />
          </div>
          <div>
            <label for="ulang" class="block text-xs font-semibold mb-1.5">Ulangi kata sandi baru</label>
            <input id="ulang" class="input w-full" [type]="lihat() ? 'text' : 'password'" name="ulang" [(ngModel)]="ulang" autocomplete="new-password" />
          </div>
          <label class="flex items-center gap-2 text-xs text-base-content/70 cursor-pointer w-fit">
            <input type="checkbox" class="checkbox checkbox-xs" [checked]="lihat()" (change)="lihat.set(!lihat())" />
            Tampilkan kata sandi
          </label>
          <button class="btn btn-primary btn-block" [disabled]="menyimpan()">
            @if (menyimpan()) { <span class="loading loading-spinner loading-sm" aria-hidden="true"></span> Menyimpan... } @else { Simpan kata sandi }
          </button>
          <button type="button" class="btn btn-ghost btn-sm btn-block" (click)="keluar()">Keluar</button>
        </form>
      </section>
    </main>
  `,
})
export class GantiPassword {
  protected readonly auth = inject(Auth);
  private readonly outlet = inject(Outlet);
  private readonly router = inject(Router);
  protected readonly ikon = { Eye, EyeOff, KeyRound };

  protected lama = '';
  protected baru = '';
  protected ulang = '';
  protected readonly lihat = signal(false);
  protected readonly galat = signal('');
  protected readonly menyimpan = signal(false);

  constructor() {
    effect(() => {
      if (!this.auth.memuat() && !this.auth.user()) this.router.navigateByUrl('/staff/login', { replaceUrl: true });
    });
  }

  protected async simpan() {
    if (!this.lama || !this.baru) return this.galat.set('Isi kata sandi saat ini dan kata sandi baru.');
    if (this.baru.length < 8) return this.galat.set('Kata sandi baru minimal 8 karakter.');
    if (this.baru !== this.ulang) return this.galat.set('Ulangan kata sandi baru tidak sama.');
    this.galat.set('');
    this.menyimpan.set(true);
    try {
      const u = await this.auth.gantiPassword(this.lama, this.baru);
      this.router.navigateByUrl(halamanAwal(u.roles, this.outlet.modeOutlet()), { replaceUrl: true });
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Kata sandi gagal diganti.');
    } finally {
      this.menyimpan.set(false);
    }
  }

  protected keluar() {
    this.auth.keluar();
    this.router.navigateByUrl('/staff/login');
  }
}
