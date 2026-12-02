import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { Download, LogOut, LucideAngularModule, Menu, RefreshCw, Search, X } from 'lucide-angular';
import { filter, map } from 'rxjs';
import { Logo } from '../shared/logo';
import { CLOUD_MENU, MenuGroup } from './core/models/erp.models';
import { CloudStateService } from './core/services/cloud-state.service';

// Panel manajemen (owner, HR, keuangan, akunting, purchasing, inventory, dan lain-lain).
// Isi setiap halaman dan datanya berasal dari sistem ERP Klinik Multi-Cabang (repo ERPKLINIKV1, server cloud port 5180);
// kerangka, menu samping, halaman masuk, pesan, dan konfirmasi memakai tampilan SimFaskes.
@Component({
  selector: 'app-manajemen-layout',
  imports: [FormsModule, RouterOutlet, RouterLink, LucideAngularModule, Logo],
  template: `
    @if (!state.isAuthenticated()) {
      <main class="min-h-screen grid place-items-center"><span class="loading loading-spinner loading-lg text-primary" aria-label="Mengalihkan ke halaman masuk"></span></main>
    } @else {
      <div class="min-h-screen lg:pl-64 bg-base-200">
        <aside class="fixed inset-y-0 left-0 z-40 w-64 bg-neutral flex flex-col transition-transform lg:translate-x-0"
          [class]="buka() ? 'translate-x-0' : '-translate-x-full'">
          <div class="h-16 px-5 flex items-center justify-between border-b border-white/10">
            <app-logo [terang]="true" />
            <button type="button" class="btn btn-ghost btn-sm btn-square text-white lg:hidden" (click)="buka.set(false)" aria-label="Tutup menu">
              <lucide-icon [img]="ikon.X" class="size-5" />
            </button>
          </div>
          <div class="px-5 py-3 border-b border-white/10">
            <p class="text-white font-bold leading-tight">Manajemen pusat</p>
            <p class="text-xs text-white/60">{{ state.connText() }}</p>
          </div>
          <label class="mx-3 mt-3 flex items-center gap-2 rounded-lg bg-white/10 px-3 py-2 text-white/80">
            <lucide-icon [img]="ikon.Search" class="size-4" aria-hidden="true" />
            <input class="bg-transparent outline-none text-sm w-full placeholder:text-white/50" placeholder="Cari menu..." [ngModel]="cari()" (ngModelChange)="cari.set($event)" aria-label="Cari menu" />
          </label>
          <nav class="p-2 flex-1 overflow-y-auto" aria-label="Menu manajemen">
            @for (g of menu(); track g.name) {
              <details [attr.open]="(cari() || g.routeBase === grupAktif()) ? '' : null">
                <summary class="flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm font-semibold text-white/90 hover:bg-white/10 cursor-pointer list-none">
                  <i class="not-italic text-[10px] font-bold w-7 h-5 grid place-items-center rounded bg-white/10 text-white/80">{{ g.code }}</i>
                  <span class="flex-1">{{ g.name }}</span>
                </summary>
                <div class="ml-9 mb-1 border-l border-white/10">
                  @for (i of g.items; track i.slug) {
                    <a [routerLink]="['/', g.routeBase, i.slug]" (click)="buka.set(false)"
                      class="flex items-center justify-between px-3 py-1.5 text-[13px] rounded-r-lg transition-colors"
                      [class]="aktif(g, i.slug) ? 'bg-secondary text-secondary-content font-semibold' : 'text-white/80 hover:bg-white/10'">
                      {{ i.label }}
                      @if (i.slug === 'notifikasi' && state.unreadNotifications() > 0) {
                        <span class="badge badge-xs badge-error">{{ state.unreadNotifications() }}</span>
                      }
                    </a>
                  }
                </div>
              </details>
            }
          </nav>
          <div class="p-3 border-t border-white/10">
            <button type="button" (click)="state.logout()" class="w-full flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-semibold text-white/85 hover:bg-white/10 cursor-pointer">
              <lucide-icon [img]="ikon.LogOut" class="size-[18px]" aria-hidden="true" /> Keluar
            </button>
          </div>
        </aside>
        @if (buka()) { <button type="button" class="fixed inset-0 z-30 bg-black/50 lg:hidden" (click)="buka.set(false)" aria-label="Tutup menu"></button> }

        <header class="sticky top-0 z-20 min-h-16 bg-base-100 border-b border-base-300 flex flex-wrap items-center gap-2 px-4 sm:px-6 py-2">
          <button type="button" class="btn btn-ghost btn-sm btn-square lg:hidden" (click)="buka.set(true)" aria-label="Buka menu">
            <lucide-icon [img]="ikon.Menu" class="size-5" />
          </button>
          <div class="min-w-0">
            <p class="text-xs text-base-content/60">{{ namaGrup() }}</p>
            <h1 class="font-extrabold leading-tight truncate">{{ namaHalaman() }}</h1>
          </div>
          <div class="ml-auto flex flex-wrap items-center gap-2">
            @if (state.isOwnerAccount()) {
              <select class="select select-sm w-56" aria-label="Pratinjau menu per peran" [ngModel]="state.activeRole()" (ngModelChange)="state.setPreviewRole($event)">
                @for (r of state.availableRoles; track r) { <option [value]="r">{{ r }}</option> }
              </select>
            }
            <span class="badge gap-1.5" [class]="state.connStatus() === 'ok' ? 'badge-success badge-soft' : 'badge-warning badge-soft'">{{ state.connText() }}</span>
            <button type="button" class="btn btn-sm btn-ghost" (click)="state.exportJournalsCsv()"><lucide-icon [img]="ikon.Download" class="size-4" /> CSV</button>
            <button type="button" class="btn btn-sm btn-ghost" (click)="state.refreshDashboard()"><lucide-icon [img]="ikon.RefreshCw" class="size-4" /> Refresh Sync</button>
            <div class="text-right hidden sm:block">
              <p class="text-sm font-bold leading-tight">{{ state.currentUser()?.name }}</p>
              <p class="text-xs text-base-content/70">{{ state.currentUser()?.role }}</p>
            </div>
          </div>
        </header>
        <main class="erp p-4 sm:p-6 max-w-[1400px] mx-auto">
          <router-outlet />
        </main>
      </div>

      <div class="toast toast-end z-50" [class.hidden]="!state.toastVisible()">
        <div class="alert alert-info alert-soft text-sm">{{ state.toastMessage() }}</div>
      </div>
      @if (state.confirmModal(); as m) {
        <div class="modal modal-open" role="dialog" aria-modal="true">
          <div class="modal-box">
            <h3 class="text-lg font-extrabold">{{ m.title }}</h3>
            <p class="text-sm mt-2 whitespace-pre-line">{{ m.message }}</p>
            <div class="modal-action">
              <button type="button" class="btn btn-ghost" (click)="state.confirmModal.set(null)">Batal</button>
              <button type="button" class="btn" [class]="m.danger ? 'btn-error' : 'btn-primary'" (click)="state.executeConfirm()">{{ m.confirmLabel }}</button>
            </div>
          </div>
          <button type="button" class="modal-backdrop" (click)="state.confirmModal.set(null)" aria-label="Tutup"></button>
        </div>
      }
    }
  `,
})
export class ManajemenLayout {
  protected readonly state = inject(CloudStateService);
  private readonly router = inject(Router);
  protected readonly ikon = { Download, LogOut, Menu, RefreshCw, Search, X };

