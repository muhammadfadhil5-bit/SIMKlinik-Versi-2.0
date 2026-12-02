import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ArrowLeft, Bike, Check, LucideAngularModule, Store } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { CARA_BAYAR, LANGKAH, Pesanan, infoStatus, jamTanggal } from '../../data/apotek';
import { CABANG } from '../../data/cabang';
import { Logo } from '../../shared/logo';

// /apotek/lacak?kode=APT-XXXXXX
// Nomor HP tidak ditaruh di alamat (data pribadi). Dari checkout, nomor HP dibawa lewat state navigasi.
// Pembeli memantau pesanan obat. Wajib kode + nomor HP, supaya orang lain tidak bisa melihat pesanan.
// Status diperbarui otomatis tiap 10 detik selama pesanan belum selesai.
@Component({
  selector: 'app-lacak-pesanan',
  imports: [FormsModule, RouterLink, LucideAngularModule, Logo],
  template: `
    <div data-theme="simfaskes-portal" class="bg-base-200 min-h-screen">
      <header class="px-3 sm:px-6 pt-3">
        <div class="max-w-3xl mx-auto h-14 pl-5 pr-2 bg-base-100 rounded-full shadow-lg shadow-black/5 flex items-center gap-4">
          <app-logo />
          @if (apotek; as a) { <a [routerLink]="['/cabang', a.kode]" class="btn btn-primary btn-sm h-10 px-5 rounded-full ml-auto">Pesan obat</a> }
        </div>
      </header>

      <main class="max-w-3xl mx-auto px-4 sm:px-6 py-10">
        @if (apotek; as a) {
          <a [routerLink]="['/cabang', a.kode]" class="inline-flex items-center gap-1.5 text-sm font-semibold text-base-content/75 hover:text-base-content">
            <lucide-icon [img]="ikon.ArrowLeft" class="size-4" aria-hidden="true" /> {{ a.nama }}
          </a>
        }
        <h1 class="text-3xl sm:text-4xl font-extrabold tracking-tight mt-4">Lacak pesanan obat</h1>
        <p class="text-base-content/75 mt-1">Masukkan kode pesanan dan nomor HP yang dipakai saat memesan.</p>

        <form class="bg-base-100 border border-base-300 rounded-box p-4 mt-6 grid sm:grid-cols-[1fr_1fr_auto] gap-3 items-end" (ngSubmit)="cari()">
          <label class="block">
            <span class="text-sm font-bold">Kode pesanan</span>
            <input class="input w-full mt-1 uppercase" name="kode" placeholder="APT-XXXXXX" [ngModel]="isiKode()" (ngModelChange)="isiKode.set($event)" />
          </label>
          <label class="block">
            <span class="text-sm font-bold">Nomor HP</span>
            <input class="input w-full mt-1" name="hp" type="tel" inputmode="numeric" placeholder="08xxxxxxxxxx" [ngModel]="isiHp()" (ngModelChange)="isiHp.set($event)" />
          </label>
          <button type="submit" class="btn btn-primary rounded-full" [disabled]="memuat()">Lacak</button>
        </form>

        @if (galat()) { <p role="alert" class="alert alert-warning mt-4 text-sm">{{ galat() }}</p> }

        @if (pesanan(); as p) {
          @let st = info(p.status);
          <section class="bg-base-100 border border-base-300 rounded-box p-5 sm:p-6 mt-6" aria-live="polite">
            <div class="flex flex-wrap items-start justify-between gap-3">
              <div>
                <p class="text-sm text-base-content/70">Pesanan {{ p.kode }} · {{ jam(p.dibuatPada) }}</p>
                <h2 class="text-2xl font-extrabold mt-1">{{ st.label }}</h2>
                <p class="text-sm text-base-content/75 mt-1">{{ st.info }}</p>
              </div>
              <span class="badge gap-1.5 font-semibold">
                <lucide-icon [img]="p.metode === 'ANTAR' ? ikon.Bike : ikon.Store" class="size-3.5" aria-hidden="true" />
                {{ p.metode === 'ANTAR' ? 'Dijemput ojol' : 'Ambil sendiri' }}
              </span>
            </div>

            @if (p.catatanApoteker) {
              <p class="alert text-sm mt-4" [class]="p.status === 'DITOLAK' ? 'alert-error alert-soft' : 'bg-base-200 border-0'"><b>Catatan apoteker:</b> {{ p.catatanApoteker }}</p>
            }

            @if (!gagal(p.status)) {
              <ol class="mt-6 grid gap-0" [style.grid-template-columns]="'repeat(' + langkah().length + ', minmax(0, 1fr))'">
                @for (l of langkah(); track l; let i = $index) {
                  @let lewat = i <= posisi();
                  <li class="text-center">
                    <div class="flex items-center">
                      <span class="h-1 flex-1" [class]="i === 0 ? 'invisible' : lewat ? 'bg-primary' : 'bg-base-300'"></span>
                      <span class="size-8 rounded-full grid place-items-center text-xs font-bold shrink-0" [class]="lewat ? 'bg-primary text-primary-content' : 'bg-base-200 text-base-content/60'">
                        @if (i < posisi() || p.status === 'SELESAI') { <lucide-icon [img]="ikon.Check" class="size-4" aria-hidden="true" /> } @else { {{ i + 1 }} }
                      </span>
                      <span class="h-1 flex-1" [class]="i === langkah().length - 1 ? 'invisible' : i < posisi() ? 'bg-primary' : 'bg-base-300'"></span>
                    </div>
                    <span class="block text-xs mt-2 px-1" [class]="i === posisi() ? 'font-bold' : 'text-base-content/65'">{{ info(l).label }}</span>
                  </li>
                }
              </ol>
            }

            <div class="grid sm:grid-cols-2 gap-6 mt-8">
              <div>
                <h3 class="font-bold text-sm">Rincian obat</h3>
                <ul class="text-sm mt-2 space-y-1.5">
                  @for (i of p.item; track i.obatId) {
                    <li class="flex justify-between gap-3"><span>{{ i.jumlah }} × {{ i.namaObat }}</span><span class="tabular-nums whitespace-nowrap">{{ rupiah(i.harga * i.jumlah) }}</span></li>
                  }
                </ul>
                <dl class="text-sm mt-3 pt-3 border-t border-base-300 space-y-1">
                  <div class="flex justify-between"><dt>Subtotal</dt><dd class="tabular-nums">{{ rupiah(p.subtotal) }}</dd></div>
                  @if (p.ongkir > 0) {
                    <div class="flex justify-between"><dt>Ongkir ojol</dt><dd class="tabular-nums">{{ rupiah(p.ongkir) }}</dd></div>
                  }
                  <div class="flex justify-between font-extrabold"><dt>Total tagihan</dt><dd class="tabular-nums">{{ rupiah(p.total) }}</dd></div>
                  <div class="flex justify-between text-base-content/70"><dt>Cara bayar</dt><dd>{{ caraBayar[p.metodeBayar] ?? p.metodeBayar }}</dd></div>
                </dl>
              </div>
              <div>
                <h3 class="font-bold text-sm">Riwayat</h3>
                <ul class="text-sm mt-2 space-y-1.5">
                  @for (r of p.riwayat; track $index) {
                    <li class="flex justify-between gap-3"><span>{{ info(r.status).label }}</span><span class="tabular-nums text-base-content/65">{{ jam(r.waktu) }}</span></li>
                  }
                </ul>
                @if (p.metode === 'ANTAR') {
                  <h3 class="font-bold text-sm mt-5">Titik jemput ojol</h3>
                  <p class="text-sm text-base-content/75 mt-1">{{ apotek?.alamat }}</p>
                  <p class="text-xs text-base-content/65 mt-1">Ongkir dibayar langsung di aplikasi ojol Anda. Sebutkan kode {{ p.kode }} ke kurir.</p>
                }
              </div>
            </div>
          </section>
        }
      </main>
    </div>
  `,
})
export class LacakPesanan implements OnInit {
  readonly kode = input<string>();

