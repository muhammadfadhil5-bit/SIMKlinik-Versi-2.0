import { Component, computed, effect, ElementRef, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Klinik } from '../../core/klinik';

interface Substitusi { id: number; namaAsal: string; namaBaru: string; hargaAsal: number; hargaBaru: number; jumlah: number; alasan: string; olehNama: string; waktu: string }
interface ObatResep {
  posisi: number; komponen: number | null; racikan: string | null; obatId: number; nama: string; jumlah: number; harga: number; stok: number; kebutuhanTotal: number;
  cukup: boolean; zatAktif: string | null; kekuatan: string | null; bentukSediaan: string | null; bisaDisubstitusi: boolean; substitusi: Substitusi | null;
}
interface Pengganti { obatId: number; nama: string; satuan: string; harga: number; stok: number; zatAktif: string; kekuatan: string; bentukSediaan: string }

// Resep di kasir sebelum dibayar (resep diteruskan ke farmasi setelah dibayar): stok tiap obat, dan bila kosong/kurang kasir bisa
// mengganti dengan obat SETARA (zat aktif, kekuatan, bentuk sediaan sama; daftar disaring server) dengan alasan, atau mengembalikan ke dokter.
@Component({
  selector: 'app-resep-kasir',
  imports: [FormsModule],
  template: `
    @if (daftar().length) {
      <h3 class="font-extrabold mt-4">Resep & stok obat</h3>
      <table class="table table-sm mt-1">
        <thead><tr><th>Obat</th><th class="text-right">Jumlah</th><th class="text-right">Stok</th><th></th></tr></thead>
        <tbody>
          @for (o of daftar(); track o.posisi + '-' + o.komponen) {
            <tr [class.bg-error/5]="!o.cukup">
              <td>
                @if (o.racikan) { <span class="text-xs text-base-content/60">{{ o.racikan }} · </span> }<b>{{ o.nama }}</b>
                <span class="block text-xs text-base-content/60">{{ o.zatAktif ?? '-' }} · {{ o.kekuatan ?? '?' }} · {{ o.bentukSediaan ?? '?' }}</span>
                @if (o.substitusi; as s) { <span class="block text-xs text-info">Pengganti dari {{ s.namaAsal }} · {{ s.alasan }} ({{ s.olehNama }})</span> }
              </td>
              <td class="text-right tabular-nums">{{ o.jumlah }}</td>
              <td class="text-right tabular-nums" [class.text-error]="!o.cukup" [class.font-bold]="!o.cukup">{{ o.stok }}@if (!o.cukup) { <span class="block text-xs">kurang</span> }</td>
              <td class="text-right">
                @if (!lihat() && (!o.cukup || pilihan()?.posisi === o.posisi && pilihan()?.komponen === o.komponen)) {
                  <button type="button" class="btn btn-xs btn-outline" (click)="bukaGanti(o)">Ganti obat</button>
                }
              </td>
            </tr>
            @if (pilihan(); as p) {
              @if (p.posisi === o.posisi && p.komponen === o.komponen) {
                <tr><td colspan="4" class="bg-base-200">
                  <p class="text-sm font-semibold">Pengganti setara untuk {{ o.nama }} <span class="font-normal text-xs text-base-content/70">(zat aktif, kekuatan, dan bentuk sediaan sama)</span></p>
                  @if (pengganti().length) {
                    <div class="grid gap-1 mt-1">
                      @for (g of pengganti(); track g.obatId) {
                        <label class="flex items-center gap-2 text-sm cursor-pointer">
                          <input type="radio" class="radio radio-xs" name="pengganti" [value]="g.obatId" [ngModel]="pilihObat()" (ngModelChange)="pilihObat.set(+$event)" [disabled]="g.stok < o.jumlah" />
                          {{ g.nama }} · {{ rp(g.harga) }}/{{ g.satuan }} · stok {{ g.stok }}@if (g.stok < o.jumlah) { <span class="text-error text-xs">(stok kurang)</span> }
                        </label>
                      }
                    </div>
                    <input class="input input-sm w-full mt-2" name="alasanGanti" maxlength="300" placeholder="Alasan penggantian (wajib), mis. stok merek asli habis" [ngModel]="alasan()" (ngModelChange)="alasan.set($event)" />
                    <div class="flex gap-2 mt-2">
                      <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || !pilihObat() || alasan().trim().length < 3" (click)="ganti(o)">Ganti obat</button>
                      <button type="button" class="btn btn-sm btn-ghost" (click)="pilihan.set(null)">Batal</button>
                    </div>
                  } @else {
                    <p class="text-sm text-warning mt-1">Tidak ada obat setara yang tersedia{{ o.bisaDisubstitusi ? '' : ' (zat aktif/kekuatan/bentuk obat ini belum lengkap di master)' }}.
                      Obat dengan zat aktif atau dosis berbeda harus diputuskan dokter.</p>
                    <button type="button" class="btn btn-sm btn-ghost mt-1" (click)="pilihan.set(null)">Tutup</button>
                  }
                </td></tr>
              }
            }
          }
        </tbody>
      </table>
      @if (adaKurang()) {
        <div class="alert alert-warning alert-soft text-sm mt-2 flex flex-wrap justify-between gap-2">
          <span>Ada obat yang stoknya kurang. Ganti dengan obat setara, atau kembalikan resep ke dokter. Pembayaran dibuka setelah stok cukup.</span>
          @if (!lihat()) { <button type="button" class="btn btn-sm" [disabled]="proses()" (click)="kembalikan()">Kembalikan ke dokter</button> }
        </div>
      }
      @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-2">{{ galat() }}</p> }
    }
  `,
})
export class ResepKasir {
  readonly kunjunganId = input.required<number>();
  readonly lihat = input(false);
  /** ID obat dari tombol pada baris invoice yang perlu langsung dibuka untuk substitusi. */
  readonly fokusObatId = input<number | null>(null);
  readonly fokusDitangani = output<void>();
  /** true bila semua stok cukup (resep siap diteruskan ke farmasi setelah dibayar). */
  readonly siap = output<boolean>();
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  private readonly elemen = inject(ElementRef<HTMLElement>);
  protected readonly rp = rupiah;
  protected readonly daftar = signal<ObatResep[]>([]);
  protected readonly pengganti = signal<Pengganti[]>([]);
  protected readonly pilihan = signal<{ posisi: number; komponen: number | null } | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly adaKurang = computed(() => this.daftar().some((o) => !o.cukup));
  // Signal (bukan objek biasa): halaman tanpa zone.js hanya menggambar ulang tombol bila signal berubah.
  protected readonly pilihObat = signal(0);
  protected readonly alasan = signal('');

