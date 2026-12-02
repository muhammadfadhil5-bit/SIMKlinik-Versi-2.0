import { Component, ElementRef, computed, effect, inject, isDevMode, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Eye, EyeOff, Lock, LucideAngularModule, Phone, User } from 'lucide-angular';
import { HttpClient } from '@angular/common/http';
import { ApiError } from '../../core/api';
import { Auth, tujuanSetelahMasuk } from '../../core/auth';
import { Outlet, SLUG_CABANG } from '../../core/outlet';
import { CABANG } from '../../data/cabang';
import { PERAN } from '../../data/klinik-data';
import { UserOutlet } from '../../erp/core/models/erp.models';
import { CloudStateService } from '../../erp/core/services/cloud-state.service';

/** Halaman pertama owner setelah masuk di portal pusat (modul ERP). */
const HALAMAN_OWNER = '/dashboard/ringkasan-seluruh-outlet';

const KUNCI_USERNAME = 'simfaskes.username';
type AkunUji = { role: string; username: string; nama: string };
function bacaUsernameTersimpan() {
  try { return localStorage.getItem(KUNCI_USERNAME) ?? ''; } catch { return ''; }
}
function simpanUsername(ingat: boolean, userName: string) {
  try { ingat ? localStorage.setItem(KUNCI_USERNAME, userName) : localStorage.removeItem(KUNCI_USERNAME); } catch { /* browser menolak */ }
}

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, LucideAngularModule],
  template: `
    <main class="relative min-h-screen grid place-items-center p-4 py-10 overflow-clip bg-linear-to-br from-primary/5 via-base-200 to-primary/40">
      <!-- Lingkaran samar di pojok, hanya hiasan -->
      <div aria-hidden="true" class="pointer-events-none absolute -top-24 -right-24 size-96 rounded-full bg-base-100/30"></div>
      <div aria-hidden="true" class="pointer-events-none absolute -bottom-32 -left-24 size-80 rounded-full bg-base-100/20"></div>

      <!-- Satu kartu: judul, form, bantuan, dan akun test (dev) -->
      <section class="relative w-full max-w-sm bg-base-100 rounded-box shadow-xl p-7">
        <div class="text-center">
          <!-- Logo klinik (sama dengan favicon.svg) -->
          <img src="favicon.svg" alt="Logo SIMKlinik" class="mx-auto size-16 drop-shadow-md" />
          <h1 class="mt-4 text-xl font-bold leading-snug text-primary">{{ judul() }}</h1>
          <p class="text-xs text-base-content/60 mt-1">{{ outlet.modePortal() ? 'Masuk sebagai owner / manajemen' : 'Masuk ke cabang Anda' }}</p>
        </div>

        @if (auth.sesiHabis() && !galat()) {
          <p role="status" class="alert alert-info alert-soft text-sm mt-5">Sesi Anda sudah berakhir. Silakan masuk kembali.</p>
        }
        @if (galat()) { <p role="alert" class="alert alert-error alert-soft text-sm mt-5">{{ galat() }}</p> }

        @if (modeDev) {
          <div class="mt-5 rounded-box border border-dashed border-primary/35 bg-primary/5 p-3">
            <label for="akun-uji" class="block text-xs font-semibold text-primary">Login cepat untuk testing</label>
            <p class="mt-0.5 text-[11px] text-base-content/60">Pilih role; username akan terisi otomatis. Kata sandi tetap dimasukkan manual.</p>
            <select id="akun-uji" class="select select-sm select-bordered w-full mt-2" name="akunUji"
              [(ngModel)]="akunUjiTerpilih" (ngModelChange)="pilihAkunUji($event)">
              <option value="">Pilih role / akun test</option>
              @for (akun of akunUji(); track akun.username) {
                <option [value]="akun.username">{{ akun.role }} — {{ akun.nama }} ({{ akun.username }})</option>
              }
            </select>
          </div>
        }

        <form (ngSubmit)="kirim()" class="space-y-4 mt-6" novalidate>
          <div>
            <label for="userName" class="block text-xs font-semibold mb-1.5">Email atau Username</label>
            <label class="input w-full">
              <lucide-icon [img]="ikon.User" class="size-4 opacity-60" />
              <input id="userName" class="grow" name="userName" [(ngModel)]="userName" autocomplete="username" autocapitalize="none" spellcheck="false" autofocus />
            </label>
          </div>

          <div>
            <div class="flex items-center justify-between mb-1.5">
              <label for="password" class="text-xs font-semibold">Kata Sandi</label>
              <button type="button" class="link link-primary link-hover text-xs font-semibold" (click)="bukaBantuan()">Lupa sandi?</button>
            </div>
            <label class="input w-full">
              <lucide-icon [img]="ikon.Lock" class="size-4 opacity-60" />
              <input #kolomPassword id="password" [type]="lihat() ? 'text' : 'password'" class="grow" name="password" [(ngModel)]="password" autocomplete="current-password" />
              <button type="button" class="btn btn-ghost btn-xs btn-square -mr-1" (click)="lihat.set(!lihat())"
                [attr.aria-label]="lihat() ? 'Sembunyikan kata sandi' : 'Tampilkan kata sandi'">
                <lucide-icon [img]="lihat() ? ikon.EyeOff : ikon.Eye" class="size-4" />
              </button>
            </label>
          </div>

          @if (perluOtp()) {
            <div>
              <label for="otp" class="block text-xs font-semibold mb-1.5">Kode OTP</label>
              <input id="otp" class="input w-full" name="otp" [(ngModel)]="otp" inputmode="numeric" maxlength="6" autocomplete="one-time-code" />
            </div>
          }

          <label class="flex items-center gap-2 text-xs text-base-content/70 cursor-pointer w-fit">
            <input type="checkbox" class="checkbox checkbox-xs" name="ingat" [(ngModel)]="ingat" />
            Ingat saya di perangkat ini
          </label>

          <button class="btn btn-primary btn-block" [disabled]="mengirim() || auth.memuat()">
            @if (mengirim()) { <span class="loading loading-spinner loading-sm" aria-hidden="true"></span> Memeriksa... } @else { Masuk }
          </button>
        </form>

        <div #panelBantuan class="mt-6 pt-4 border-t border-base-300 text-center text-xs text-base-content/60">
          Butuh bantuan login?
          <button type="button" class="link link-primary link-hover font-semibold" [attr.aria-expanded]="bantuan()" (click)="bantuan.set(!bantuan())">Hubungi admin klinik</button>
          @if (!outlet.modeOutlet()) { · <a routerLink="/" class="link link-hover">Beranda</a> }

          @if (bantuan()) {
            <div class="mt-3 text-left rounded-box bg-base-200 p-3 space-y-3">
              <p class="text-base-content/70">
                Akun dan kata sandi petugas dikelola oleh <b>{{ outlet.modePortal() ? 'admin HR di pusat' : 'admin cabang' }}</b>.
                Hubungi admin untuk membuat akun atau mereset kata sandi.
              </p>
              @for (c of kontak(); track c.kode) {
                <div class="flex items-center justify-between gap-2">
                  <div class="min-w-0">
                    <p class="font-semibold text-base-content">{{ c.nama }}</p>
                    <p class="text-base-content/60 truncate">{{ c.telepon }}</p>
                  </div>
                  <a [href]="'tel:' + nomorTel(c.telepon)" class="btn btn-primary btn-xs shrink-0">
                    <lucide-icon [img]="ikon.Phone" class="size-3.5" /> Telepon
                  </a>
                </div>
              }
            </div>
          }
        </div>
      </section>
    </main>
  `,
})
export class Login {
  protected readonly auth = inject(Auth);
  protected readonly outlet = inject(Outlet);
  private readonly router = inject(Router);
  private readonly erp = inject(CloudStateService);
  private readonly http = inject(HttpClient);
  private readonly kolomPassword = viewChild<ElementRef<HTMLInputElement>>('kolomPassword');

