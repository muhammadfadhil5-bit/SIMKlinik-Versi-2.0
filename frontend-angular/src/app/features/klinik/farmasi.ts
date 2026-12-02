import { Component, DestroyRef, computed, inject, input, signal } from '@angular/core';
import { Api, ApiError } from '../../core/api';
import { rupiah } from '../../core/format';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { Kunjungan, punyaAlergi } from '../../core/model';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';
import { ResepLayanan } from '../../shared/resep-layanan';

@Component({
  selector: 'app-form-resep',
  imports: [InfoPasien],
  template: `
    <div>
      <app-info-pasien [k]="k()" />
      <fieldset class="contents" [disabled]="lihat()" [class.mode-lihat]="lihat()">
      @if (punyaAlergi(k().alergi)) {
        <p role="alert" class="alert alert-error alert-soft mb-4 text-sm"><b>Alergi:</b> {{ k().alergi }}. Periksa resep sebelum menyerahkan obat.</p>
      }
      <ul class="divide-y divide-base-300 border border-base-300 rounded-lg">
        @for (r of k().resep; track r.obatId) {
          <li class="px-4 py-3 flex justify-between gap-3">
            <span>
              @if (r.racikan) {
                <span class="font-bold block">Racikan {{ r.racikan.bentuk }}</span>
                <ul class="text-sm list-disc ml-5">@for (c of r.racikan.komponen; track c.obatId) { <li>{{ c.nama }} · {{ c.jumlah }} {{ satuan(c.obatId) }}</li> }</ul>
              } @else {
                <span class="font-bold block">{{ r.nama }}</span>
              }
              <span class="text-sm text-base-content/70">{{ r.aturan }}</span>
              @if (r.peringatanAlergi) { <span class="block text-xs text-error font-semibold">⚠ {{ r.peringatanAlergi }}</span> }
            </span>
            <span class="font-extrabold tabular-nums whitespace-nowrap">{{ r.jumlah }} {{ r.racikan ? r.racikan.bentuk : satuan(r.obatId) }}</span>
          </li>
        }
      </ul>
      @if (kurang(); as o) { <p role="alert" class="text-sm text-error font-semibold mt-3">Stok {{ o.nama }} tidak mencukupi.</p> }
      <label class="flex items-start gap-2.5 text-sm mt-4 cursor-pointer">
        <input type="checkbox" class="checkbox checkbox-sm checkbox-primary mt-0.5" [checked]="cek()" (change)="cek.set($any($event.target).checked)" />
        Resep sudah diverifikasi dan identitas pasien sudah dicocokkan.
      </label>
      <button type="button" class="btn btn-primary mt-4" [disabled]="!cek() || !!kurang()" (click)="serahkan()">Serahkan obat</button>
      </fieldset>
    </div>
  `,
})
export class FormResep {
  /** Kepala klinik membuka halaman ini hanya untuk memantau: isian dan tombol dinonaktifkan. */
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Farmasi'));
  private readonly auth = inject(Auth);
  readonly k = input.required<Kunjungan>();
  protected readonly punyaAlergi = punyaAlergi;
  private readonly klinik = inject(Klinik);
  protected readonly cek = signal(false);

  /** Obat pertama yang stoknya tidak cukup, jika ada. Racikan dipecah per obat penyusun, obat yang sama dijumlahkan. */
  protected readonly kurang = computed(() => {
    const butuh = new Map<number, { nama: string; jumlah: number }>();
    for (const r of this.k().resep) {
      for (const c of r.racikan ? r.racikan.komponen : [{ obatId: r.obatId, nama: r.nama, jumlah: r.jumlah }]) {
        const ada = butuh.get(c.obatId);
        butuh.set(c.obatId, { nama: c.nama, jumlah: (ada?.jumlah ?? 0) + c.jumlah });
      }
    }
    return [...butuh].map(([id, b]) => ({ id, ...b }))
      .find((b) => (this.klinik.obat().find((o) => o.id === b.id)?.stok ?? 0) < b.jumlah) ?? null;
  });

  protected satuan(obatId: number) {
    return this.klinik.obat().find((o) => o.id === obatId)?.satuan;
  }

  protected async serahkan() {
    const k = this.k();
    // Stok dikurangi di server dalam satu transaksi, lalu kunjungan selesai.
    await this.klinik.serahkanObat(k.id, k.tiket);
  }
}