  private readonly api = inject(Api);
  private readonly router = inject(Router);

  protected readonly ikon = { ArrowLeft, Bike, Check, Store };
  protected readonly rupiah = rupiah;
  protected readonly jam = jamTanggal;
  protected readonly caraBayar = CARA_BAYAR;
  protected readonly apotek = CABANG.find((c) => c.jenis === 'apotek' && c.kodeFasilitas);

  protected readonly isiKode = signal('');
  protected readonly isiHp = signal('');
  protected readonly pesanan = signal<Pesanan | null>(null);
  protected readonly galat = signal('');
  protected readonly memuat = signal(false);

  protected readonly langkah = computed(() => LANGKAH[this.pesanan()?.metode ?? 'AMBIL']);
  /** Posisi status sekarang di urutan langkah. Menunggu resep dihitung sebagai langkah pertama. */
  protected readonly posisi = computed(() => {
    const s = this.pesanan()?.status;
    return Math.max(0, (this.langkah() as readonly string[]).indexOf(s === 'MENUNGGU_RESEP' ? 'BARU' : s ?? ''));
  });

  constructor() {
    const t = setInterval(() => {
      const p = this.pesanan();
      if (p && !['SELESAI', 'DITOLAK', 'DIBATALKAN'].includes(p.status)) this.ambil(p.kode, this.isiHp(), true);
    }, 10000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  ngOnInit() {
    this.isiKode.set(this.kode() ?? '');
    const hp = (history.state as { hp?: string } | null)?.hp ?? '';
    this.isiHp.set(hp);
    if (this.kode() && hp) this.ambil(this.kode()!, hp);
  }

  protected info(status: string) {
    return infoStatus(status, this.pesanan()?.metode);
  }

  protected gagal(status: string) {
    return status === 'DITOLAK' || status === 'DIBATALKAN';
  }

  protected cari() {
    const kode = this.isiKode().trim().toUpperCase();
    if (!kode || !this.isiHp().trim()) {
      this.galat.set('Isi kode pesanan dan nomor HP.');
      return;
    }
    // Kode disimpan di alamat supaya mudah dibagikan; nomor HP tidak.
    this.router.navigate([], { queryParams: { kode }, replaceUrl: true });
    this.ambil(kode, this.isiHp());
  }

  private async ambil(kode: string, hp: string, diam = false) {
    if (!diam) this.memuat.set(true);
    try {
      this.pesanan.set(await this.api.get<Pesanan>(`/apotek/lacak/${encodeURIComponent(kode)}?hp=${encodeURIComponent(hp)}`));
      this.galat.set('');
    } catch (e) {
      if (diam) return;
      this.pesanan.set(null);
      this.galat.set(e instanceof ApiError ? e.message : 'Pesanan belum bisa dimuat.');
    } finally {
      this.memuat.set(false);
    }
  }
}
