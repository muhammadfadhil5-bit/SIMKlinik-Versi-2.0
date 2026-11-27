import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ArrowLeft, ArrowRight, BedDouble, Check, Clock, Hospital, Info, LucideAngularModule, MapPin, Phone, Pill } from 'lucide-angular';
import { CABANG, Cabang } from '../../data/cabang';
import { Logo } from '../../shared/logo';

// Halaman informasi untuk cabang yang layanan online-nya belum tersedia (klinik lain dan apotek).
@Component({
  selector: 'app-info-cabang',
  imports: [RouterLink, LucideAngularModule, Logo],
  template: `
    <div data-theme="simfaskes-portal" class="bg-base-200 min-h-screen flex flex-col">
      <header class="px-3 sm:px-6 pt-3">
        <div class="max-w-5xl mx-auto h-14 pl-5 pr-2 bg-base-100 rounded-full shadow-lg shadow-black/5 flex items-center gap-4">
          <app-logo />
          <a routerLink="/staff/login" class="btn btn-primary btn-sm h-10 px-5 rounded-full ml-auto">Masuk</a>
        </div>
      </header>

      <main class="flex-1 max-w-5xl w-full mx-auto px-4 sm:px-6 py-10">
        <a routerLink="/" fragment="cabang" class="inline-flex items-center gap-1.5 text-sm font-semibold text-base-content/75 hover:text-base-content">
          <lucide-icon [img]="ikon.ArrowLeft" class="size-4" aria-hidden="true" /> Semua cabang
        </a>

        <section class="bg-base-100 border border-base-300 rounded-box p-6 sm:p-8 mt-4">
          <div class="flex flex-wrap items-start gap-5">
            <span class="size-14 rounded-2xl bg-secondary/15 text-accent grid place-items-center shrink-0">
              <lucide-icon [img]="cabang().jenis === 'apotek' ? ikon.Pill : ikon.Hospital" class="size-7" aria-hidden="true" />
            </span>
            <div class="min-w-0 flex-1">
              <span class="badge" [class.badge-primary]="cabang().jenis === 'klinik'" [class.badge-secondary]="cabang().jenis === 'apotek'">
                {{ cabang().jenis === 'klinik' ? 'Klinik' : 'Apotek' }}
              </span>
              <h1 class="text-3xl sm:text-4xl font-extrabold tracking-tight mt-2">{{ cabang().nama }}</h1>
              <p class="text-base-content/75 mt-1 inline-flex items-center gap-1.5">
                @if (cabang().rawatInap) { <lucide-icon [img]="ikon.BedDouble" class="size-4 text-accent" aria-hidden="true" /> }
                {{ cabang().layanan }}
              </p>
              <p class="text-sm text-base-content/75 mt-3 max-w-2xl">{{ cabang().ringkas }}</p>
            </div>
          </div>

          <div class="grid md:grid-cols-2 gap-6 mt-8">
            <div>
              <h2 class="font-extrabold">Informasi</h2>
              <ul class="space-y-2.5 mt-3 text-sm">
                <li class="flex gap-2.5"><lucide-icon [img]="ikon.MapPin" class="size-4 mt-0.5 shrink-0 text-accent" aria-hidden="true" />{{ cabang().alamat }}</li>
                <li class="flex gap-2.5"><lucide-icon [img]="ikon.Clock" class="size-4 mt-0.5 shrink-0 text-accent" aria-hidden="true" />{{ cabang().jamBuka }}</li>
                <li class="flex gap-2.5"><lucide-icon [img]="ikon.Phone" class="size-4 mt-0.5 shrink-0 text-accent" aria-hidden="true" />{{ cabang().telepon }}</li>
              </ul>
            </div>
            <div>
              <h2 class="font-extrabold">{{ cabang().jenis === 'apotek' ? 'Produk dan layanan' : 'Layanan dan fasilitas' }}</h2>
              <ul class="space-y-2 mt-3 text-sm">
                @for (f of cabang().fasilitas; track f) {
                  <li class="flex gap-2.5"><lucide-icon [img]="ikon.Check" class="size-4 mt-0.5 shrink-0 text-success" aria-hidden="true" />{{ f }}</li>
                }
              </ul>
            </div>
          </div>

          <p class="alert bg-base-200 border-0 text-sm mt-8">
            <lucide-icon [img]="ikon.Info" class="size-4 shrink-0" aria-hidden="true" />{{ catatan() }}
          </p>
        </section>

        <section class="mt-10" aria-labelledby="judul-lain">
          <h2 id="judul-lain" class="text-xl font-extrabold">Cabang lain</h2>
          <ul class="grid sm:grid-cols-2 gap-3 mt-4">
            @for (c of cabangLain(); track c.kode) {
              <li>
                <a [routerLink]="['/cabang', c.kode]" class="bg-base-100 border border-base-300 rounded-box p-4 flex items-center gap-3 hover:border-primary transition-colors">
                  <span class="min-w-0 flex-1">
                    <span class="block font-bold">{{ c.nama }}</span>
                    <span class="block text-sm text-base-content/70">{{ c.layanan }}</span>
                  </span>
                  <lucide-icon [img]="ikon.ArrowRight" class="size-4 shrink-0" aria-hidden="true" />
                </a>
              </li>
            }
          </ul>
        </section>
      </main>
    </div>
  `,
})
export class InfoCabang {
  readonly cabang = input.required<Cabang>();

  protected readonly ikon = { ArrowLeft, ArrowRight, BedDouble, Check, Clock, Hospital, Info, MapPin, Phone, Pill };
  protected readonly cabangLain = computed(() => CABANG.filter((c) => c.kode !== this.cabang().kode));
  protected readonly catatan = computed(() => {
    const c = this.cabang();
    return c.jenis === 'apotek'
      ? `Silakan datang langsung, atau hubungi ${c.telepon} untuk menanyakan ketersediaan obat sebelum berangkat.`
      : `Pendaftaran online untuk cabang ini sedang kami siapkan. Sementara itu, silakan datang langsung atau hubungi ${c.telepon}.`;
  });
}