  protected readonly buka = signal(false);
  protected readonly cari = signal('');

  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map(() => this.router.url)),
    { initialValue: this.router.url },
  );
  private readonly bagian = computed(() => this.url().split('?')[0].split('/').filter(Boolean));
  protected readonly grupAktif = computed(() => this.bagian()[0] ?? 'dashboard');
  private readonly grup = computed(() => CLOUD_MENU.find((g) => g.routeBase === this.grupAktif()));
  protected readonly namaGrup = computed(() => this.grup()?.name ?? 'Dashboard');
  protected readonly namaHalaman = computed(() =>
    this.grup()?.items.find((i) => i.slug === this.bagian()[1])?.label ?? this.grup()?.items[0]?.label ?? '');

  protected readonly menu = computed<MenuGroup[]>(() => {
    const q = this.cari().trim().toLowerCase();
    const dasar = this.state.visibleMenuGroups();
    if (!q) return dasar;
    return dasar.map((g) => ({ ...g, items: g.items.filter((i) => i.label.toLowerCase().includes(q) || g.name.toLowerCase().includes(q)) }))
      .filter((g) => g.items.length > 0);
  });

  constructor() {
    // Belum masuk (atau sesi habis/keluar): kembali ke halaman masuk yang sama dengan petugas.
    effect(() => { if (!this.state.isAuthenticated()) this.router.navigateByUrl('/staff/login', { replaceUrl: true }); });
    if (this.state.isAuthenticated()) {
      this.state.refreshDashboard();
      this.state.startPolling();
    }
    inject(DestroyRef).onDestroy(() => this.state.stopPolling());
  }

  protected aktif(g: MenuGroup, slug: string) {
    return this.bagian()[0] === g.routeBase && (this.bagian()[1] ?? g.items[0]?.slug) === slug;
  }
}
