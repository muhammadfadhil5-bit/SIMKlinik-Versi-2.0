import { Component, ElementRef, effect, inject, isDevMode, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ArrowLeft, Eye, EyeOff, LucideAngularModule } from 'lucide-angular';
import { ApiError } from '../../core/api';
import { Auth, halamanAwal } from '../../core/auth';
import { PERAN } from '../../data/klinik-data';
import { Logo } from '../../shared/logo';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, LucideAngularModule, Logo],
  template: `
    <main class="min-h-screen grid place-items-center p-4 py-10">
      <div class="w-full max-w-md">
        <div class="flex items-center justify-between">
          <app-logo />
          <a routerLink="/" class="btn btn-ghost btn-sm"><lucide-icon [img]="ikon.ArrowLeft" class="size-4" /> Beranda</a>
        </div>
        <section class="bg-base-100 border border-base-300 rounded-box p-6 mt-6">
          <h1 class="text-2xl font-extrabold tracking-tight">Masuk sebagai petugas</h1>
          <p class="text-sm text-base-content/70 mt-1">Gunakan akun yang diberikan oleh admin klinik.</p>
          @if (auth.sesiHabis() && !galat()) {
            <p role="status" class="alert alert-info alert-soft text-sm mt-4">Sesi Anda sudah berakhir. Silakan masuk kembali.</p>
          }
          @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mt-4">{{ galat() }}</p> }
          <form (ngSubmit)="kirim()" class="space-y-4 mt-5" novalidate>
            <label class="block">
              <span class="block text-sm font-semibold mb-1.5">Username</span>
              <input class="input w-full" name="userName" [(ngModel)]="userName" autocomplete="username" autocapitalize="none" spellcheck="false" autofocus />
            </label>
            <label class="block">
              <span class="block text-sm font-semibold mb-1.5">Password</span>
              <div class="relative">
                <input #kolomPassword [type]="lihat() ? 'text' : 'password'" class="input w-full pr-11" name="password" [(ngModel)]="password" autocomplete="current-password" />
                <button type="button" class="btn btn-ghost btn-sm btn-square absolute right-1 top-1 z-10" (click)="lihat.set(!lihat())"
                  [attr.aria-label]="lihat() ? 'Sembunyikan password' : 'Tampilkan password'">
                  <lucide-icon [img]="lihat() ? ikon.EyeOff : ikon.Eye" class="size-4" />
                </button>
              </div>
            </label>
            <button class="btn btn-primary btn-block" [disabled]="mengirim() || auth.memuat()">
              @if (mengirim()) { <span class="loading loading-spinner loading-sm" aria-hidden="true"></span> Memeriksa... } @else { Masuk }
            </button>
          </form>
        </section>

        @if (modeDev) {
          <section class="mt-5">
            <h2 class="text-sm font-bold">Akun test (hanya mode development)</h2>
            <p class="text-xs text-base-content/70 mt-0.5">Pilih untuk mengisi username. Tiap tab browser bisa login dengan peran berbeda.</p>
            <div class="flex flex-wrap gap-1.5 mt-2">
              @for (p of peran; track p.id) {
                <button type="button" class="btn btn-xs btn-ghost border-base-300" (click)="pilihAkun(p.username)">{{ p.username }}</button>
              }
            </div>
          </section>
        }
      </div>
    </main>
  `,
})
export class Login {
  protected readonly auth = inject(Auth);
  private readonly router = inject(Router);
  private readonly kolomPassword = viewChild<ElementRef<HTMLInputElement>>('kolomPassword');

  protected readonly ikon = { ArrowLeft, Eye, EyeOff };
  protected readonly peran = PERAN;
  protected readonly modeDev = isDevMode();

  protected userName = '';
  protected password = '';
  protected readonly lihat = signal(false);
  protected readonly galat = signal('');
  protected readonly mengirim = signal(false);

  constructor() {
    // Sudah login (misalnya membuka ulang tab): langsung ke halaman kerja.
    effect(() => {
      const u = this.auth.user();
      if (!this.auth.memuat() && u) this.router.navigateByUrl(halamanAwal(u.roles), { replaceUrl: true });
    });
  }

  protected pilihAkun(username: string) {
    this.userName = username;
    this.galat.set('');
    this.kolomPassword()?.nativeElement.focus();
  }

  protected async kirim() {
    if (!this.userName.trim() || !this.password) {
      this.galat.set('Isi username dan password.');
      return;
    }
    this.galat.set('');
    this.mengirim.set(true);
    try {
      const u = await this.auth.masuk(this.userName.trim(), this.password);
      this.router.navigateByUrl(halamanAwal(u.roles), { replaceUrl: true });
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Login gagal.');
      this.password = '';
      this.kolomPassword()?.nativeElement.focus();
    } finally {
      this.mengirim.set(false);
    }
  }
}
