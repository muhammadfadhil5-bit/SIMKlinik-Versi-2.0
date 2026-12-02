import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api } from '../core/api';

export interface MetodeBayar { kode: string; label: string; tunai: boolean }
export interface BarisBayar { metode: string; jumlah: number; noReferensi: string | null }
export interface HasilSplitBayar { baris: BarisBayar[]; valid: boolean; kembalian: number; sisa: number }

const rp = (n: number) => 'Rp' + Math.round(n).toLocaleString('id-ID');

// Split payment kasir (klinik & apotek): satu tagihan dibayar beberapa metode. Sisa & kembalian dihitung realtime di layar;
// aturan yang sama divalidasi lagi di server (lunas tepat, non-tunai ≤ sisa, kembalian hanya dari tunai, nomor referensi wajib non-tunai).
@Component({
  selector: 'app-split-bayar',
  imports: [FormsModule],
  template: `
    <div class="grid gap-2">
      @for (b of baris(); track $index; let i = $index) {
        <div class="grid grid-cols-[1fr_130px_1fr_auto] gap-2 items-center">
          <select class="select select-sm" [name]="'metode' + i" [ngModel]="b.metode" (ngModelChange)="ubah(i, { metode: $event })" [disabled]="nonaktif()">
            @for (m of metode(); track m.kode) { <option [value]="m.kode">{{ m.label }}</option> }
          </select>
          <input type="number" min="0" class="input input-sm text-right" [name]="'jumlah' + i" [ngModel]="b.jumlah" (ngModelChange)="ubah(i, { jumlah: +$event || 0 })"
            [attr.aria-label]="'Nominal baris ' + (i + 1)" [disabled]="nonaktif()" />
          @if (tunai(b.metode)) { <span class="text-xs text-base-content/60">uang diterima (boleh lebih, ada kembalian)</span> }
          @else { <input class="input input-sm" [name]="'ref' + i" maxlength="60" placeholder="No. referensi (wajib)" [ngModel]="b.noReferensi" (ngModelChange)="ubah(i, { noReferensi: $event })"
            [class.input-error]="!b.noReferensi?.trim()" [disabled]="nonaktif()" /> }
          <button type="button" class="btn btn-ghost btn-sm btn-square" [disabled]="baris().length === 1 || nonaktif()" (click)="hapus(i)" [attr.aria-label]="'Hapus baris ' + (i + 1)">✕</button>
        </div>
      }
      <div class="flex flex-wrap items-center justify-between gap-2 text-sm">
        <button type="button" class="btn btn-ghost btn-xs" [disabled]="nonaktif() || baris().length >= 10" (click)="tambah()">+ Tambah metode</button>
        <span class="flex gap-4">
          <span>Sisa: <b class="tabular-nums" [class.text-error]="hitung().sisa > 0" [class.text-success]="hitung().sisa === 0">{{ rp(hitung().sisa) }}</b></span>
          <span>Kembalian: <b class="tabular-nums">{{ rp(hitung().kembalian) }}</b></span>
        </span>
      </div>
      @if (hitung().pesan) { <p class="text-error text-xs font-semibold">{{ hitung().pesan }}</p> }
    </div>
  `,
})
export class SplitBayar {
  /** Total yang harus dibayar pasien. */
  readonly total = input.required<number>();
  readonly nonaktif = input(false);
  readonly berubah = output<HasilSplitBayar>();
  private readonly api = inject(Api);
  protected readonly rp = rp;
  protected readonly metode = signal<MetodeBayar[]>([{ kode: 'TUNAI', label: 'Tunai', tunai: true }]);
  protected readonly baris = signal<BarisBayar[]>([]);

  constructor() {
    this.api.get<MetodeBayar[]>('/metode-bayar').then((m) => this.metode.set(m)).catch(() => {});
    // Total berubah (mis. item dipindah ke tagihan pribadi): mulai lagi dari satu baris tunai sebesar total.
    effect(() => { const t = this.total(); this.baris.set([{ metode: 'TUNAI', jumlah: t, noReferensi: null }]); });
    effect(() => { const h = this.hitung(); this.berubah.emit({ baris: this.baris(), valid: h.valid, kembalian: h.kembalian, sisa: h.sisa }); });
  }

  protected tunai(kode: string) { return this.metode().find((m) => m.kode === kode)?.tunai ?? kode === 'TUNAI'; }

  /** Sama dengan aturan server: non-tunai ≤ sisa, tunai melunasi sisa, kelebihan tunai = kembalian. */
  protected readonly hitung = computed(() => {
    const total = this.total(), b = this.baris();
    const nonTunai = b.filter((x) => !this.tunai(x.metode)).reduce((a, x) => a + (x.jumlah || 0), 0);
    const uangTunai = b.filter((x) => this.tunai(x.metode)).reduce((a, x) => a + (x.jumlah || 0), 0);
    const sisaSetelahNonTunai = total - nonTunai;
    let pesan = '';
    if (b.some((x) => !(x.jumlah > 0))) pesan = 'Nominal tiap baris harus lebih dari 0.';
    else if (nonTunai > total) pesan = 'Nominal non-tunai melebihi total tagihan (non-tunai tidak boleh ada kembalian).';
    else if (b.some((x) => !this.tunai(x.metode) && !x.noReferensi?.trim())) pesan = 'Isi nomor referensi untuk pembayaran non-tunai.';
    else if (uangTunai > 0 && sisaSetelahNonTunai === 0) pesan = 'Tagihan sudah lunas oleh non-tunai; hapus baris tunai.';
    const sisa = Math.max(0, sisaSetelahNonTunai - uangTunai);
    const kembalian = nonTunai <= total ? Math.max(0, uangTunai - Math.max(0, sisaSetelahNonTunai)) : 0;
    return { sisa, kembalian, pesan, valid: !pesan && sisa === 0 && total > 0 };
  });

  protected ubah(i: number, p: Partial<BarisBayar>) { this.baris.update((b) => b.map((x, j) => (j === i ? { ...x, ...p } : x))); }
  protected hapus(i: number) { this.baris.update((b) => b.filter((_, j) => j !== i)); }
  protected tambah() {
    // Baris baru non-tunai sebesar sisa (umumnya QRIS/debit untuk sisa tagihan).
    const sisa = this.hitung().sisa;
    this.baris.update((b) => [...b, { metode: 'QRIS', jumlah: sisa, noReferensi: '' }]);
  }
}
