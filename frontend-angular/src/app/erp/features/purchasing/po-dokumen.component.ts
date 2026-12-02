import { Component, ElementRef, computed, input, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DokumenPo, FormPo, ReferensiPo, dokumenDariForm, kontak, persen, rp, tglPanjang } from './po-dokumen';

/**
 * Dokumen Purchase Order A4: SATU komponen untuk editor (mode edit) dan halaman cetak/PDF (mode lihat),
 * supaya yang dilihat saat membuat = yang dicetak.
 * - Mode lihat: [dokumen] dari server.
 * - Mode edit: [form] + [ref]; isian bisa diedit langsung di dokumen, angka dihitung realtime.
 */
@Component({
  selector: 'app-po-dokumen',
  imports: [FormsModule],
  styles: [`
    :host { display: block; color: #111827; font-family: "Segoe UI", Roboto, Arial, sans-serif; }
    .kertas { position: relative; width: 210mm; min-height: 297mm; margin: 0 auto; background: #fff; padding: 13mm 14mm 16mm; box-sizing: border-box; overflow: hidden; }
    .garis-atas { height: 5px; background: #00524f; }
    .kepala { display: flex; justify-content: space-between; gap: 20px; margin: 14px 0 18px; }
    .perusahaan b { font-size: 16px; display: block; margin-bottom: 3px; }
    .lembut { color: #4b5563; font-size: 12px; line-height: 1.45; }
    .judul { font-size: 28px; font-weight: 800; color: #00524f; text-align: right; letter-spacing: .5px; margin-bottom: 6px; }
    .meta { border-collapse: collapse; margin-left: auto; font-size: 12px; }
    .meta td { padding: 1px 0 1px 14px; height: 20px; }
    .meta td:first-child { color: #4b5563; padding-left: 0; white-space: nowrap; }
    .meta td:last-child { text-align: right; }
    .pihak { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-bottom: 16px; }
    .judul-blok { font-size: 10.5px; font-weight: 700; color: #00524f; letter-spacing: .6px; text-transform: uppercase; margin-bottom: 3px; }
    .nama-pihak { font-weight: 700; font-size: 14px; }
    table.item { width: 100%; border-collapse: collapse; font-size: 12.5px; }
    table.item th { color: #00524f; text-align: left; padding: 7px 5px; border-top: 2px solid #00524f; border-bottom: 2px solid #00524f; }
    table.item td { padding: 7px 5px; border-bottom: 1px solid #d1d5db; vertical-align: top; position: relative; }
    table.item .angka { text-align: right; white-space: nowrap; }
    table.item small { display: block; color: #4b5563; font-size: 10.5px; }
    .ringkasan { width: 300px; margin: 12px 0 0 auto; border-collapse: collapse; font-size: 12.5px; }
    .ringkasan td { padding: 4px 8px; }
    .ringkasan td:last-child { text-align: right; white-space: nowrap; }
    .ringkasan tr.total td { background: #00524f; color: #fff; font-weight: 700; font-size: 14px; padding: 8px; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    .ttd { display: grid; grid-template-columns: 1fr 1fr; gap: 50px; margin-top: 40px; break-inside: avoid; }
    .ttd .ruang { height: 52px; border-bottom: 1px solid #9ca3af; width: 250px; }
    .ttd b { display: block; margin-top: 4px; }
    .watermark { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; pointer-events: none; z-index: 2;
      font-size: 170px; font-weight: 900; color: rgba(156, 163, 175, .25); transform: rotate(-35deg); letter-spacing: 8px; }
    .kaki { position: absolute; left: 14mm; right: 14mm; bottom: 7mm; display: flex; justify-content: space-between; font-size: 10px; color: #4b5563; }
    /* Isian di tempat (mode edit): tampak seperti teks dokumen dengan garis putus-putus. */
    .isi { font: inherit; color: inherit; background: #f0fdfa; border: 0; border-bottom: 1px dashed #38b2ad; padding: 1px 3px; border-radius: 2px; position: relative; z-index: 3; }
    .isi:focus { outline: 2px solid #38b2ad; background: #fff; }
    select.isi { padding-right: 2px; }
    .meta .isi { text-align: right; width: 150px; }
    .pihak select.isi { font-weight: 700; font-size: 14px; max-width: 100%; }
    table.item .isi.angka-isi { width: 80px; text-align: right; }
    table.item .isi.cari { width: 100%; font-weight: 700; box-sizing: border-box; }
    .ringkasan .isi { width: 110px; text-align: right; }
    .ringkasan .isi.ppn { width: 46px; }
    .hapus { position: absolute; right: -24px; top: 6px; border: 0; background: transparent; color: #b91c1c; cursor: pointer; font-size: 14px; z-index: 3; }
    .tambah { margin-top: 6px; border: 1px dashed #38b2ad; background: #f0fdfa; color: #00524f; border-radius: 4px; padding: 3px 10px; font-size: 12px; cursor: pointer; position: relative; z-index: 3; }
    .pesan { color: #b91c1c; font-size: 11.5px; margin-top: 4px; position: relative; z-index: 3; }
    .redup { color: #9ca3af; }
    @media print {
      .no-print { display: none !important; }
      .isi { background: transparent; border: 0; }
      .garis-atas, .watermark { -webkit-print-color-adjust: exact; print-color-adjust: exact; }
    }
  `],
  template: `
    @if (d(); as d) {
      @let f = form();
      @let r = ref();
      <div class="kertas" #kertas>
        @if (d.draft) { <div class="watermark" aria-hidden="true">DRAFT</div> }
        <div class="garis-atas"></div>
        <div class="kepala">
          <div class="perusahaan">
            <b>{{ d.perusahaan.nama }}</b>
            @for (k of kontak(d.perusahaan.alamat, d.perusahaan.telepon && 'Telp. ' + d.perusahaan.telepon, d.perusahaan.email, d.perusahaan.website, d.perusahaan.npwp && 'NPWP ' + d.perusahaan.npwp); track $index) {
              <div class="lembut">{{ k }}</div>
            }
          </div>
          <div>
            <div class="judul">PURCHASE ORDER</div>
            <table class="meta">
              <tr><td>No. PO</td><td><b>{{ d.po.nomor }}</b></td></tr>
              <tr><td>Tanggal PO</td><td>
                @if (f) { <input class="isi" type="date" name="tglPo" [(ngModel)]="f.orderDate" (ngModelChange)="ubah()" aria-label="Tanggal PO" /> } @else { {{ tgl(d.po.tanggal) }} }
              </td></tr>
              <tr><td>No. PR asal</td><td>
                @if (f && r) {
                  <select class="isi" name="prPo" [(ngModel)]="f.prId" (ngModelChange)="pilihPr($event)" aria-label="No. PR asal">
                    <option value="">-</option>
                    @if (f.prId && !adaPr(f.prId)) { <option [value]="f.prId">{{ f.prId }}</option> }
                    @for (p of r.prs; track p.id) { <option [value]="p.id">{{ p.id }} · {{ p.itemName }}</option> }
                  </select>
                } @else { {{ d.po.noPr || '-' }} }
              </td></tr>
              <tr><td>Metode pengiriman</td><td>
                @if (f) {
                  <input class="isi" name="kirimPo" list="metode-kirim-po" maxlength="100" placeholder="-" [(ngModel)]="f.shippingMethod" (ngModelChange)="ubah()" aria-label="Metode pengiriman" />
                  <datalist id="metode-kirim-po"><option value="Diantar supplier"></option><option value="Ekspedisi"></option><option value="Diambil sendiri"></option></datalist>
                } @else { {{ d.po.metodePengiriman || '-' }} }
              </td></tr>
              <tr><td>Syarat pembayaran</td><td>
                @if (f) { <input class="isi" name="topPo" maxlength="50" placeholder="-" [(ngModel)]="f.paymentTerms" (ngModelChange)="ubah()" aria-label="Syarat pembayaran" /> }
                @else { {{ d.po.syaratPembayaran || '-' }} }
              </td></tr>
            </table>
          </div>
        </div>

        <div class="pihak">
          <div>
            <div class="judul-blok">Vendor</div>
            @if (f && r) {
              <select class="isi" name="supPo" [(ngModel)]="f.supplierId" (ngModelChange)="pilihSupplier($event)" aria-label="Supplier / PBF">
                <option value="" disabled>Pilih supplier / PBF</option>
                @for (s of r.suppliers; track s.id) { <option [value]="s.id">{{ s.nama }}</option> }
              </select>
            } @else { <div class="nama-pihak">{{ d.vendor.nama }}</div> }
            @for (k of kontak(d.vendor.alamat, d.vendor.telepon && 'Telp. ' + d.vendor.telepon, d.vendor.email); track $index) { <div class="lembut">{{ k }}</div> }
          </div>
          <div>
            <div class="judul-blok">Kirim ke</div>
            @if (f && r) {
              <select class="isi" name="tujuanPo" [(ngModel)]="f.target" (ngModelChange)="ubah()" aria-label="Tujuan pengiriman">
                <option value="" disabled>Pilih gudang / cabang</option>
                @for (t of r.tujuan; track t.nama) { <option [value]="t.nama">{{ t.nama }}</option> }
              </select>
            } @else { <div class="nama-pihak">{{ d.kirimKe.nama }}</div> }
            @for (k of kontak(d.kirimKe.alamat, d.kirimKe.telepon && 'Telp. ' + d.kirimKe.telepon); track $index) { <div class="lembut">{{ k }}</div> }
          </div>
        </div>

        <table class="item">
          <thead><tr><th>Item</th><th class="angka">Qty</th><th class="angka">Harga satuan</th><th class="angka">Total</th></tr></thead>
          <tbody>
            @for (b of d.baris; track $index; let i = $index) {
              <tr>
                <td>
                  @if (f && r) {
                    <input class="isi cari" [name]="'item' + i" list="katalog-po" placeholder="Cari nama obat / kode KFA" [(ngModel)]="f.lines[i].cari" (ngModelChange)="cariItem(i, $event)" [attr.aria-label]="'Item baris ' + (i + 1)" />
                  } @else { <b>{{ b.nama }}</b> }
                  @if (b.keterangan) { <small>{{ b.keterangan }}</small> }
                </td>
                <td class="angka">
                  @if (f) { <input class="isi angka-isi" type="number" min="1" step="1" [name]="'qty' + i" [(ngModel)]="f.lines[i].qty" (ngModelChange)="ubah()" [attr.aria-label]="'Qty baris ' + (i + 1)" /> }
                  @else { {{ b.qty.toLocaleString('id-ID') }} }{{ b.satuan ? ' ' + b.satuan : '' }}
                </td>
                <td class="angka">
                  @if (f) { <input class="isi angka-isi" type="number" min="1" [name]="'harga' + i" [(ngModel)]="f.lines[i].priceRp" (ngModelChange)="ubah()" [attr.aria-label]="'Harga satuan baris ' + (i + 1)" /> }
                  @else { {{ rp(b.hargaRp) }} }
                </td>
                <td class="angka">{{ rp(b.totalRp) }}
                  @if (f) { <button type="button" class="hapus no-print" (click)="hapusBaris(i)" [attr.aria-label]="'Hapus baris ' + (i + 1)" title="Hapus baris">✕</button> }
                </td>
              </tr>
            }
          </tbody>
        </table>
        @if (f && r) {
          <datalist id="katalog-po">
            @for (k of r.katalog; track k.code) { <option [value]="k.code + ' — ' + k.nama"></option> }
          </datalist>
          <button type="button" class="tambah no-print" (click)="tambahBaris()">+ Tambah item</button>
          @if (pesan()) { <div class="pesan no-print" role="alert">{{ pesan() }}</div> }
        }

        <table class="ringkasan">
          <tr><td>Subtotal</td><td>{{ rp(d.ringkasan.subtotalRp) }}</td></tr>
          @if (f) {
            <tr [class.no-print]="!f.discountRp"><td [class.redup]="!f.discountRp">Diskon</td><td>- <input class="isi" type="number" min="0" name="diskonPo" [(ngModel)]="f.discountRp" (ngModelChange)="ubah()" aria-label="Diskon (Rp)" /></td></tr>
            <tr><td>PPN (<input class="isi ppn" type="number" min="0" max="100" step="0.01" name="ppnPo" [(ngModel)]="f.ppnPersen" (ngModelChange)="ubah()" aria-label="Tarif PPN (%)" />%)</td><td>{{ rp(d.ringkasan.ppnRp) }}</td></tr>
            <tr [class.no-print]="!f.shippingCostRp"><td [class.redup]="!f.shippingCostRp">Ongkos kirim</td><td><input class="isi" type="number" min="0" name="ongkirPo" [(ngModel)]="f.shippingCostRp" (ngModelChange)="ubah()" aria-label="Ongkos kirim (Rp)" /></td></tr>
          } @else {
            @if (d.ringkasan.diskonRp) { <tr><td>Diskon</td><td>- {{ rp(d.ringkasan.diskonRp) }}</td></tr> }
            <tr><td>PPN ({{ persen(d.ringkasan.ppnPersen) }})</td><td>{{ rp(d.ringkasan.ppnRp) }}</td></tr>
            @if (d.ringkasan.ongkirRp) { <tr><td>Ongkos kirim</td><td>{{ rp(d.ringkasan.ongkirRp) }}</td></tr> }
          }
          <tr class="total"><td>Total</td><td>{{ rp(d.ringkasan.totalRp) }}</td></tr>
        </table>

        <div class="ttd">
          <div>
            <div class="lembut">Dibuat oleh</div>
            <div class="ruang"></div>
            <b>{{ d.tandaTangan.dibuat.nama || '(...................................)' }}</b>
            <div class="lembut">{{ d.tandaTangan.dibuat.peran }} · {{ d.tandaTangan.dibuat.tanggal ? tgl(d.tandaTangan.dibuat.tanggal) : 'Tanggal: ...........' }}</div>
          </div>
          <div>
            <div class="lembut">Disetujui oleh</div>
            <div class="ruang"></div>
            @if (d.tandaTangan.disetujui; as s) {
              <b>{{ s.nama }}</b>
              <div class="lembut">{{ s.peran }} · {{ s.tanggal ? tgl(s.tanggal) : 'Tanggal: ...........' }}</div>
            } @else {
              <b>(...................................)</b>
              <div class="lembut">Keuangan / Owner · Tanggal: ...........</div>
            }
          </div>
        </div>
        <div class="kaki"><span>{{ d.po.nomor }}{{ d.draft ? ' · DRAFT (belum disetujui)' : '' }}</span><span>{{ d.perusahaan.nama }}</span></div>
      </div>
    }
  `,
})
export class PoDokumenComponent {
  /** Mode lihat (cetak/PDF): dokumen dari server. */
  readonly dokumen = input<DokumenPo | null>(null);
  /** Mode edit: isian & referensi editor. */
  readonly form = input<FormPo | null>(null);
  readonly ref = input<ReferensiPo | null>(null);
  readonly berubah = output<void>();

