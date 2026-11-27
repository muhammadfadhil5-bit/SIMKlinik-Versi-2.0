import { Component, computed, inject, input, signal } from '@angular/core';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { Kunjungan } from '../../core/model';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

@Component({
  selector: 'app-form-resep',
  imports: [InfoPasien],
  template: `
    <div>
      <app-info-pasien [k]="k()" />
      @if (k().vital?.alergi && k().vital?.alergi !== '-') {
        <p role="alert" class="alert alert-error alert-soft mb-4 text-sm"><b>Alergi:</b> {{ k().vital?.alergi }}</p>
      }
      <ul class="divide-y divide-base-300 border border-base-300 rounded-lg">
        @for (r of k().resep; track r.obatId) {
          <li class="px-4 py-3 flex justify-between gap-3">
            <span><span class="font-bold block">{{ r.nama }}</span><span class="text-sm text-base-content/70">{{ r.aturan }}</span></span>
            <span class="font-extrabold tabular-nums whitespace-nowrap">{{ r.jumlah }} {{ satuan(r.obatId) }}</span>
          </li>
        }
      </ul>
      @if (kurang(); as o) { <p role="alert" class="text-sm text-error font-semibold mt-3">Stok {{ o.nama }} tidak mencukupi.</p> }
      <label class="flex items-start gap-2.5 text-sm mt-4 cursor-pointer">
        <input type="checkbox" class="checkbox checkbox-sm checkbox-primary mt-0.5" [checked]="cek()" (change)="cek.set($any($event.target).checked)" />
        Resep sudah diverifikasi dan identitas pasien sudah dicocokkan.
      </label>
      <button type="button" class="btn btn-primary mt-4" [disabled]="!cek() || !!kurang()" (click)="serahkan()">Serahkan obat</button>
    </div>
  `,
})
export class FormResep {
  readonly k = input.required<Kunjungan>();
  private readonly klinik = inject(Klinik);
  protected readonly cek = signal(false);

  /** Obat pertama di resep yang stoknya tidak cukup, jika ada. */
  protected readonly kurang = computed(() =>
    this.k().resep.find((r) => (this.klinik.obat().find((o) => o.id === r.obatId)?.stok ?? 0) < r.jumlah),
  );

  protected satuan(obatId: number) {
    return this.klinik.obat().find((o) => o.id === obatId)?.satuan;
  }

  protected async serahkan() {
    const k = this.k();
    // Stok dikurangi di server dalam satu transaksi, lalu kunjungan selesai.
    await this.klinik.serahkanObat(k.id, k.tiket);
  }
}

@Component({
  selector: 'app-farmasi',
  imports: [PageHeader, DaftarPasien, Kosong, FormResep],
  template: `
    <app-page-header judul="Farmasi" sub="Resep muncul setelah pembayaran selesai." />
    <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
      <app-daftar-pasien judul="Resep masuk" [daftar]="daftar()" [pilihId]="terpilih()[0]?.id" (pilih)="pilih.set($event)" kosong="Selesaikan pembayaran di kasir terlebih dahulu." />
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @for (k of terpilih(); track k.id) { <app-form-resep [k]="k" /> } @empty { <app-kosong judul="Tidak ada resep masuk" /> }
      </section>
    </div>
    <section class="bg-base-100 border border-base-300 rounded-box mt-4 overflow-hidden">
      <h2 class="font-extrabold px-5 pt-5 pb-3">Stok obat</h2>
      <div class="overflow-x-auto">
        <table class="table table-sm">
          <thead><tr><th>Obat</th><th class="hidden sm:table-cell">Batch</th><th class="hidden sm:table-cell">Kedaluwarsa</th><th class="text-right">Harga</th><th class="text-right">Stok</th></tr></thead>
          <tbody>
            @for (o of klinik.obat(); track o.id) {
              <tr>
                <td><span class="font-semibold sm:whitespace-nowrap">{{ o.nama }}</span><span class="block sm:hidden text-xs text-base-content/60 tabular-nums">{{ o.batch }} · ED {{ o.kedaluwarsa }}</span></td><td class="hidden sm:table-cell">{{ o.batch }}</td><td class="hidden sm:table-cell tabular-nums">{{ o.kedaluwarsa }}</td>
                <td class="text-right tabular-nums">{{ rupiah(o.harga) }}</td>
                <td class="text-right tabular-nums whitespace-nowrap">{{ o.stok }} @if (o.stok < 50) { <span class="badge badge-xs badge-warning ml-1">Menipis</span> }</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
})
export class Farmasi {
  protected readonly klinik = inject(Klinik);
  protected readonly rupiah = rupiah;
  protected readonly pilih = signal<number | null>(null);
  protected readonly daftar = computed(() =>
    this.klinik.kunjungan().filter((k) => k.status === 'BILLING' && k.dibayar && k.resep.length > 0 && !k.obatDiserahkan),
  );
  protected readonly terpilih = computed(() => {
    const k = this.daftar().find((x) => x.id === this.pilih()) ?? this.daftar()[0];
    return k ? [k] : [];
  });
}
