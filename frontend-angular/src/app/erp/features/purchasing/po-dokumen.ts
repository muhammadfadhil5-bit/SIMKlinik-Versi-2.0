/** Data dokumen PO dari GET /api/purchasing/pos/:no/dokumen (dirakit server dari PO yang ada). */
export interface DokumenPo {
  perusahaan: { nama: string; alamat: string | null; telepon: string | null; email: string | null; website: string | null; npwp: string | null };
  po: { nomor: string; tanggal: string | null; noPr: string | null; status: string; metodePengiriman: string | null; syaratPembayaran: string | null };
  vendor: { nama: string; alamat: string | null; telepon: string | null; email: string | null; npwp: string | null };
  kirimKe: { nama: string; alamat: string | null; telepon: string | null };
  baris: { kode: string; nama: string; keterangan: string | null; qty: number; satuan: string | null; hargaRp: number; totalRp: number }[];
  ringkasan: { subtotalRp: number; diskonRp: number | null; ppnPersen: number; ppnRp: number; ongkirRp: number | null; totalRp: number };
  tandaTangan: {
    dibuat: { nama: string | null; peran: string; tanggal: string | null };
    disetujui: { nama: string; peran: string; tanggal: string | null } | null;
  };
  /** true = PO belum disetujui → watermark DRAFT. */
  draft: boolean;
}

/** Referensi editor dokumen PO (GET /api/purchasing/po-referensi). */
export interface ReferensiPo {
  perusahaan: DokumenPo['perusahaan'];
  ppnPersen: number;
  tujuan: { nama: string; alamat: string | null; telepon: string | null }[];
  suppliers: { id: string; nama: string; alamat: string | null; telepon: string | null; email: string | null; syaratPembayaran: string | null }[];
  katalog: { code: string; nama: string; kategori: string | null; satuan: string | null; hargaRp: number; sumberHarga: string }[];
  prs: { id: string; itemCode: string; itemName: string; qty: number }[];
}

/** Isian editor dokumen PO (dikirim ke POST/PUT /api/purchasing/pos). */
export interface FormPo {
  poNumber: string | null;
  status: string;
  orderDate: string;
  prId: string;
  shippingMethod: string;
  paymentTerms: string;
  supplierId: string;
  target: string;
  ppnPersen: number;
  discountRp: number;
  shippingCostRp: number;
  lines: { code: string; cari: string; qty: number; priceRp: number }[];
  createdByName: string | null;
}

/** Warna utama tema klinik (--color-primary di styles.css). */
export const WARNA_KLINIK = '#00524f';

/** Format Rupiah: Rp 1.234.567 */
export const rp = (n: number | null | undefined) => 'Rp ' + Math.round(Number(n || 0)).toLocaleString('id-ID');

/** Tanggal YYYY-MM-DD → 01 Desember 2026. */
export function tglPanjang(iso: string | null | undefined): string {
  if (!iso) return '-';
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  if (!y || !m || !d) return iso;
  return new Date(y, m - 1, d).toLocaleDateString('id-ID', { day: '2-digit', month: 'long', year: 'numeric' });
}

export const persen = (n: number) => `${Number(n || 0).toLocaleString('id-ID', { maximumFractionDigits: 2 })}%`;

/** Baris kontak yang tidak kosong saja. */
export const kontak = (...v: (string | null | undefined | false)[]) => v.filter((x): x is string => !!x);

/** Nama file unduhan, mis. PO-2026-12345.pdf (draft diberi akhiran). */
export const namaFilePo = (d: DokumenPo) => `${d.po.nomor.replace(/[^A-Za-z0-9._-]/g, '_')}${d.draft ? '-DRAFT' : ''}.pdf`;

/** Sama dengan hitungPo di backend: DPP = subtotal − diskon; PPN = DPP × tarif; total = DPP + PPN + ongkir. */
export function hitungRingkasan(lines: { qty: number; priceRp: number }[], diskonRp: number, ppnPersen: number, ongkirRp: number) {
  const subtotalRp = lines.reduce((s, l) => s + Math.round(Number(l.qty || 0)) * Number(l.priceRp || 0), 0);
  const dpp = subtotalRp - Number(diskonRp || 0);
  const ppnRp = Math.round((dpp * Number(ppnPersen || 0)) / 100);
  return { subtotalRp, ppnRp, totalRp: dpp + ppnRp + Number(ongkirRp || 0) };
}