  constructor() {
    effect(() => { const id = this.kunjunganId(); this.pilihan.set(null); this.muat(id); });
    effect(() => {
      const obatId = this.fokusObatId();
      const obat = obatId ? this.daftar().find((x) => x.obatId === obatId) : null;
      if (!obat || this.lihat()) return;
      this.fokusDitangani.emit();
      void this.bukaGanti(obat);
      // Tombol berasal dari dokumen invoice di atas komponen ini; bawa panel pilihan ke layar.
      setTimeout(() => this.elemen.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'center' }));
    });
  }

  private async muat(id: number) {
    try { const d = await this.api.get<ObatResep[]>(`/kasir/resep/${id}`); this.daftar.set(d); this.siap.emit(!d.some((o) => !o.cukup)); }
    catch { this.daftar.set([]); this.siap.emit(true); }
  }

  protected async bukaGanti(o: ObatResep) {
    this.galat.set(''); this.pilihObat.set(0); this.alasan.set(''); this.pengganti.set([]);
    this.pilihan.set({ posisi: o.posisi, komponen: o.komponen });
    try { this.pengganti.set(await this.api.get<Pengganti[]>(`/kasir/resep/pengganti?obatId=${o.obatId}&jumlah=${o.jumlah}`)); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Daftar pengganti gagal dimuat.'); }
  }

  protected async ganti(o: ObatResep) {
    if (this.alasan().trim().length < 3) return this.galat.set('Tulis alasan penggantian obat.');
    this.proses.set(true); this.galat.set('');
    try {
      const d = await this.api.post<ObatResep[]>(`/kasir/resep/${this.kunjunganId()}/ganti`,
        { posisi: o.posisi, komponen: o.komponen, obatIdBaru: this.pilihObat(), alasan: this.alasan() });
      this.daftar.set(d); this.siap.emit(!d.some((x) => !x.cukup)); this.pilihan.set(null);
      await this.klinik.muatKunjungan();   // rincian tagihan ikut harga obat pengganti
      this.klinik.beriTahu('Obat diganti. Harga tagihan mengikuti obat pengganti.');
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Penggantian gagal.'); }
    finally { this.proses.set(false); }
  }

  protected async kembalikan() {
    const catatan = prompt('Catatan untuk dokter (obat apa yang tidak tersedia):');
    if (!catatan?.trim()) return;
    this.proses.set(true); this.galat.set('');
    try {
      await this.api.post(`/kasir/resep/${this.kunjunganId()}/kembalikan`, { catatan });
      await this.klinik.muatKunjungan();
      this.klinik.beriTahu('Resep dikembalikan ke dokter.');
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Gagal mengembalikan resep.'); }
    finally { this.proses.set(false); }
  }
}
