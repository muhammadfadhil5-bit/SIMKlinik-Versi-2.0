import { Component, effect, inject, input, output, signal } from '@angular/core';
import { Api, ApiError } from '../core/api';
import { Klinik } from '../core/klinik';

export interface BarisTagihan {
  jenis: string; nama: string; keterangan: string | null; jumlah: number; harga: number; subtotal: number; waktu: string | null; menunggu: boolean;
  kunci: string; penjamin: string; kategori: string; pribadi: boolean;
}
export interface KelompokPenjamin { penjamin: string; kategori: string; total: number; ditanggung: boolean }
export interface RincianTagihan {
  baris: BarisTagihan[]; kamar: number; visite: number; jasaIgd: number; obat: number; bhp: number; tindakan: number; lab: number; total: number;
  hariRawat: number; adaObatMenunggu: boolean; kelompok: KelompokPenjamin[] | null; totalPasien: number; totalPenjamin: number;
}

const JUDUL: Record<string, string | undefined> = {
  KAMAR: 'Kamar', VISITE: 'Visite', JASA_IGD: 'Jasa IGD', OBAT: 'Obat', BHP: 'BHP', TINDAKAN: 'Tindakan', LAB: 'Lab', KONSULTASI: 'Konsultasi',
};

// Rincian tagihan satu episode (rawat jalan, IGD, rawat inap), DIKELOMPOKKAN PER PENJAMIN, plus total yang dibayar pasien sendiri.
// Dihitung server dari harga snapshot. Kasir bisa memindahkan item yang tidak ditanggung penjamin ke tagihan pribadi pasien (alasan wajib).
@Component({
  selector: 'app-tagihan-layanan',
  template: `
    @if (data(); as t) {
      <div class="rounded-box bg-base-200 p-3 text-sm">
        <div class="flex justify-between items-center">
          <p class="font-bold">{{ judul() }}</p>
          <button type="button" class="btn btn-ghost btn-xs" (click)="buka.set(!buka())">{{ buka() ? 'Ringkas' : 'Rincian' }}</button>
        </div>
        @for (g of t.kelompok ?? []; track g.penjamin) {
          <div class="mt-2 rounded border border-base-300 bg-base-100 px-2 py-1">
            <div class="flex justify-between font-semibold">
              <span>{{ g.penjamin }} <span class="badge badge-xs" [class.badge-info]="g.ditanggung" [class.badge-warning]="!g.ditanggung">{{ g.ditanggung ? 'ditagih ke penjamin' : 'dibayar pasien' }}</span></span>
              <span class="tabular-nums">{{ rp(g.total) }}</span>
            </div>
            @if (buka()) {
              <ul class="text-xs text-base-content/75 mt-1">
                @for (b of barisKelompok(t, g.penjamin); track b.kunci + $index) {
                  <li class="flex justify-between gap-2 py-0.5">
                    <span><span class="text-base-content/50">{{ judulJenis[b.jenis] ?? b.jenis }}</span> {{ b.nama }}@if (b.jumlah !== 1) { × {{ b.jumlah }} }@if (b.keterangan) { · {{ b.keterangan }} }</span>
                    <span class="flex items-center gap-1 shrink-0">
                      <span class="tabular-nums" [class.italic]="b.menunggu">{{ b.menunggu ? 'belum dihitung' : rp(b.subtotal) }}</span>
                      @if (bolehPindah() && b.kunci && !b.menunggu) {
                        @if (b.pribadi) { <button type="button" class="btn btn-ghost btn-xs" [disabled]="proses()" (click)="pindah(b, false)">→ penjamin</button> }
                        @else if (g.ditanggung) { <button type="button" class="btn btn-ghost btn-xs" [disabled]="proses()" (click)="pindah(b, true)">→ pribadi</button> }
                      }
                    </span>
                  </li>
                }
              </ul>
            }
          </div>
        }
        <div class="flex justify-between border-t border-base-300 mt-2 pt-1"><span>Total layanan</span><span class="tabular-nums">{{ rp(t.total) }}</span></div>
        <div class="flex justify-between text-base-content/70"><span>Ditagih ke penjamin</span><span class="tabular-nums">{{ rp(t.totalPenjamin) }}</span></div>
        <div class="flex justify-between font-extrabold"><span>Dibayar pasien sendiri</span><span class="tabular-nums">{{ rp(t.totalPasien) }}</span></div>
        @if (t.adaObatMenunggu) { <p class="text-xs text-warning mt-1">Ada obat yang belum diserahkan farmasi (belum dihitung; harus diserahkan/dibatalkan sebelum pulang/bayar).</p> }
        @if (galat()) { <p role="alert" class="text-error text-xs font-semibold mt-1">{{ galat() }}</p> }
      </div>
    }
  `,
})
export class TagihanLayanan {
  /** RJ (kunjungan poli), IGD, atau RI. */
  readonly konteks = input.required<'RJ' | 'IGD' | 'RI'>();
  readonly refId = input.required<number>();
  readonly judul = input('Tagihan berjalan');
  /** Ubah nilai ini untuk memuat ulang (mis. setelah tindakan/resep berubah). */
  readonly versi = input(0);
  /** Kasir boleh memindahkan item ke tagihan pribadi / kembali ke penjamin (sebelum dibayar). */
  readonly bolehPindah = input(false);
  readonly berubah = output<RincianTagihan>();
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly data = signal<RincianTagihan | null>(null);
  protected readonly buka = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly judulJenis = JUDUL;

  constructor() {
    effect(() => { this.versi(); const k = this.konteks(), id = this.refId(); this.muat(k, id); });
  }

  private async muat(k: string, id: number) {
    try { const d = await this.api.get<RincianTagihan>(`/penjamin/tagihan/${k}/${id}`); this.data.set(d); this.berubah.emit(d); } catch { /* biarkan */ }
  }

  protected barisKelompok(t: RincianTagihan, penjamin: string) { return t.baris.filter((b) => b.penjamin === penjamin); }

  protected async pindah(b: BarisTagihan, kePribadi: boolean) {
    const alasan = prompt(kePribadi ? `Alasan ${b.nama} tidak ditanggung penjamin (dipindah ke tagihan pribadi pasien):` : `Alasan ${b.nama} dikembalikan ke penjamin:`);
    if (!alasan?.trim()) return;
    this.proses.set(true); this.galat.set('');
    try {
      const d = await this.api.post<RincianTagihan>(`/penjamin/tagihan/${this.konteks()}/${this.refId()}/${kePribadi ? 'pribadi' : 'penjamin'}`, { kunci: b.kunci, alasan });
      this.data.set(d); this.berubah.emit(d);
      this.klinik.beriTahu(kePribadi ? `${b.nama} dipindah ke tagihan pribadi.` : `${b.nama} dikembalikan ke penjamin.`);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Gagal memindahkan item.'); }
    finally { this.proses.set(false); }
  }

  protected rp(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
}
