import {
  Component, DestroyRef, Directive, ElementRef, HostListener, afterNextRender, effect, inject, input, signal,
} from '@angular/core';
import { ArrowUp, LucideAngularModule } from 'lucide-angular';

// Efek interaktif kecil yang dipakai halaman portal pasien.
// Semua efek mati sendiri bila pengguna memilih "kurangi gerakan" di pengaturan perangkatnya.

const kurangiGerak = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

/**
 * Elemen muncul pelan (naik + memudar masuk) saat pertama kali terlihat di layar.
 * Pakai: `<article appMuncul>` atau `<article appMuncul [jeda]="i * 80">` untuk muncul bergiliran.
 */
@Directive({ selector: '[appMuncul]' })
export class Muncul {
  /** Tunda kemunculan (milidetik), misalnya untuk kartu ke-2, ke-3, dan seterusnya. */
  readonly jeda = input(0);
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private amati?: IntersectionObserver;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.amati?.disconnect());
    afterNextRender(() => {
      if (kurangiGerak() || !('IntersectionObserver' in window)) return;
      // Elemen yang sudah terlihat saat halaman dibuka tidak perlu dianimasikan.
      const r = this.el.getBoundingClientRect();
      if (r.top < innerHeight * 0.9) return;
      this.el.classList.add('muncul-awal');
      this.el.style.transitionDelay = `${this.jeda()}ms`;
      const amati = (this.amati = new IntersectionObserver(([e]) => {
        if (!e.isIntersecting) return;
        this.el.classList.add('muncul-tampil');
        amati.disconnect();
        // Setelah selesai, kembalikan elemen ke keadaan biasa supaya efek hover kartu berjalan normal.
        setTimeout(() => {
          this.el.style.transitionDelay = '';
          this.el.classList.remove('muncul-awal', 'muncul-tampil');
        }, 700 + this.jeda());
      }, { rootMargin: '0px 0px -8% 0px' }));
      amati.observe(this.el);
    });
  }
}

/**
 * Angka yang menghitung naik dari 0 saat terlihat, misalnya "98%" atau "24 jam".
 * Bagian depan yang berupa angka dihitung, sisanya (%, " jam") tetap ditampilkan.
 * Bila nilainya baru datang belakangan (misalnya "-" lalu "2" setelah data dimuat), hitungan diulang.
 */
@Component({
  selector: 'app-angka',
  template: `{{ tampil() }}`,
})
export class Angka {
  readonly nilai = input.required<string | number>();
  /** Lama hitungan dalam milidetik. */
  readonly lama = input(1100);
  protected readonly tampil = signal('');
  private readonly el = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private terlihat = false;
  private amati?: IntersectionObserver;
  private bingkai = 0;

  constructor() {
    inject(DestroyRef).onDestroy(() => { this.amati?.disconnect(); cancelAnimationFrame(this.bingkai); });
    afterNextRender(() => {
      if (kurangiGerak() || !('IntersectionObserver' in window)) { this.terlihat = true; return; }
      this.amati = new IntersectionObserver(([e]) => {
        if (!e.isIntersecting) return;
        this.terlihat = true;
        this.amati?.disconnect();
        this.hitung(String(this.nilai()));
      });
      this.amati.observe(this.el);
    });
    effect(() => {
      const teks = String(this.nilai());
      if (this.terlihat) this.hitung(teks);
      else this.tampil.set(/^\d/.test(teks) ? teks.replace(/^\d+(?:[.,]\d+)?/, '0') : teks);
    });
  }

  private hitung(teks: string) {
    cancelAnimationFrame(this.bingkai);
    const m = /^(\d+(?:[.,]\d+)?)(.*)$/.exec(teks);
    if (!m || kurangiGerak()) { this.tampil.set(teks); return; }
    const target = parseFloat(m[1].replace(',', '.'));
    const desimal = /[.,]/.test(m[1]) ? 1 : 0;
    const mulai = performance.now();
    const langkah = (t: number) => {
      const p = Math.min(1, (t - mulai) / this.lama());
      const mulus = 1 - Math.pow(1 - p, 3); // cepat di awal, melambat di akhir
      this.tampil.set(`${(target * mulus).toFixed(desimal)}${m[2]}`);
      if (p < 1) this.bingkai = requestAnimationFrame(langkah);
      else this.tampil.set(teks);
    };
    this.bingkai = requestAnimationFrame(langkah);
  }
}

/** Tombol bulat "kembali ke atas" yang muncul setelah halaman digulir cukup jauh. */
@Component({
  selector: 'app-ke-atas',
  imports: [LucideAngularModule],
  template: `
    <button type="button" (click)="naik()" aria-label="Kembali ke atas"
      class="fixed right-4 sm:right-6 z-30 btn btn-circle btn-primary size-12 shadow-xl transition-all duration-300"
      [class]="(naikkan() ? 'bottom-20 lg:bottom-6 ' : 'bottom-4 sm:bottom-6 ') + (tampil() ? 'opacity-100 translate-y-0' : 'opacity-0 translate-y-4 pointer-events-none')"
      [attr.tabindex]="tampil() ? 0 : -1">
      <lucide-icon [img]="ikon" class="size-5 text-secondary" aria-hidden="true" />
    </button>
  `,
})
export class KeAtas {
  /** Naikkan posisi tombol bila di bawahnya ada bilah lain (misalnya bilah keranjang di HP). */
  readonly naikkan = input(false);
  protected readonly tampil = signal(false);
  protected readonly ikon = ArrowUp;

  @HostListener('window:scroll')
  protected gulir() {
    this.tampil.set(scrollY > innerHeight * 1.2);
  }

  protected naik() {
    scrollTo({ top: 0, behavior: kurangiGerak() ? 'auto' : 'smooth' });
  }
}