// Permintaan obat dari dokter IGD dan rawat inap. Diserahkan langsung (tidak menunggu kasir): biayanya
// masuk tagihan IGD / rawat inap dan dibayar saat pasien pulang.
@Component({
  selector: 'app-permintaan-layanan',
  template: `
    <section class="bg-base-100 border border-base-300 rounded-box mt-4 overflow-hidden">
      <h2 class="font-extrabold px-5 pt-5 pb-1">Permintaan obat IGD dan rawat inap
        @if (daftar().length) { <span class="badge badge-sm badge-warning align-middle">{{ daftar().length }}</span> }</h2>
      <p class="text-sm text-base-content/70 px-5 pb-3">Diserahkan langsung ke perawat ruangan. Biaya obat masuk tagihan IGD / rawat inap.</p>
      @if (daftar().length) {
        <fieldset class="contents" [disabled]="lihat()" [class.mode-lihat]="lihat()">
        <ul class="divide-y divide-base-300 border-t border-base-300">
          @for (r of daftar(); track r.id) {
            <li class="px-5 py-3 flex flex-wrap items-center gap-3">
              <span class="badge badge-sm" [class]="r.konteks === 'IGD' ? 'badge-error' : 'badge-info'">{{ r.konteks === 'IGD' ? 'IGD' : 'Rawat inap' }} {{ r.nomor }}</span>
              <span class="min-w-0 flex-1 text-sm">
                <b>{{ r.namaObat }}</b> · {{ r.jumlah }} {{ satuan(r.obatId) }} · {{ r.aturan }}
                <span class="block text-xs text-base-content/70">{{ r.namaPasien }} ({{ r.rm }}) · diminta {{ r.dimintaOleh }} {{ jam(r.dimintaPada) }}</span>
                @if (punyaAlergi(r.alergi)) { <span class="block text-xs text-error font-semibold">Alergi pasien: {{ r.alergi }}</span> }
                @if (r.peringatanAlergi) { <span class="block text-xs text-error font-semibold">⚠ {{ r.peringatanAlergi }}</span> }
                @if (stok(r.obatId) < r.jumlah) { <span class="block text-xs text-error font-semibold">Stok tidak cukup (sisa {{ stok(r.obatId) }}).</span> }
              </span>
              <span class="flex gap-1.5">
                <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() === r.id || stok(r.obatId) < r.jumlah" (click)="serahkan(r)">Serahkan</button>
                <button type="button" class="btn btn-sm btn-ghost text-error" [disabled]="proses() === r.id" (click)="tolak(r)">Tolak</button>
              </span>
            </li>
          }
        </ul>
        </fieldset>
      } @else {
        <p class="text-sm text-base-content/60 px-5 pb-5">Tidak ada permintaan obat.</p>
      }
      @if (galat()) { <p role="alert" class="text-error text-sm font-semibold px-5 pb-4">{{ galat() }}</p> }
    </section>
  `,
})
export class PermintaanLayanan {
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Farmasi'));
  private readonly auth = inject(Auth);
  private readonly api = inject(Api);
  private readonly klinik = inject(Klinik);
  protected readonly punyaAlergi = punyaAlergi;
  protected readonly daftar = signal<ResepLayanan[]>([]);
  protected readonly proses = signal<number | null>(null);
  protected readonly galat = signal('');

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 5000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  private async muat() {
    try { this.daftar.set(await this.api.get<ResepLayanan[]>('/resep-layanan/antrean')); } catch { /* dicoba lagi */ }
  }

  protected stok(obatId: number) { return this.klinik.obat().find((o) => o.id === obatId)?.stok ?? 0; }
  protected satuan(obatId: number) { return this.klinik.obat().find((o) => o.id === obatId)?.satuan ?? ''; }
  protected jam(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }

  protected serahkan(r: ResepLayanan) {
    return this.jalankan(r, () => this.api.post(`/resep-layanan/${r.id}/serahkan`, {}), `${r.namaObat} untuk ${r.namaPasien} diserahkan.`);
  }

  protected tolak(r: ResepLayanan) {
    const alasan = prompt(`Alasan menolak ${r.namaObat}? (mis. stok habis, perlu konfirmasi dokter)`);
    if (alasan === null) return;
    return this.jalankan(r, () => this.api.post(`/resep-layanan/${r.id}/batal`, { alasan: alasan || 'Ditolak farmasi' }), `Permintaan ${r.namaObat} ditolak.`);
  }

  private async jalankan(r: ResepLayanan, aksi: () => Promise<unknown>, pesan: string) {
    this.proses.set(r.id);
    this.galat.set('');
    try { await aksi(); this.klinik.beriTahu(pesan); await this.muat(); }
    catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(null); }
  }
}

@Component({
  selector: 'app-farmasi',
  imports: [PageHeader, DaftarPasien, Kosong, FormResep, PermintaanLayanan],
  template: `
    <app-page-header judul="Farmasi" sub="Resep muncul setelah pembayaran selesai." />
    <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
      <app-daftar-pasien judul="Resep masuk" [daftar]="daftar()" [pilihId]="terpilih()[0]?.id" (pilih)="pilih.set($event)" kosong="Selesaikan pembayaran di kasir terlebih dahulu." />
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @for (k of terpilih(); track k.id) { <app-form-resep [k]="k" /> } @empty { <app-kosong judul="Tidak ada resep masuk" /> }
      </section>
    </div>
    <app-permintaan-layanan />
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
