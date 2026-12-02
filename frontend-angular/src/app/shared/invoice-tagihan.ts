import { Component, ElementRef, computed, input, output, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';

export interface InvoiceBaris {
  kunci: string; jenis: string; nama: string; keterangan: string | null; qty: number; harga: number;
  ditanggung: number; pasien: number; total: number; pribadi: boolean; bisaKePasien: boolean; bisaKembali: boolean; nonMedis: boolean; menunggu: boolean; kodeTarif: string | null;
}
export interface InvoiceTagihanData {
  klinik: { nama: string; alamat: string | null; telepon: string | null };
  noTagihan: string; konteks: 'RJ' | 'IGD' | 'RI'; refId: number; tanggal: string; noKunjungan: string; unit: string; dokter: string | null;
  pasien: { nama: string; noRm: string; tanggalLahir: string; alamat: string | null; telepon: string | null };
  penjamin: { nama: string; kategori: string; nomorKartu: string | null };
  grup: { nama: string; baris: InvoiceBaris[] }[];
  subtotal: number; diskon: number; promo: string | null; ditanggung: number; totalPasien: number;
  lunas: boolean; dibayarPada: string | null; metodeBayar: string | null;
  pembayaran: { metode: string; label: string; nominal: number; diterima: number; kembalian: number; noReferensi: string | null }[];
  kembalian: number; adaObatMenunggu: boolean; catatan: string | null;
}
export interface TarifNonMedis { kode: string; nama: string; harga: number }
/** Item non-medis di editor (belum tersimpan sampai Simpan Draft / Selesaikan Pembayaran). */
export interface TambahanLokal { kodeTarif: string; nama: string; harga: number; jumlah: number }

const rp = (n: number | null | undefined) => 'Rp ' + Math.round(Number(n || 0)).toLocaleString('id-ID');

/**
 * Dokumen invoice "TAGIHAN PASIEN" (A4), SATU komponen untuk editor kasir (mode edit) dan cetak/PDF (mode lihat),
 * supaya yang dilihat kasir = yang dicetak. Gaya sama dengan dokumen Purchase Order (warna klinik).
 * Mode edit: kasir hanya bisa memindah item (ke bayar pasien / kembali ke penjamin) dan mengatur item non-medis;
 * item dokter/lab/farmasi tidak bisa diubah di sini. Elemen kendali bertanda no-print tidak ikut tercetak.
 */
@Component({
  selector: 'app-invoice-tagihan',
  imports: [FormsModule],
  styles: [`
    :host { display: block; color: #111827; font-family: "Segoe UI", Roboto, Arial, sans-serif; }
    .kertas { position: relative; width: 210mm; min-height: 297mm; margin: 0 auto; background: #fff; padding: 13mm 14mm 16mm; box-sizing: border-box; overflow: hidden; }
    .garis-atas { height: 5px; background: #00524f; }
    .kepala { display: flex; justify-content: space-between; gap: 20px; margin: 14px 0 16px; }
    .klinik b { font-size: 16px; display: block; margin-bottom: 3px; }
    .lembut { color: #4b5563; font-size: 12px; line-height: 1.45; }
    .judul { font-size: 28px; font-weight: 800; color: #00524f; text-align: right; letter-spacing: .5px; margin-bottom: 6px; }
    .meta { border-collapse: collapse; margin-left: auto; font-size: 12px; }
    .meta td { padding: 1px 0 1px 14px; }
    .meta td:first-child { color: #4b5563; padding-left: 0; white-space: nowrap; }
    .meta td:last-child { text-align: right; }
    .pihak { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-bottom: 14px; }
    .judul-blok { font-size: 10.5px; font-weight: 700; color: #00524f; letter-spacing: .6px; text-transform: uppercase; margin-bottom: 3px; }
    .nama-pihak { font-weight: 700; font-size: 14px; }
    table.item { width: 100%; border-collapse: collapse; font-size: 11.5px; }
    table.item th { color: #00524f; text-align: left; padding: 6px 4px; border-top: 2px solid #00524f; border-bottom: 2px solid #00524f; white-space: nowrap; }
    table.item td { padding: 5px 4px; border-bottom: 1px solid #e5e7eb; vertical-align: top; position: relative; }
    table.item .angka { text-align: right; white-space: nowrap; }
    table.item tr.grup td { background: #f0fdfa; color: #00524f; font-weight: 700; font-size: 11px; letter-spacing: .3px; border-bottom: 1px solid #99d6d3; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    table.item small { display: block; color: #6b7280; font-size: 10px; }
    .tag { display: inline-block; font-size: 9.5px; padding: 0 5px; border-radius: 3px; background: #fef3c7; color: #92400e; margin-left: 4px; }
    .ringkasan { width: 320px; margin: 12px 0 0 auto; border-collapse: collapse; font-size: 12.5px; }
    .ringkasan td { padding: 4px 8px; }
    .ringkasan td:last-child { text-align: right; white-space: nowrap; }
    .ringkasan tr.total td { background: #00524f; color: #fff; font-weight: 700; font-size: 14px; padding: 8px; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    .bayar { width: 320px; margin: 10px 0 0 auto; font-size: 11.5px; }
    .bayar div { display: flex; justify-content: space-between; padding: 1px 8px; }
    .catatan { margin-top: 18px; font-size: 11px; color: #4b5563; }
    .watermark { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; pointer-events: none; z-index: 2;
      font-size: 120px; font-weight: 900; color: rgba(185, 28, 28, .13); transform: rotate(-35deg); letter-spacing: 6px; white-space: nowrap; }
    .kaki { position: absolute; left: 14mm; right: 14mm; bottom: 7mm; display: flex; justify-content: space-between; font-size: 10px; color: #4b5563; }
    .aksi { display: inline-block; margin-top: 2px; position: relative; z-index: 3; }
    .aksi button, .tambah button { border: 1px solid #38b2ad; background: #f0fdfa; color: #00524f; border-radius: 4px; font-size: 10.5px; padding: 1px 6px; cursor: pointer; white-space: nowrap; }
    .isi { font: inherit; background: #f0fdfa; border: 0; border-bottom: 1px dashed #38b2ad; padding: 0 3px; width: 46px; text-align: right; position: relative; z-index: 3; }
    .tambah { display: flex; gap: 6px; align-items: center; margin-top: 6px; font-size: 11.5px; position: relative; z-index: 3; }
    .tambah select { font: inherit; border: 1px solid #99d6d3; border-radius: 4px; padding: 1px 4px; }
    @media print {
      .no-print { display: none !important; }
      .isi { background: transparent; border: 0; }
      .garis-atas, .watermark { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    }
  `],
  template: `
    @if (data(); as d) {
      <div class="kertas" #kertas>
        @if (!d.lunas) { <div class="watermark" aria-hidden="true">BELUM LUNAS</div> }
        <div class="garis-atas"></div>
        <div class="kepala">
          <div class="klinik">
            <b>{{ d.klinik.nama }}</b>
            @if (d.klinik.alamat) { <div class="lembut">{{ d.klinik.alamat }}</div> }
            @if (d.klinik.telepon) { <div class="lembut">Telp. {{ d.klinik.telepon }}</div> }
          </div>
          <div>
            <div class="judul">TAGIHAN PASIEN</div>
            <table class="meta">
              <tr><td>No. tagihan</td><td><b>{{ d.noTagihan }}</b></td></tr>
              <tr><td>Tanggal</td><td>{{ tgl(d.tanggal) }}</td></tr>
              <tr><td>No. kunjungan</td><td>{{ d.noKunjungan }}</td></tr>
              <tr><td>Poli / unit</td><td>{{ d.unit }}</td></tr>
              <tr><td>Dokter</td><td>{{ d.dokter || '-' }}</td></tr>
            </table>
          </div>
        </div>

        <div class="pihak">
          <div>
            <div class="judul-blok">Pasien</div>
            <div class="nama-pihak">{{ d.pasien.nama }}</div>
            <div class="lembut">No. RM {{ d.pasien.noRm }} · lahir {{ tgl(d.pasien.tanggalLahir) }}</div>
            @if (d.pasien.alamat) { <div class="lembut">{{ d.pasien.alamat }}</div> }
            @if (d.pasien.telepon) { <div class="lembut">Telp. {{ d.pasien.telepon }}</div> }
          </div>
          <div>
            <div class="judul-blok">Penjamin</div>
            <div class="nama-pihak">{{ d.penjamin.nama }}</div>
            @if (d.penjamin.nomorKartu) { <div class="lembut">No. kartu/polis {{ d.penjamin.nomorKartu }}</div> }
            @if (d.penjamin.kategori !== d.penjamin.nama) { <div class="lembut">{{ d.penjamin.kategori }}</div> }
          </div>
        </div>

        <table class="item">
          <thead><tr><th>Item</th><th class="angka">Qty</th><th class="angka">Harga</th><th class="angka">Ditanggung penjamin</th><th class="angka">Bayar pasien</th><th class="angka">Total</th></tr></thead>
          <tbody>
            @for (g of grupTampil(); track g.nama) {
              <tr class="grup"><td colspan="6">{{ g.nama }}</td></tr>
              @for (b of g.baris; track b.kunci) {
                <tr>
                  <td>{{ b.nama }}@if (b.pribadi) { <span class="tag">dibayar pasien</span> }@if (b.menunggu) { <span class="tag">menunggu farmasi</span> }
                    @if (b.keterangan) { <small>{{ b.keterangan }}</small> }
                    @if (edit() && !nonaktif()) {
                      @if (d.konteks === 'RJ' && b.kunci.startsWith('OBAT:')) { <span class="aksi no-print"><button type="button" (click)="gantiObat.emit(b)">Ganti obat</button></span> }
                      @if (b.bisaKePasien) { <span class="aksi no-print"><button type="button" (click)="pindah.emit({ baris: b, kePasien: true })">Pindah ke bayar pasien</button></span> }
                      @if (b.bisaKembali) { <span class="aksi no-print"><button type="button" (click)="pindah.emit({ baris: b, kePasien: false })">Kembalikan ke penjamin</button></span> }
                    }</td>
                  <td class="angka">{{ qty(b.qty) }}</td>
                  <td class="angka">{{ rp(b.harga) }}</td>
                  <td class="angka">{{ b.ditanggung ? rp(b.ditanggung) : '-' }}</td>
                  <td class="angka">{{ b.pasien ? rp(b.pasien) : '-' }}</td>
                  <td class="angka">{{ rp(b.total) }}</td>
                </tr>
              }
            }
            @if (edit()) {
              @if (tambahan().length) { <tr class="grup"><td colspan="6">Administrasi (non-medis)</td></tr> }
              @for (t of tambahan(); track t.kodeTarif; let i = $index) {
                <tr>
                  <td>{{ t.nama }}<small>non-medis</small>
                    @if (!nonaktif()) { <span class="aksi no-print"><button type="button" (click)="hapus(i)" [attr.aria-label]="'Hapus ' + t.nama">Hapus</button></span> }</td>
                  <td class="angka"><input class="isi" type="number" min="1" max="100" [name]="'jml' + i" [ngModel]="t.jumlah" [disabled]="nonaktif()"
                    (ngModelChange)="ubahJumlah(i, $event)" [attr.aria-label]="'Jumlah ' + t.nama" /></td>
                  <td class="angka">{{ rp(t.harga) }}</td>
                  <td class="angka">-</td>
                  <td class="angka">{{ rp(t.harga * t.jumlah) }}</td>
                  <td class="angka">{{ rp(t.harga * t.jumlah) }}</td>
                </tr>
              }
            }
          </tbody>
        </table>
        @if (edit() && !nonaktif() && tarif().length) {
          <div class="tambah no-print">
            <select #pilih aria-label="Tambah item non-medis">
              @for (t of tarifTersedia(); track t.kode) { <option [value]="t.kode">{{ t.nama }} · {{ rp(t.harga) }}</option> }
            </select>
            <button type="button" [disabled]="!tarifTersedia().length" (click)="tambah(pilih.value)">+ Tambah item non-medis</button>
          </div>
        }

        <table class="ringkasan">
          <tr><td>Subtotal</td><td>{{ rp(ringkas().subtotal) }}</td></tr>
          @if (d.diskon > 0) { <tr><td>Diskon promo{{ d.promo ? ' (' + d.promo + ')' : '' }}</td><td>- {{ rp(d.diskon) }}</td></tr> }
          <tr><td>Ditanggung penjamin</td><td>- {{ rp(d.ditanggung) }}</td></tr>
          <tr class="total"><td>Total bayar pasien</td><td>{{ rp(ringkas().totalPasien) }}</td></tr>
        </table>
        @if (d.lunas && d.pembayaran.length) {
          <div class="bayar">
            @for (p of d.pembayaran; track $index) { <div><span>{{ p.label }}@if (p.noReferensi) { · ref {{ p.noReferensi }} }</span><span>{{ rp(p.metode === 'TUNAI' ? p.diterima : p.nominal) }}</span></div> }
            @if (d.kembalian) { <div><span>Kembalian</span><span>{{ rp(d.kembalian) }}</span></div> }
          </div>
        }
        <div class="catatan">
          @if (d.lunas) { Lunas{{ d.dibayarPada ? ' pada ' + tglJam(d.dibayarPada) : '' }}{{ d.metodeBayar ? ' · ' + d.metodeBayar : '' }}. }
          @else { Belum lunas. Tagihan dihitung ulang sistem saat pembayaran. }
          Bagian "ditanggung penjamin" ditagihkan klinik ke penjamin.
        </div>
        <div class="kaki"><span>{{ d.noTagihan }}{{ d.lunas ? '' : ' · BELUM LUNAS' }}</span><span>{{ d.klinik.nama }}</span></div>
      </div>
    }
  `,
})
export class InvoiceTagihan {
  readonly data = input<InvoiceTagihanData | null>(null);
  /** Mode edit (layar kasir); false = cetak/PDF. */
  readonly edit = input(false);
  readonly nonaktif = input(false);
  /** Item non-medis di editor (menggantikan baris non-medis tersimpan saat mode edit). */
  readonly tambahan = input<TambahanLokal[]>([]);
  readonly tarif = input<TarifNonMedis[]>([]);
  readonly pindah = output<{ baris: InvoiceBaris; kePasien: boolean }>();
  /** Membuka daftar obat setara untuk baris resep ini (mode Kasir). */
  readonly gantiObat = output<InvoiceBaris>();
  readonly tambahanBerubah = output<TambahanLokal[]>();

  private readonly kertas = viewChild<ElementRef<HTMLElement>>('kertas');
  protected readonly rp = rp;

  /** Mode edit: baris non-medis tersimpan diganti daftar lokal (yang sedang diedit). */
  protected readonly grupTampil = computed(() => {
    const d = this.data();
    if (!d) return [];
    return this.edit() ? d.grup.map((g) => ({ ...g, baris: g.baris.filter((b) => !b.nonMedis) })).filter((g) => g.baris.length) : d.grup;
  });

  /** Subtotal & total bayar pasien realtime (mode edit memperhitungkan item non-medis lokal). Server menghitung ulang saat menyimpan. */
  protected readonly ringkas = computed(() => {
    const d = this.data();
    if (!d) return { subtotal: 0, totalPasien: 0 };
    if (!this.edit()) return { subtotal: d.subtotal, totalPasien: d.totalPasien };
    const tersimpan = d.grup.flatMap((g) => g.baris).filter((b) => b.nonMedis).reduce((a, b) => a + b.total, 0);
    const lokal = this.tambahan().reduce((a, t) => a + t.harga * t.jumlah, 0);
    return { subtotal: d.subtotal - tersimpan + lokal, totalPasien: d.totalPasien - tersimpan + lokal };
  });

  protected readonly tarifTersedia = computed(() => this.tarif().filter((t) => !this.tambahan().some((x) => x.kodeTarif === t.kode)));

  /** Elemen kertas A4 (untuk PDF). */
  elemen(): HTMLElement | null { return this.kertas()?.nativeElement ?? null; }

  protected tambah(kode: string) {
    const t = this.tarif().find((x) => x.kode === kode);
    if (!t) return;
    this.tambahanBerubah.emit([...this.tambahan(), { kodeTarif: t.kode, nama: t.nama, harga: t.harga, jumlah: 1 }]);
  }
  protected hapus(i: number) { this.tambahanBerubah.emit(this.tambahan().filter((_, j) => j !== i)); }
  protected ubahJumlah(i: number, v: unknown) {
    const n = Math.min(100, Math.max(1, Math.round(Number(v) || 1)));
    this.tambahanBerubah.emit(this.tambahan().map((t, j) => (j === i ? { ...t, jumlah: n } : t)));
  }

  protected qty(n: number) { return Number(n).toLocaleString('id-ID', { maximumFractionDigits: 2 }); }
  protected tgl(iso: string | null) {
    if (!iso) return '-';
    const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
    return y && m && d ? new Date(y, m - 1, d).toLocaleDateString('id-ID', { day: '2-digit', month: 'long', year: 'numeric' }) : iso;
  }
  protected tglJam(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }); }
}