  private readonly panelBantuan = viewChild<ElementRef<HTMLElement>>('panelBantuan');
  protected readonly ikon = { Eye, EyeOff, Lock, Phone, User };
  protected readonly peran = PERAN;
  protected readonly modeDev = isDevMode();
  /** Akun seeded yang boleh dipilih cepat saat testing lokal; password tidak pernah disimpan di frontend. */
  protected readonly akunUji = computed<AkunUji[]>(() => {
    if (this.outlet.modePortal()) return [
      { role: 'Owner / Direktur', username: 'owner@klinik.id', nama: 'Owner Manajemen' },
      { role: 'Super Admin', username: 'superadmin@klinik.id', nama: 'Super Admin' },
      { role: 'HR', username: 'hr@klinik.id', nama: 'Manajemen SDM' },
      { role: 'Keuangan', username: 'akunting@klinik.id', nama: 'Manajemen Keuangan' },
      { role: 'Purchasing', username: 'purchasing@klinik.id', nama: 'Manajemen Pembelian' },
    ];

    if (this.outlet.info().jenis === 'apotek') return [
      { role: 'Admin Cabang', username: 'admin', nama: 'Admin Apotek' },
      { role: 'Petugas Apotek', username: 'apotek', nama: 'Petugas Apotek' },
    ];

    const roleKlinik = this.peran.filter((p) => p.id !== 'Owner' && p.id !== 'Apotek');
    return roleKlinik.map((p) => ({ role: p.nama, username: p.username, nama: p.tugas }));
  });
  /** Judul kartu: nama outlet server ini (mis. "Klinik Utama"), atau SIMKlinik di portal/mode gabungan. */
  protected readonly judul = computed(() => `Sistem ERP ${this.outlet.info().nama ?? 'SIMKlinik'}`);
  /** Panel "Hubungi admin klinik" (juga dibuka dari "Lupa sandi?"). */
  protected readonly bantuan = signal(false);
  /** Kontak admin: cabang server ini saja di mode outlet; semua cabang di portal/gabungan. Data dari data/cabang.ts. */
  protected readonly kontak = computed(() => {
    const kode = this.outlet.info().kode;
    const slug = this.outlet.modeOutlet() && kode ? SLUG_CABANG[kode] : null;
    return slug ? CABANG.filter((c) => c.kode === slug) : CABANG;
  });

