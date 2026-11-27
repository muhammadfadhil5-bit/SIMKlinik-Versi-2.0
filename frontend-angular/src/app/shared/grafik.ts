import { Component, DestroyRef, Directive, ElementRef, computed, inject, input, signal } from '@angular/core';

// Grafik SVG kecil tanpa library. Aturan tampilan mengikuti panduan data-viz:
// batang tipis (maks 24 px) dengan ujung membulat 4 px, garis 2 px, satu sumbu Y, garis bantu samar,
// celah 2 px warna latar di antara potongan batang, dan tooltip saat kursor diarahkan.
// Warna seri selalu milik entitasnya (cabang), bukan urutannya.

export interface Seri {
  nama: string;
  warna: string;
  nilai: number[];
}

const TINGGI = 230;
const KIRI = 56;   // ruang label sumbu Y
const BAWAH = 26;  // ruang label sumbu X
const ATAS = 12;
const KANAN = 12;

/** Angka bulat yang enak dibaca untuk garis bantu sumbu Y. */
function skalaRapi(maks: number, jumlahGaris = 4): number[] {
  if (maks <= 0) return [0, 1];
  const kasar = maks / jumlahGaris;
  const pangkat = 10 ** Math.floor(Math.log10(kasar));
  const langkah = [1, 2, 2.5, 5, 10].map((k) => k * pangkat).find((k) => k >= kasar) ?? kasar;
  const garis: number[] = [];
  for (let v = 0; v <= maks + langkah * 0.001; v += langkah) garis.push(v);
  if (garis[garis.length - 1] < maks) garis.push(garis[garis.length - 1] + langkah);
  return garis;
}

/** Dasar bersama: ukuran mengikuti lebar elemen, skala Y, label X, dan posisi hover. */
@Directive()
abstract class GrafikDasar {
  readonly label = input.required<string[]>();
  readonly seri = input.required<Seri[]>();
  readonly format = input<(n: number) => string>((n) => n.toLocaleString('id-ID'));
  readonly formatSumbu = input<(n: number) => string>((n) => n.toLocaleString('id-ID'));
  readonly judulAria = input('Grafik');

  protected readonly lebar = signal(600);
  protected readonly tinggi = TINGGI;
  protected readonly kiri = KIRI;
  protected readonly kanan: number = KANAN;
  protected readonly bawahY = TINGGI - BAWAH;
  protected readonly hover = signal<number | null>(null);

  protected abstract readonly puncak: () => number;

  protected readonly garisY = computed(() => skalaRapi(this.puncak()));
  protected readonly maksY = computed(() => this.garisY()[this.garisY().length - 1] || 1);
  protected readonly lebarPlot = computed(() => Math.max(10, this.lebar() - KIRI - KANAN));
  protected readonly pita = computed(() => this.lebarPlot() / Math.max(1, this.label().length));

  protected y(v: number) {
    return ATAS + (1 - v / this.maksY()) * (this.bawahY - ATAS);
  }

  protected tengahX(i: number) {
    return KIRI + this.pita() * (i + 0.5);
  }

  /** Label X yang ditampilkan: semuanya bila sedikit, sebagian bila padat. */
  protected tampilLabel(i: number) {
    const n = this.label().length;
    const setiap = Math.ceil(n / Math.max(1, Math.floor(this.lebarPlot() / 56)));
    return i % setiap === 0 || i === n - 1;
  }

  protected posisiTooltip(i: number) {
    const x = this.tengahX(i);
    return x > this.lebar() * 0.6 ? { right: `${this.lebar() - x + 12}px` } : { left: `${x + 12}px` };
  }

  constructor() {
    const el = inject(ElementRef<HTMLElement>).nativeElement as HTMLElement;
    const amati = new ResizeObserver(([e]) => this.lebar.set(Math.max(280, Math.round(e.contentRect.width))));
    amati.observe(el);
    inject(DestroyRef).onDestroy(() => amati.disconnect());
  }
}

const TEMPLATE_SUMBU = `
  @for (g of garisY(); track g) {
    <line [attr.x1]="kiri" [attr.x2]="lebar() - kanan" [attr.y1]="y(g)" [attr.y2]="y(g)" stroke="#e8e6e1" [attr.stroke-width]="g === 0 ? 1.2 : 1" />
    <text [attr.x]="kiri - 8" [attr.y]="y(g) + 4" text-anchor="end" font-size="11" fill="#6b6a66">{{ formatSumbu()(g) }}</text>
  }
  @for (l of label(); track $index; let i = $index) {
    @if (tampilLabel(i)) {
      <text [attr.x]="tengahX(i)" [attr.y]="tinggi - 8" text-anchor="middle" font-size="11" fill="#6b6a66">{{ l }}</text>
    }
  }
`;

const TEMPLATE_TOOLTIP = `
  @if (hover() !== null) {
    @let i = hover()!;
    <div class="absolute top-2 z-10 pointer-events-none bg-base-100 border border-base-300 rounded-lg shadow-lg px-3 py-2 text-xs min-w-40" [style]="posisiTooltip(i)">
      <p class="font-bold mb-1">{{ label()[i] }}</p>
      @for (s of seri(); track s.nama) {
        <p class="flex items-center justify-between gap-4">
          <span class="flex items-center gap-1.5"><span class="size-2.5 rounded-sm" [style.background]="s.warna"></span>{{ s.nama }}</span>
          <span class="font-semibold tabular-nums">{{ format()(s.nilai[i]) }}</span>
        </p>
      }
      @if (seri().length > 1) {
        <p class="flex justify-between gap-4 mt-1 pt-1 border-t border-base-300 font-bold"><span>Total</span><span class="tabular-nums">{{ format()(total(i)) }}</span></p>
      }
    </div>
  }
`;

