import { Component, ElementRef, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LucideAngularModule, Menu, X } from 'lucide-angular';

/** Satu tautan di menu. `link` kosong (null) = halaman yang sedang dibuka, dipakai bersama `fragment`. */
export interface TautanMenu {
  label: string;
  link: string | null;
  fragment?: string;
}

let nomor = 0;

// Menu navigasi untuk HP dan tablet: tombol garis tiga di header yang membuka panel berisi tautan.
// Panel memakai atribut HTML `popover`, jadi tampil di lapisan paling atas browser. Header memakai efek blur
// (backdrop-filter) yang membuat elemen `fixed` di dalamnya ikut terkurung; popover tidak terkena masalah itu,
// dan otomatis tertutup saat menekan Esc atau mengetuk di luar panel.
// Di layar lebar header sudah menampilkan tautan sendiri, jadi tombolnya disembunyikan lewat kelas `sembunyi`.
@Component({
  selector: 'app-menu-hp',
  imports: [RouterLink, LucideAngularModule],
  template: `
    <button type="button" class="btn btn-ghost btn-circle size-10 min-h-10" [class]="sembunyi()"
      [attr.popovertarget]="id" [attr.aria-expanded]="buka()" [attr.aria-label]="buka() ? 'Tutup menu' : 'Buka menu'">
      <lucide-icon [img]="buka() ? ikon.X : ikon.Menu" class="size-5" aria-hidden="true" />
    </button>
    <nav #panel [id]="id" popover class="menu-hp bg-base-100 text-base-content rounded-3xl shadow-2xl p-2" aria-label="Menu"
      (toggle)="buka.set($any($event).newState === 'open')">
      <ul>
        @for (t of tautan(); track t.label) {
          <li>
            @if (t.link === null) {
              <a [routerLink]="[]" [fragment]="t.fragment" (click)="tutup()"
                class="flex items-center min-h-12 px-4 rounded-2xl font-semibold hover:bg-base-200">{{ t.label }}</a>
            } @else {
              <a [routerLink]="t.link" [fragment]="t.fragment" (click)="tutup()"
                class="flex items-center min-h-12 px-4 rounded-2xl font-semibold hover:bg-base-200">{{ t.label }}</a>
            }
          </li>
        }
      </ul>
    </nav>
  `,
  styles: `
    .menu-hp {
      position: fixed;
      inset: 4.6rem 0.75rem auto auto;
      margin: 0;
      width: min(24rem, calc(100vw - 1.5rem));
      border: 0;
    }
    .menu-hp:popover-open { animation: muncul-menu 0.18s ease-out; }
    .menu-hp::backdrop { background: rgb(0 0 0 / 0.25); }
    @keyframes muncul-menu { from { opacity: 0; transform: translateY(-6px) scale(0.98); } }
    @media (prefers-reduced-motion: reduce) { .menu-hp:popover-open { animation: none; } }
  `,
})
export class MenuHp {
  readonly tautan = input.required<TautanMenu[]>();
  /** Kelas untuk menyembunyikan tombol menu di layar lebar, misalnya "md:hidden" atau "lg:hidden". */
  readonly sembunyi = input('md:hidden');
  protected readonly id = `menu-hp-${++nomor}`;
  protected readonly buka = signal(false);
  protected readonly ikon = { Menu, X };
  private readonly panel = viewChild<ElementRef<HTMLElement>>('panel');

  protected tutup() {
    this.panel()?.nativeElement.hidePopover();
  }
}
