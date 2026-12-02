import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import {
  BedDouble, Boxes, Building2, Calculator, ChartColumn, ChartColumnBig, CloudUpload, UsersRound, FileCheck, CalendarClock, ListChecks, Settings, ShieldAlert, Siren, ClipboardList, ClipboardPlus, FlaskConical, HeartPulse, LayoutDashboard, Lock, LogOut, LucideAngularModule,
  LucideIconData, Menu, Monitor, Pill, RotateCcw, ShoppingBag, Stethoscope, Wallet, X, Truck, PackageSearch, FileSpreadsheet,
} from 'lucide-angular';
import { filter, map } from 'rxjs';
import { Auth, HALAMAN_GANTI_PASSWORD, MENU, bolehBuka, halamanAwal, hanyaLihat, menuBerlaku } from '../../core/auth';
import { Outlet } from '../../core/outlet';
import { Klinik } from '../../core/klinik';
import { PERAN } from '../../data/klinik-data';
import { Logo } from '../../shared/logo';
import { StatusPoli } from '../../shared/status-poli';

const IKON_MENU: Record<string, LucideIconData> = {
  owner: ChartColumn, dashboard: LayoutDashboard, pendaftaran: ClipboardPlus, antrean: ClipboardList, triage: HeartPulse,
  dokter: Stethoscope, 'jadwal-dokter': CalendarClock, 'master-layanan': ListChecks, 'pengaturan-cabang': Settings, laboratorium: FlaskConical, kasir: Wallet, farmasi: Pill, apotek: ShoppingBag, 'master-poli': Building2,
  sinkron: CloudUpload, laporan: ChartColumnBig, akun: UsersRound, koreksi: FileCheck, igd: Siren, 'rawat-inap': BedDouble, 'stok-farmasi': Boxes, 'transfer-stok': Truck, 'stok-apotek': PackageSearch, 'laporan-apotek': FileSpreadsheet, 'kasir-apotek': Calculator, narkotika: ShieldAlert,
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
  protected readonly outlet = inject(Outlet);

  protected readonly ikon = { Lock, LogOut, Menu, Monitor, RotateCcw, X };
  protected readonly ikonMenu = IKON_MENU;
  protected readonly buka = signal(false);

  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map(() => this.router.url)),
    { initialValue: this.router.url },
  );

  protected readonly menu = computed(() => {
    const u = this.auth.user();
    return u ? MENU.filter((m) => bolehBuka(m, u.roles) && menuBerlaku(m.to, this.outlet.modeOutlet(), this.outlet.info().rawatInap, this.outlet.info().jenis === 'apotek')) : [];
  });

  protected readonly namaPeran = computed(() =>
    (this.auth.user()?.roles ?? []).map((r) => PERAN.find((p) => p.id === r)?.nama ?? r).join(', '),
  );

  /** Menu halaman yang sedang dibuka. Cocokkan segmen utuh: "/staff/kasir-apotek" bukan menu "kasir". */
  private readonly menuAktif = computed(() => {
    const segmen = this.url().split(/[?#]/)[0].split('/')[2] ?? '';
    return MENU.find((m) => m.to === segmen);
  });

  /** Apakah pengguna boleh membuka halaman yang sedang dibuka. */
  protected readonly boleh = computed(() => {
    const u = this.auth.user();
    const aktif = this.menuAktif();
    return !!u && !!aktif && bolehBuka(aktif, u.roles);
  });

  /** Kepala klinik memantau halaman peran lain: tampil spanduk "mode lihat". */
  protected readonly modeLihat = computed(() => {
    const u = this.auth.user();
    const aktif = this.menuAktif();
    return !!u && !!aktif && hanyaLihat(aktif, u.roles);
  });

  /** Petugas yang bekerja di pelayanan klinik. Owner dan petugas apotek tidak memakai fitur operasional klinik. */
  protected readonly petugasKlinik = computed(() => (this.auth.user()?.roles ?? []).some((r) => !['Apotek', 'Owner'].includes(r)));
  /** Layar TV ruang tunggu dinyalakan oleh petugas pendaftaran atau kepala klinik. */
  protected readonly bolehLayar = computed(() =>
    (this.auth.user()?.roles ?? []).some((r) => ['Pendaftaran', 'KepalaKlinik', 'Admin'].includes(r)));

  protected readonly halamanSaya = computed(() => halamanAwal(this.auth.user()?.roles ?? [], this.outlet.modeOutlet()));

  constructor() {
    this.klinik.muat();
    effect(() => {
      if (this.auth.memuat()) return;
      const u = this.auth.user();
      if (!u) this.router.navigateByUrl('/staff/login', { replaceUrl: true });
      else if (u.wajibGantiPassword) this.router.navigateByUrl(HALAMAN_GANTI_PASSWORD, { replaceUrl: true });
      else if (this.url().split('?')[0].replace(/\/$/, '') === '/staff') this.router.navigateByUrl(halamanAwal(u.roles, this.outlet.modeOutlet()), { replaceUrl: true });
    });
  }

  protected keluar() {
    this.auth.keluar();
    this.router.navigateByUrl('/staff/login');
  }
}
