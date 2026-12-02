import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { labBelumDibayar } from '../../core/model';
import { HasilSplitBayar, SplitBayar } from '../../shared/split-bayar';

interface TagihanLab {
  kunjunganId: number; penjamin: string; ditanggung: boolean; total: number;
  lab: { id: number; nama: string; harga: number }[];
  riwayat: { id: number; nomor: string; total: number; metodeBayar: string; dibayarPada: string }[];
}

/** Form bayar lab satu kunjungan: rincian lab, split payment, lalu struk. */
@Component({
  selector: 'app-form-bayar-lab',
  imports: [SplitBayar],
  template: `
    @if (data(); as d) {
      <table class="table table-sm">
        <thead><tr><th>Pemeriksaan lab</th><th class="text-right">Harga</th></tr></thead>
        <tbody>
          @for (l of d.lab; track l.id) { <tr><td>{{ l.nama }}</td><td class="text-right tabular-nums">{{ rp(l.harga) }}</td></tr> }
        </tbody>
        <tfoot><tr><td class="text-base-content">Total lab</td><td class="text-right tabular-nums text-base-content">{{ rp(d.total) }}</td></tr></tfoot>
      </table>
      @if (d.total > 0) {
        <div class="mt-3"><p class="text-sm font-semibold mb-1">Pembayaran</p><app-split-bayar [total]="d.total" [nonaktif]="lihat()" (berubah)="split.set($event)" /></div>
      }
      <div class="flex justify-end mt-3">
        <button type="button" class="btn btn-primary" [disabled]="lihat() || proses() || (d.total > 0 && !split()?.valid)" (click)="bayar()">Terima pembayaran lab</button>
      </div>
    } @else if (galat()) { <p class="text-error text-sm">{{ galat() }}</p> } @else { <p class="text-sm text-base-content/60">Memuat…</p> }
    @if (data() && galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
  `,
})
export class FormBayarLab {
  readonly kunjunganId = input.required<number>();
  readonly lihat = input(false);
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  private readonly router = inject(Router);
  protected readonly rp = rupiah;
  protected readonly data = signal<TagihanLab | null>(null);
  protected readonly split = signal<HasilSplitBayar | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');

  constructor() {
    effect(() => {
      const id = this.kunjunganId();
      this.data.set(null); this.galat.set('');
      this.api.get<TagihanLab>(`/pelayanan/${id}/lab-tagihan`).then((d) => this.data.set(d))
        .catch((e) => this.galat.set(e instanceof ApiError ? e.message : 'Tagihan lab gagal dimuat.'));
    });
  }

  protected async bayar() {
    const d = this.data();
    if (!d) return;
    this.proses.set(true); this.galat.set('');
    try {
      const s = this.split();
      const p = await this.api.post<{ id: number; nomor: string; total: number }>(`/pelayanan/${d.kunjunganId}/bayar-lab`,
        { metode: 'Tunai', pembayaran: d.total > 0 && s ? s.baris : null });
      await this.klinik.muatKunjungan();
      this.klinik.beriTahu(`Pembayaran lab ${p.nomor} tercatat. Pasien bisa diperiksa di laboratorium.`);
      // Struk lab (rincian per metode bayar + kembalian), cetak otomatis sesuai pengaturan printer cabang.
      this.router.navigate(['/staff/cetak/struk-klinik', 'LAB', p.id]);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Pembayaran lab gagal.'); }
    finally { this.proses.set(false); }
  }
}

/**
 * Antrean "bayar lab dulu" di halaman Kasir: pasien umum rawat jalan yang dirujuk dokter ke laboratorium dan biaya labnya
 * belum dibayar. Lab baru bisa mengisi hasil setelah lunas (dijaga server). BPJS/asuransi tidak masuk daftar ini.
 */
@Component({
  selector: 'app-kasir-lab',
  imports: [FormBayarLab],
  template: `
    @if (daftar().length) {
      <section class="bg-base-100 border border-warning rounded-box p-4 mb-4">
        <h2 class="font-extrabold">Bayar lab dulu <span class="badge badge-warning badge-sm">{{ daftar().length }}</span></h2>
        <p class="text-sm text-base-content/70 mb-3">Pasien umum yang dirujuk ke laboratorium. Hasil lab baru bisa diisi setelah biaya lab dibayar.</p>
        <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
          <ul class="menu bg-base-200 rounded-box w-full p-1">
            @for (k of daftar(); track k.id) {
              <li><button type="button" [class.menu-active]="terpilih()?.id === k.id" (click)="pilih.set(k.id)">
                <span class="font-bold">{{ k.tiket }}</span> {{ k.nama }}
                <span class="text-xs text-base-content/60">{{ jumlahLab(k) }} pemeriksaan</span>
              </button></li>
            }
          </ul>
          @if (terpilih(); as k) { <div><app-form-bayar-lab [kunjunganId]="k.id" [lihat]="lihat()" /></div> }
        </div>
      </section>
    }
  `,
})
export class KasirLab {
  private readonly klinik = inject(Klinik);
  private readonly auth = inject(Auth);
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Kasir'));
  protected readonly pilih = signal<number | null>(null);
  protected readonly daftar = computed(() => this.klinik.kunjungan().filter((k) => k.status === 'SUPPORTING_SERVICE' && labBelumDibayar(k).length > 0));
  protected readonly terpilih = computed(() => this.daftar().find((k) => k.id === this.pilih()) ?? this.daftar()[0] ?? null);
  protected jumlahLab(k: Parameters<typeof labBelumDibayar>[0]) { return labBelumDibayar(k).length; }
}