  private readonly kertas = viewChild<ElementRef<HTMLElement>>('kertas');
  /** Naik setiap isian berubah (objek form diubah langsung oleh ngModel). */
  private readonly versi = signal(0);
  protected readonly pesan = signal('');
  protected readonly d = computed<DokumenPo | null>(() => {
    this.versi();
    const f = this.form(), r = this.ref();
    return f && r ? dokumenDariForm(r, f) : this.dokumen();
  });

  protected readonly rp = rp;
  protected readonly tgl = tglPanjang;
  protected readonly persen = persen;
  protected readonly kontak = kontak;

  /** Elemen kertas A4 (untuk PDF). */
  elemen(): HTMLElement | null { return this.kertas()?.nativeElement ?? null; }

  protected ubah() { this.versi.update((v) => v + 1); this.berubah.emit(); }

  protected adaPr(id: string) { return !!this.ref()?.prs.some((p) => p.id === id); }

  /** Supplier dipilih → syarat pembayaran diisi dari TOP supplier (masih bisa diubah). */
  protected pilihSupplier(id: string) {
    const s = this.ref()?.suppliers.find((x) => x.id === id);
    const f = this.form();
    if (f && s?.syaratPembayaran) f.paymentTerms = s.syaratPembayaran;
    this.ubah();
  }