  protected nomorTel(telepon: string) {
    return telepon.replace(/[^\d+]/g, '');
  }

  protected bukaBantuan() {
    this.bantuan.set(true);
    setTimeout(() => this.panelBantuan()?.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'nearest' }));
  }

  // "Ingat saya" hanya mengingat username di perangkat ini (bukan password, bukan sesi login).
  protected ingat = !!bacaUsernameTersimpan();
  protected userName = bacaUsernameTersimpan();
  protected password = '';
  protected akunUjiTerpilih = '';
  protected otp = '';
  protected readonly perluOtp = signal(false);
  protected readonly lihat = signal(false);
  protected readonly galat = signal('');
  protected readonly mengirim = signal(false);

  constructor() {
    // Sudah login (misalnya membuka ulang tab): langsung ke halaman kerja.
    effect(() => {
      // Portal pusat: yang masuk di sini adalah owner/manajemen dengan akun ERP.
      if (this.outlet.modePortal()) {
        if (this.erp.isAuthenticated()) this.router.navigateByUrl(HALAMAN_OWNER, { replaceUrl: true });
        return;
      }
      const u = this.auth.user();
      if (!this.auth.memuat() && u) this.router.navigateByUrl(tujuanSetelahMasuk(u, this.outlet.modeOutlet()), { replaceUrl: true });
    });
  }

  protected pilihAkun(username: string) {
    this.userName = username;
    this.galat.set('');
    this.kolomPassword()?.nativeElement.focus();
  }

  protected pilihAkunUji(username: string) {
    if (username) this.pilihAkun(username);
  }

  protected async kirim() {
    if (!this.userName.trim() || !this.password) {
      this.galat.set('Isi username dan password.');
      return;
    }
    this.galat.set('');
    simpanUsername(this.ingat, this.userName.trim());
    if (this.outlet.modePortal()) return this.masukErp();
    this.mengirim.set(true);
    try {
      const u = await this.auth.masuk(this.userName.trim(), this.password);
      this.router.navigateByUrl(tujuanSetelahMasuk(u, this.outlet.modeOutlet()), { replaceUrl: true });
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Login gagal.');
      this.password = '';
      this.kolomPassword()?.nativeElement.focus();
    } finally {
      this.mengirim.set(false);
    }
  }

  /** Portal pusat: owner/manajemen masuk dengan akun ERP (server pusat port 5180). */
  private masukErp() {
    this.mengirim.set(true);
    this.http.post<{ success: boolean; requires2fa?: boolean; message?: string; token?: string; user?: UserOutlet }>(
      `${this.erp.apiBase}/auth/login`, { email: this.userName.trim(), password: this.password, otp: this.otp },
    ).subscribe({
      next: (res) => {
        this.mengirim.set(false);
        if (res?.requires2fa && !res.success) {
          this.perluOtp.set(true);
          this.galat.set(res.message || 'Masukkan kode OTP.');
          return;
        }
        if (res?.success && res.token && res.user) {
          this.erp.setSession(res.token, res.user);
          this.router.navigateByUrl(HALAMAN_OWNER, { replaceUrl: true });
        }
      },
      error: (err) => {
        this.mengirim.set(false);
        this.galat.set(err?.error?.message || 'Server pusat tidak bisa dihubungi atau username/password salah.');
        this.password = '';
        this.kolomPassword()?.nativeElement.focus();
      },
    });
  }
}
