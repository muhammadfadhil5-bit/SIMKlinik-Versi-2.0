import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  Building2, ChartColumn, ClipboardList, ClipboardPlus, FlaskConical, HeartPulse, LayoutDashboard, Lock, LogOut, LucideAngularModule,
  LucideIconData, Menu, Monitor, Pill, RotateCcw, ShoppingBag, Stethoscope, Wallet, X,
} from 'lucide-angular';
import { filter, map } from 'rxjs';
import { Auth, MENU, bolehBuka, halamanAwal } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { PERAN } from '../../data/klinik-data';
import { Logo } from '../../shared/logo';
import { StatusPoli } from '../../shared/status-poli';

const IKON_MENU: Record<string, LucideIconData> = {
  owner: ChartColumn, dashboard: LayoutDashboard, pendaftaran: ClipboardPlus, antrean: ClipboardList, triage: HeartPulse,
  dokter: Stethoscope, laboratorium: FlaskConical, kasir: Wallet, farmasi: Pill, apotek: ShoppingBag, 'master-poli': Building2,
};

// Kerangka semua halaman petugas: menu samping, nama pengguna, dan pemeriksaan hak akses.
@Component({
  selector: 'app-staff-layout',
  imports: [NgTemplateOutlet, RouterOutlet, RouterLink, RouterLinkActive, LucideAngularModule, Logo, StatusPoli],
  templateUrl: './staff-layout.html',
})
export class StaffLayout {
  protected readonly auth = inject(Auth);
  protected readonly klinik = inject(Klinik);
  private readonly router = inject(Router);

  protected readonly ikon = { Lock, LogOut, Menu, Monitor, RotateCcw, X };
  protected readonly ikonMenu = IKON_MENU;
  protected readonly buka = signal(false);

  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map(() => this.router.url)),
    { initialValue: this.router.url },
  );

  protected readonly menu = computed(() => {
    const u = this.auth.user();
    return u ? MENU.filter((m) => bolehBuka(m, u.roles)) : [];
  });

  protected readonly namaPeran = computed(() =>
    (this.auth.user()?.roles ?? []).map((r) => PERAN.find((p) => p.id === r)?.nama ?? r).join(', '),
  );

  /** Apakah pengguna boleh membuka halaman yang sedang dibuka. */
  protected readonly boleh = computed(() => {
    const u = this.auth.user();
    const aktif = MENU.find((m) => this.url().startsWith(`/staff/${m.to}`));
    return !!u && !!aktif && bolehBuka(aktif, u.roles);
  });

  /** Petugas yang bekerja di pelayanan klinik. Owner dan petugas apotek tidak memakai fitur operasional klinik. */
  protected readonly petugasKlinik = computed(() => (this.auth.user()?.roles ?? []).some((r) => !['Apotek', 'Owner'].includes(r)));
  /** Layar TV ruang tunggu dinyalakan oleh petugas pendaftaran atau kepala klinik. */
  protected readonly bolehLayar = computed(() =>
    (this.auth.user()?.roles ?? []).some((r) => ['Pendaftaran', 'KepalaKlinik', 'SuperAdmin'].includes(r)));

  protected readonly halamanSaya = computed(() => halamanAwal(this.auth.user()?.roles ?? []));

  constructor() {
    this.klinik.muat();
    effect(() => {
      if (this.auth.memuat()) return;
      const u = this.auth.user();
      if (!u) this.router.navigateByUrl('/staff/login', { replaceUrl: true });
      else if (this.url().split('?')[0].replace(/\/$/, '') === '/staff') this.router.navigateByUrl(halamanAwal(u.roles), { replaceUrl: true });
    });
  }

  protected keluar() {
    this.auth.keluar();
    this.router.navigateByUrl('/staff/login');
  }
}