  /** PR asal dipilih → barang PR ditambahkan ke tabel bila belum ada. */
  protected pilihPr(id: string) {
    const f = this.form(), pr = this.ref()?.prs.find((p) => p.id === id);
    if (f && pr && !f.lines.some((l) => l.code === pr.itemCode)) {
      const kosong = f.lines.findIndex((l) => !l.code);
      const baris = { code: '', cari: '', qty: pr.qty, priceRp: 0 };
      if (kosong >= 0) f.lines[kosong] = baris; else f.lines.push(baris);
      this.setItem(f.lines.indexOf(baris), pr.itemCode);
      f.lines[f.lines.indexOf(baris)].qty = pr.qty;
    }
    this.ubah();
  }

  /** Autocomplete obat/alkes: cocokkan "KODE — Nama", kode KFA, atau nama persis. Obat yang sama tidak boleh dobel. */
  protected cariItem(i: number, teks: string) {
    const r = this.ref(), f = this.form();
    if (!r || !f) return;
    const t = String(teks || '').trim().toLowerCase();
    const k = r.katalog.find((x) => `${x.code} — ${x.nama}`.toLowerCase() === t || x.code.toLowerCase() === t || x.nama.toLowerCase() === t);
    if (k) this.setItem(i, k.code);
    else { f.lines[i].code = ''; this.pesan.set(''); }
    this.ubah();
  }