/** Keterangan kecil di bawah nama item (kategori · satuan), sama dengan dokumen dari server. */
export const keteranganItem = (k?: { kategori: string | null; satuan: string | null } | null) =>
  [k?.kategori, k?.satuan ? `Satuan: ${k.satuan}` : null].filter(Boolean).join(' · ') || null;

/** Dokumen PO dari isian editor (tampilan realtime saat membuat/mengubah draft). */
export function dokumenDariForm(ref: ReferensiPo, f: FormPo): DokumenPo {
  const sup = ref.suppliers.find((s) => s.id === f.supplierId);
  const tujuan = ref.tujuan.find((t) => t.nama === f.target);
  const baris = f.lines.map((l) => {
    const k = ref.katalog.find((x) => x.code === l.code);
    const qty = Math.round(Number(l.qty || 0)), harga = Number(l.priceRp || 0);
    return { kode: l.code, nama: k?.nama || '', keterangan: keteranganItem(k), qty, satuan: k?.satuan || null, hargaRp: harga, totalRp: qty * harga };
  });
  const r = hitungRingkasan(f.lines, f.discountRp, f.ppnPersen, f.shippingCostRp);
  return {
    perusahaan: ref.perusahaan,
    po: { nomor: f.poNumber || '(otomatis saat disimpan)', tanggal: f.orderDate || null, noPr: f.prId || null, status: f.status,
      metodePengiriman: f.shippingMethod.trim() || null, syaratPembayaran: f.paymentTerms.trim() || null },
    vendor: { nama: sup?.nama || '', alamat: sup?.alamat || null, telepon: sup?.telepon || null, email: sup?.email || null, npwp: null },
    kirimKe: { nama: tujuan?.nama || f.target || '', alamat: tujuan?.alamat || null, telepon: tujuan?.telepon || null },
    baris,
    ringkasan: { subtotalRp: r.subtotalRp, diskonRp: Number(f.discountRp) || null, ppnPersen: Number(f.ppnPersen) || 0, ppnRp: r.ppnRp, ongkirRp: Number(f.shippingCostRp) || null, totalRp: r.totalRp },
    tandaTangan: { dibuat: { nama: f.createdByName, peran: 'Purchasing', tanggal: f.orderDate || null }, disetujui: null },
    draft: true,
  };
}

/**
 * PDF A4 dari elemen dokumen yang tampil di layar (komponen yang sama dengan editor & halaman cetak),
 * jadi isi PDF = yang dilihat. Dokumen yang lebih panjang dari A4 dilanjutkan ke halaman berikutnya.
 */
export async function unduhPdfDariElemen(el: HTMLElement, namaFile: string): Promise<void> {
  const [{ default: html2canvas }, { jsPDF }] = await Promise.all([import('html2canvas'), import('jspdf')]);
  const kanvas = await html2canvas(el, { scale: 2, backgroundColor: '#ffffff', useCORS: true, logging: false });
  const pdf = new jsPDF({ orientation: 'portrait', unit: 'mm', format: 'a4', compress: true });
  const lebar = 210, tinggiHalaman = 297;
  const tinggiGambar = (kanvas.height * lebar) / kanvas.width;
  const gambar = kanvas.toDataURL('image/jpeg', 0.92);
  let sisa = tinggiGambar, posisi = 0;
  pdf.addImage(gambar, 'JPEG', 0, posisi, lebar, tinggiGambar);
  sisa -= tinggiHalaman;
  while (sisa > 1) {
    posisi -= tinggiHalaman;
    pdf.addPage();
    pdf.addImage(gambar, 'JPEG', 0, posisi, lebar, tinggiGambar);
    sisa -= tinggiHalaman;
  }
  pdf.setProperties({ title: namaFile.replace(/\.pdf$/, ''), subject: 'Purchase Order' });
  pdf.save(namaFile);
}