/** Batang bertumpuk per tanggal (misalnya pendapatan per cabang). */
@Component({
  selector: 'app-grafik-batang',
  host: { class: 'block relative' },
  template: `
    <svg [attr.width]="lebar()" [attr.height]="tinggi" role="img" [attr.aria-label]="judulAria()" (mouseleave)="hover.set(null)">
      ${TEMPLATE_SUMBU}
      @for (k of kolom(); track $index; let i = $index) {
        @if (hover() === i) {
          <rect [attr.x]="tengahX(i) - pita() / 2" y="4" [attr.width]="pita()" [attr.height]="bawahY - 4" fill="#f3f2ee" />
        }
        @for (p of k; track p.nama) {
          <path [attr.d]="p.d" [attr.fill]="p.warna" stroke="#ffffff" stroke-width="2" />
        }
        <!-- area hover lebih besar dari batang -->
        <rect [attr.x]="tengahX(i) - pita() / 2" y="0" [attr.width]="pita()" [attr.height]="tinggi" fill="transparent"
          (mouseenter)="hover.set(i)" />
      }
    </svg>
    ${TEMPLATE_TOOLTIP}
  `,
})
export class GrafikBatang extends GrafikDasar {
  protected readonly puncak = () => Math.max(0, ...this.label().map((_, i) => this.total(i)));

  protected total(i: number) {
    return this.seri().reduce((t, s) => t + (s.nilai[i] ?? 0), 0);
  }

  /** Potongan batang per kolom. Potongan paling atas diberi ujung membulat 4 px, dasar tetap siku. */
  protected readonly kolom = computed(() => {
    const lebarBatang = Math.min(24, this.pita() * 0.6);
    return this.label().map((_, i) => {
      const x = this.tengahX(i) - lebarBatang / 2;
      let dasar = 0;
      const isi = this.seri().filter((s) => (s.nilai[i] ?? 0) > 0);
      return isi.map((s, j) => {
        const bawah = this.y(dasar);
        dasar += s.nilai[i];
        const atas = this.y(dasar);
        const r = j === isi.length - 1 ? Math.min(4, (bawah - atas) / 2, lebarBatang / 2) : 0;
        const d = `M${x},${bawah} V${atas + r} Q${x},${atas} ${x + r},${atas} H${x + lebarBatang - r} Q${x + lebarBatang},${atas} ${x + lebarBatang},${atas + r} V${bawah} Z`;
        return { nama: s.nama, warna: s.warna, d };
      });
    });
  });
}

/** Garis per tanggal (misalnya jumlah kunjungan per klinik), dengan label langsung di ujung garis. */
@Component({
  selector: 'app-grafik-garis',
  host: { class: 'block relative' },
  template: `
    <svg [attr.width]="lebar()" [attr.height]="tinggi" role="img" [attr.aria-label]="judulAria()" (mouseleave)="hover.set(null)">
      ${TEMPLATE_SUMBU}
      @if (hover() !== null) {
        <line [attr.x1]="tengahX(hover()!)" [attr.x2]="tengahX(hover()!)" y1="4" [attr.y2]="bawahY" stroke="#b9b7b0" stroke-dasharray="3 3" />
      }
      @for (g of garis(); track g.nama) {
        <path [attr.d]="g.d" fill="none" [attr.stroke]="g.warna" stroke-width="2" stroke-linejoin="round" stroke-linecap="round" />
        <circle [attr.cx]="g.akhirX" [attr.cy]="g.akhirY" r="4" [attr.fill]="g.warna" stroke="#ffffff" stroke-width="2" />
        @if (hover() !== null) {
          <circle [attr.cx]="tengahX(hover()!)" [attr.cy]="y(g.nilai[hover()!])" r="4" [attr.fill]="g.warna" stroke="#ffffff" stroke-width="2" />
        }
        <!-- label langsung di ujung garis (teks memakai warna tinta, bukan warna seri) -->
        <text [attr.x]="g.akhirX + 9" [attr.y]="g.labelY + 4" font-size="11" font-weight="600" fill="#3b3a37">{{ g.nama }}</text>
      }
      @for (l of label(); track $index; let i = $index) {
        <rect [attr.x]="tengahX(i) - pita() / 2" y="0" [attr.width]="pita()" [attr.height]="tinggi" fill="transparent" (mouseenter)="hover.set(i)" />
      }
    </svg>
    ${TEMPLATE_TOOLTIP}
  `,
})
export class GrafikGaris extends GrafikDasar {
  // Ruang di kanan untuk label nama seri di ujung garis.
  protected override readonly kanan = 104;
  protected override readonly lebarPlot = computed(() => Math.max(10, this.lebar() - KIRI - this.kanan));

  protected readonly puncak = () => Math.max(0, ...this.seri().flatMap((s) => s.nilai));

  protected total(i: number) {
    return this.seri().reduce((t, s) => t + (s.nilai[i] ?? 0), 0);
  }

  protected readonly garis = computed(() =>
    this.seri().map((s) => {
      const titik = s.nilai.map((v, i) => [this.tengahX(i), this.y(v)] as const);
      const akhir = titik[titik.length - 1] ?? [this.kiri, this.bawahY];
      return {
        nama: s.nama, warna: s.warna, nilai: s.nilai,
        d: titik.map(([x, y], i) => `${i ? 'L' : 'M'}${x},${y}`).join(' '),
        akhirX: akhir[0], akhirY: akhir[1], labelY: akhir[1],
      };
    }).map((g, i, semua) => {
      // Geser label yang bertumpuk supaya minimal berjarak 14 px.
      const lebihAtas = semua.slice(0, i).filter((h) => Math.abs(h.akhirY - g.akhirY) < 14).length;
      return { ...g, labelY: g.akhirY + lebihAtas * 14 };
    }));
}
