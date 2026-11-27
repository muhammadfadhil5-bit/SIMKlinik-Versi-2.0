import { Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';
import { Kunjungan } from '../../core/model';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

@Component({
  selector: 'app-form-bayar',
  imports: [FormsModule, InfoPasien],
  template: `
    <div>
      <app-info-pasien [k]="k()" />
      <table class="table table-sm">
        <thead><tr><th>Rincian</th><th class="text-right">Jumlah</th></tr></thead>
        <tbody>
          @for (b of baris(); track b.nama) { <tr><td>{{ b.nama }}</td><td class="text-right tabular-nums">{{ rupiah(b.jumlah) }}</td></tr> }
        </tbody>
        <tfoot>
          <tr><td class="text-base-content">Total tagihan</td><td class="text-right tabular-nums text-base-content">{{ rupiah(total()) }}</td></tr>
          @if (bpjs()) { <tr><td class="text-base-content">Ditanggung BPJS Kesehatan</td><td class="text-right tabular-nums text-base-content">-{{ rupiah(total()) }}</td></tr> }
        </tfoot>
      </table>
      <div class="flex flex-wrap items-end justify-between gap-4 mt-5 pt-4 border-t border-base-300">
        <div><p class="text-sm text-base-content/70">Harus dibayar</p><p class="text-3xl font-extrabold text-primary tabular-nums">{{ rupiah(bpjs() ? 0 : total()) }}</p></div>
        <div class="flex flex-wrap items-end gap-2">
          @if (!bpjs()) {
            <label class="block w-44">
              <span class="block text-sm font-semibold mb-1.5">Metode</span>
              <select class="select w-full" name="metode" [ngModel]="metode()" (ngModelChange)="metode.set($event)">
                @for (m of daftarMetode; track m) { <option [value]="m">{{ m }}</option> }
              </select>
            </label>
          }
          <button type="button" class="btn btn-primary" [disabled]="menyimpan()" (click)="bayar()">{{ bpjs() ? 'Selesaikan tagihan' : 'Terima pembayaran' }}</button>
        </div>
      </div>
    </div>
  `,
})
export class FormBayar {
  readonly k = input.required<Kunjungan>();
  private readonly klinik = inject(Klinik);

  protected readonly rupiah = rupiah;
  protected readonly daftarMetode = ['Tunai', 'Transfer', 'QRIS (simulasi)'];
  protected readonly metode = signal('Tunai');

  /** Tagihan terbentuk dari tarif poli, pemeriksaan lab, dan obat. */
  protected readonly baris = computed(() => {
    const k = this.k();
    return [
      { nama: `Konsultasi ${this.klinik.namaPoli(k.poliId)}`, jumlah: this.klinik.poli().find((p) => p.id === k.poliId)?.tarif ?? 0 },
      ...k.labOrders.map((l) => ({ nama: l.nama, jumlah: l.harga })),
      ...k.resep.map((r) => ({ nama: `${r.nama} x ${r.jumlah}`, jumlah: r.harga * r.jumlah })),
    ];
  });
  protected readonly total = computed(() => this.baris().reduce((a, b) => a + b.jumlah, 0));
  protected readonly bpjs = computed(() => this.k().penjamin === 'BPJS Kesehatan');

  protected readonly menyimpan = signal(false);

  /**
   * Catat pembayaran di server. Server menghitung ulang tagihan dari tarif poli dan master obat/lab.
   * Tanpa resep kunjungan langsung selesai; dengan resep tetap BILLING sampai farmasi menyerahkan obat.
   */
  protected async bayar() {
    const k = this.k();
    this.menyimpan.set(true);
    await this.klinik.bayar(k.id, k.tiket, this.bpjs() ? 'BPJS Kesehatan' : this.metode());
    this.menyimpan.set(false);
  }
}

@Component({
  selector: 'app-kasir',
  imports: [PageHeader, DaftarPasien, Kosong, FormBayar],
  template: `
    <app-page-header judul="Kasir" sub="Tagihan terbentuk otomatis dari layanan, laboratorium, dan obat." />
    <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
      <app-daftar-pasien judul="Tagihan terbuka" [daftar]="daftar()" [pilihId]="terpilih()[0]?.id" (pilih)="pilih.set($event)" kosong="Tagihan muncul setelah dokter selesai memeriksa." />
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @for (k of terpilih(); track k.id) { <app-form-bayar [k]="k" /> } @empty { <app-kosong judul="Tidak ada tagihan terbuka" /> }
      </section>
    </div>
  `,
})
export class Kasir {
  private readonly klinik = inject(Klinik);
  protected readonly pilih = signal<number | null>(null);
  protected readonly daftar = computed(() => this.klinik.kunjungan().filter((k) => k.status === 'BILLING' && !k.dibayar));
  protected readonly terpilih = computed(() => {
    const k = this.daftar().find((x) => x.id === this.pilih()) ?? this.daftar()[0];
    return k ? [k] : [];
  });
}