  private setItem(i: number, code: string) {
    const r = this.ref(), f = this.form();
    if (!r || !f) return;
    const k = r.katalog.find((x) => x.code === code);
    if (!k) return;
    if (f.lines.some((l, j) => j !== i && l.code === code)) {
      this.pesan.set(`${k.nama} sudah ada di PO ini. Ubah jumlahnya di baris yang sudah ada.`);
      f.lines[i] = { code: '', cari: '', qty: f.lines[i].qty, priceRp: f.lines[i].priceRp };
      return;
    }
    this.pesan.set('');
    const l = f.lines[i];
    l.code = k.code;
    l.cari = `${k.code} — ${k.nama}`;
    if (!(Number(l.priceRp) > 0)) l.priceRp = k.hargaRp;
    if (!(Number(l.qty) > 0)) l.qty = 1;
  }

  protected tambahBaris() {
    this.form()?.lines.push({ code: '', cari: '', qty: 1, priceRp: 0 });
    this.ubah();
  }

  protected hapusBaris(i: number) {
    const f = this.form();
    if (!f) return;
    f.lines.splice(i, 1);
    if (!f.lines.length) f.lines.push({ code: '', cari: '', qty: 1, priceRp: 0 });
    this.pesan.set('');
    this.ubah();
  }
}
