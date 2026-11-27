import { Component, computed, inject } from '@angular/core';
import { Klinik } from '../../core/klinik';
import { Kosong, PageHeader, StatusBadge } from '../../shared/ui';

const MENUNGGU = ['REGISTERED', 'WAITING'];
const DILAYANI = ['TRIAGE', 'IN_CONSULTATION', 'SUPPORTING_SERVICE', 'BILLING'];

@Component({
  selector: 'app-dashboard',
  imports: [PageHeader, Kosong, StatusBadge],
  template: `
    <app-page-header judul="Dashboard" sub="Ringkasan operasional klinik hari ini." />
    <div class="grid grid-cols-2 lg:grid-cols-4 gap-3">
      @for (s of statistik(); track s.label) {
        <section class="bg-base-100 border border-base-300 rounded-box p-4">
          <p class="text-sm text-base-content/70">{{ s.label }}</p>
          <p class="text-3xl font-extrabold tabular-nums mt-1">{{ s.nilai }}</p>
        </section>
      }
    </div>
    <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.5fr)] gap-4 mt-4">
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        <h2 class="font-extrabold">Kunjungan per poli</h2>
        <ul class="space-y-4 mt-4">
          @for (p of perPoli(); track p.id) {
            <li>
              <div class="flex justify-between text-sm"><span class="font-semibold">{{ p.nama }}</span><span class="tabular-nums text-base-content/70">{{ p.selesai }} dari {{ p.total }} selesai</span></div>
              <progress class="progress progress-primary w-full mt-1.5" [value]="p.selesai" [max]="p.total || 1" [attr.aria-label]="'Progres ' + p.nama"></progress>
            </li>
          }
        </ul>
      </section>
      <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
        <h2 class="font-extrabold px-5 pt-5 pb-3">Kunjungan terbaru</h2>
        @if (terbaru().length === 0) {
          <app-kosong judul="Belum ada kunjungan hari ini" />
        } @else {
          <div class="overflow-x-auto">
            <table class="table table-sm">
              <thead><tr><th>Tiket</th>@if (adaIdentitas()) {<th>Pasien</th>}<th>Poli</th><th>Status</th></tr></thead>
              <tbody>
                @for (k of terbaru(); track k.id) {
                  <tr>
                    <td class="font-bold text-primary tabular-nums">{{ k.tiket }}</td>
                    @if (adaIdentitas()) { <td class="whitespace-nowrap">{{ k.nama }}</td> }
                    <td class="whitespace-nowrap">{{ klinik.namaPoli(k.poliId) }}</td>
                    <td><app-status-badge [status]="k.status" /></td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      </section>
    </div>
  `,
})
export class Dashboard {
  protected readonly klinik = inject(Klinik);

  protected readonly statistik = computed(() => {
    const k = this.klinik.kunjungan();
    const hitung = (daftar: string[]) => k.filter((x) => daftar.includes(x.status)).length;
    return [
      { label: 'Kunjungan hari ini', nilai: k.length },
      { label: 'Menunggu', nilai: hitung(MENUNGGU) },
      { label: 'Sedang dilayani', nilai: hitung(DILAYANI) },
      { label: 'Selesai', nilai: hitung(['COMPLETED']) },
    ];
  });

  protected readonly perPoli = computed(() =>
    this.klinik.poli().map((p) => {
      const milik = this.klinik.kunjungan().filter((k) => k.poliId === p.id);
      return { id: p.id, nama: p.nama, total: milik.length, selesai: milik.filter((k) => k.status === 'COMPLETED').length };
    }),
  );

  protected readonly terbaru = computed(() => [...this.klinik.kunjungan()].reverse().slice(0, 6));
  /** Owner tidak menerima identitas pasien dari API, jadi kolom Pasien disembunyikan. */
  protected readonly adaIdentitas = computed(() => this.terbaru().some((k) => k.nama));
}
